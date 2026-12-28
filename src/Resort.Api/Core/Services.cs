using Microsoft.EntityFrameworkCore;
using Resort.Api.Data;

namespace Resort.Api.Core;

public record ServiceReq(int ServiceId, DateTimeOffset Start, int Adults = 1, int Children = 0, int? StayId = null, string? Name = null, string? Phone = null, string? Note = null, List<int>? ResourceIds = null);
public record Slot(DateTimeOffset Start, int Left);

public partial class Ops
{
    /// <summary>Spa: mỗi khách cần một bộ nguồn lực riêng. Các dịch vụ khác cả nhóm dùng chung.</summary>
    private static bool PerGuest(ServiceItem s) => s.Kind == ServiceKind.Spa;
    private static readonly ServiceStatus[] Holding = [ServiceStatus.Booked, ServiceStatus.Doing, ServiceStatus.Done];

    /// <summary>Các giờ bắt đầu trong ngày và số khách còn nhận được ở mỗi giờ.</summary>
    public async Task<List<Slot>> Slots(ServiceItem s, DateOnly date)
    {
        var (from, to) = (date.Start(), date.AddDays(1).Start());
        var booked = await db.ServiceBookings.AsNoTracking().Where(b => b.ServiceId == s.Id && Holding.Contains(b.Status) && b.Start >= from && b.Start < to).Select(b => new { b.Start, Pax = b.Adults + b.Children }).ToListAsync();
        var uses = await db.ServiceUses.AsNoTracking().Where(u => u.Resource!.PropertyId == s.PropertyId && u.Start < to && u.End > from).Select(u => new { u.ResourceId, u.Start, u.End }).ToListAsync();
        var res = await db.Resources.AsNoTracking().Where(r => r.IsActive && s.Needs.Contains(r.Kind)).ToListAsync();
        var list = new List<Slot>();
        var (open, close) = (date.At(s.Open), date.At(s.Close));
        for (var t = open; s.Step == 0 ? t == open : t.AddMinutes(s.Minutes) <= close; t = t.AddMinutes(Math.Max(5, s.Step)))
        {
            var end = t.AddMinutes(s.Minutes);
            var left = s.Capacity == 0 ? 99 : s.Capacity - booked.Where(b => b.Start == t).Sum(b => b.Pax);
            foreach (var k in s.Needs)
            {
                var free = res.Count(r => r.Kind == k && !uses.Any(u => u.ResourceId == r.Id && u.Start < end && u.End > t));
                left = PerGuest(s) ? Math.Min(left, free) : free == 0 ? 0 : left;
            }
            list.Add(new(t, t <= Clock.UtcNow ? 0 : Math.Max(0, left)));
        }
        return list;
    }

    public async Task<ServiceBooking> BookService(ServiceReq r, bool byGuest = false)
    {
        var s = await db.Services.FirstOrDefaultAsync(x => x.Id == r.ServiceId && x.IsActive) ?? throw AppError.NotFound("Dịch vụ");
        AppError.If(r.Adults < 0 || r.Children < 0 || r.Adults + r.Children is < 1 or > 200, "Số khách không hợp lệ.");
        var start = r.Start.ToUniversalTime();
        if (byGuest)
        {
            AppError.If(!s.IsPublic, "Dịch vụ không tồn tại.");
            AppError.If(start <= Clock.UtcNow, "Giờ này đã qua.");
            AppError.If((await Slots(s, DateOnly.FromDateTime(start.Local()))).FirstOrDefault(x => x.Start.ToUniversalTime() == start) is not { } slot || slot.Left < r.Adults + r.Children, "Khung giờ này không còn chỗ.");
        }
        else if (s.Capacity > 0)
        {
            var used = await db.ServiceBookings.Where(b => b.ServiceId == s.Id && Holding.Contains(b.Status) && b.Start == start).SumAsync(b => b.Adults + b.Children);
            AppError.If(used + r.Adults + r.Children > s.Capacity, "Khung giờ này không còn chỗ.");
        }
        var end = start.AddMinutes(s.Minutes);
        string? name = r.Name, phone = r.Phone;
        if (r.StayId is { } id)
        {
            var stay = await db.Stays.Include(x => x.Reservation).ThenInclude(x => x!.Guest).FirstOrDefaultAsync(x => x.Id == id && (x.Status == StayStatus.InHouse || x.Status == StayStatus.Booked)) ?? throw AppError.NotFound("Phòng");
            name ??= stay.Reservation!.Guest!.FullName; phone ??= stay.Reservation!.Guest!.Phone;
            var day = DateOnly.FromDateTime(start.Local());
            AppError.If(byGuest && (day < stay.Arrival || day > stay.Departure), "Chọn giờ trong thời gian lưu trú.");
        }
        var b = new ServiceBooking { Code = await Number("DV"), ServiceId = s.Id, Service = s, StayId = r.StayId, Name = name.Need("tên khách", 150), Phone = phone.Phone(r.StayId is null), Start = start, End = end, Adults = r.Adults, Children = r.Children, Amount = r.Adults * s.Price + r.Children * s.ChildPrice, Note = r.Note.Cut(300), ByGuest = byGuest };
        foreach (var kind in s.Needs)
        {
            var free = await db.Resources.Where(x => x.Kind == kind && x.IsActive && !db.ServiceUses.Any(u => u.ResourceId == x.Id && u.Start < end && u.End > start)).OrderBy(x => x.Id).ToListAsync();
            var need = PerGuest(s) ? r.Adults + r.Children : 1;
            AppError.If(free.Count < need, free.Count == 0 ? $"{kind} đã kín trong khung giờ này." : $"Khung giờ này chỉ còn {free.Count} {kind.ToLower()}.");
            foreach (var x in free.OrderByDescending(x => r.ResourceIds?.Contains(x.Id) == true).ThenBy(x => x.Id).Take(need)) b.Uses.Add(new ServiceUse { ResourceId = x.Id, Resource = x, Start = start, End = end });
        }
        db.ServiceBookings.Add(b);
        return b;
    }
    private void CancelUse(ServiceBooking b) { b.Status = ServiceStatus.Cancelled; db.RemoveRange(b.Uses); b.Uses.Clear(); }

    public async Task<ServiceBooking> LoadBooking(int id) => await db.ServiceBookings.Include(b => b.Service).Include(b => b.Uses).ThenInclude(u => u.Resource).Include(b => b.Stay).ThenInclude(s => s!.Room).FirstOrDefaultAsync(b => b.Id == id) ?? throw AppError.NotFound("Lượt dịch vụ");
    public async Task StepService(int id, ServiceStatus to)
    {
        var b = await LoadBooking(id);
        AppError.If(b.FolioId is not null, "Lượt này đã tính tiền.");
        switch (to)
        {
            case ServiceStatus.Doing: AppError.If(b.Status != ServiceStatus.Booked, "Lượt này đã chuyển trạng thái."); b.Status = to; break;
            case ServiceStatus.Cancelled or ServiceStatus.NoShow: AppError.If(b.Status != ServiceStatus.Booked, "Chỉ hủy được lượt chưa bắt đầu."); CancelUse(b); b.Status = to; break;
            default: throw new AppError("Thao tác không hợp lệ.");
        }
    }
    /// <summary>Hoàn tất và tính tiền: ghi vào phòng hoặc thu ngay.</summary>
    public async Task<Folio> FinishService(int id, SettleReq r)
    {
        var b = await LoadBooking(id);
        AppError.If(b.FolioId is not null, "Lượt này đã tính tiền.");
        AppError.If(b.Status is not (ServiceStatus.Booked or ServiceStatus.Doing), "Lượt này đã hủy.");
        var kind = b.Service!.Kind switch { ServiceKind.Spa => LineKind.Spa, ServiceKind.Pool => LineKind.Pool, ServiceKind.Tour => LineKind.Tour, ServiceKind.Transport => LineKind.Transport, ServiceKind.Laundry => LineKind.Laundry, _ => LineKind.Other };
        var f = await Settle(r, FolioKind.Service, b.Name, async (folio, stay) => await Charge(folio, kind, $"{b.Service.Name}, {b.Start.Local():HH:mm dd/MM}, {b.Adults + b.Children} khách", b.Amount, b.Adults + b.Children, link: l => (l.BookingId, l.StayId) = (b.Id, stay)));
        b.Status = ServiceStatus.Done;
        await db.SaveChangesAsync();
        b.FolioId = f.Id;
        return f;
    }

    // ---------- Sự kiện ----------
    public async Task<Event> LoadEvent(int id) => await db.Events.Include(e => e.Lines).Include(e => e.Venue).Include(e => e.Partner).Include(e => e.Folios).ThenInclude(f => f.Lines).Include(e => e.Folios).ThenInclude(f => f.Payments).AsSplitQuery().FirstOrDefaultAsync(e => e.Id == id) ?? throw AppError.NotFound("Sự kiện");
    public async Task StepEvent(Event e, EventStatus to)
    {
        var ok = (e.Status, to) is (EventStatus.Inquiry, EventStatus.Tentative) or (EventStatus.Inquiry, EventStatus.Confirmed) or (EventStatus.Tentative, EventStatus.Confirmed) or (EventStatus.Confirmed, EventStatus.Done) or (EventStatus.Inquiry or EventStatus.Tentative or EventStatus.Confirmed, EventStatus.Cancelled);
        AppError.If(!ok, "Không chuyển được sang trạng thái này.");
        if (to is EventStatus.Tentative or EventStatus.Confirmed)
        {
            AppError.If(e.VenueId is null, "Chọn sảnh trước.");
            if (e.Folios.Count == 0) { var f = await NewFolio(FolioKind.Event, e.Name); f.Event = e; e.Folios.Add(f); }
        }
        if (to == EventStatus.Done)
        {
            AppError.If(!e.Billed, "Ghi chi phí vào hóa đơn trước.");
            AppError.If(e.Folios.Sum(f => f.Balance()) != 0, "Hóa đơn sự kiện chưa thanh toán đủ.");
            foreach (var f in e.Folios) f.ClosedAt ??= Clock.UtcNow;
        }
        if (to == EventStatus.Cancelled) AppError.If(e.Folios.Sum(f => f.Balance()) != 0, "Còn tiền cọc. Hoàn cọc hoặc ghi phí hủy trước.");
        e.Status = to;
        Log("Sự kiện", $"{e.Code}: {to switch { EventStatus.Tentative => "giữ sảnh", EventStatus.Confirmed => "chốt", EventStatus.Done => "kết thúc", EventStatus.Cancelled => "hủy", _ => "hỏi giá" }}");
    }
    public async Task BillEvent(Event e)
    {
        AppError.If(e.Status != EventStatus.Confirmed, "Chỉ ghi hóa đơn cho sự kiện đã xác nhận.");
        AppError.If(e.Billed, "Đã ghi hóa đơn.");
        AppError.If(e.Lines.Count == 0, "Sự kiện chưa có báo giá.");
        var f = e.Folios.First(x => x.ClosedAt is null);
        foreach (var l in e.Lines) await Charge(f, LineKind.Event, $"{l.Group}: {l.Text}", l.Qty * l.Price, l.Qty, l.Tax);
        e.Billed = true;
        Log("Ghi hóa đơn sự kiện", e.Code);
    }
}
