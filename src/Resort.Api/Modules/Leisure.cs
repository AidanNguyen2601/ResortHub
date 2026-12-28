using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

public record EventReq(string Name, EventKind Kind, int? VenueId, DateTimeOffset Start, DateTimeOffset End, int Guests, string? Setup, string Customer, string? Phone, string? Email, int? PartnerId, string? Note, string? KitchenNote, string? BanquetNote, string? TechNote, string? Timeline, List<EventLine>? Lines);

/// <summary>Dịch vụ (spa, hồ bơi, tour, xe) và sự kiện.</summary>
public static class Leisure
{
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/services", async (ResortDb db) => await db.Services.OrderBy(s => s.Kind).ThenBy(s => s.Id).ToListAsync());
        api.Editable<ServiceItem>("/services", "Dịch vụ", (s, _) => { s.Name.Need("tên dịch vụ"); s.Needs = (s.Needs ?? []).Select(n => n.Cut(60)).Where(n => n != "").Distinct().ToList(); AppError.If(s.Price < 0 || s.ChildPrice < 0 || s.Minutes is < 5 or > 1440 || s.Capacity < 0 || s.Step < 0, "Số liệu dịch vụ không hợp lệ."); return Task.CompletedTask; }, perm: "service.catalog");
        api.MapGet("/resources", async (ResortDb db) => await db.Resources.OrderBy(r => r.Kind).ThenBy(r => r.Name).ToListAsync());
        api.Editable<ServiceResource>("/resources", "Nguồn lực", (r, _) => { r.Kind.Need("loại", 60); r.Name.Need("tên"); return Task.CompletedTask; }, perm: "service.catalog");
        api.MapGet("/services/{id:int}/slots", async (int id, DateOnly date, Ops ops) => await ops.Slots(await ops.Db.Services.FirstOrDefaultAsync(s => s.Id == id) ?? throw AppError.NotFound("Dịch vụ"), date));
        api.MapGet("/service-bookings", async (ResortDb db, DateOnly from, DateOnly? to, ServiceKind? kind) => await db.ServiceBookings.Where(b => b.Start >= from.Start() && b.Start < (to ?? from).AddDays(1).Start() && (kind == null || b.Service!.Kind == kind)).OrderBy(b => b.Start).ThenBy(b => b.Id).Select(b => new { b.Id, b.Code, b.ServiceId, Service = b.Service!.Name, b.Service.Kind, b.StayId, Room = b.Stay!.Room!.Number, InHouse = b.Stay != null && b.Stay.Status == StayStatus.InHouse, b.Name, b.Phone, b.Start, b.End, b.Adults, b.Children, b.Amount, b.Status, b.Note, b.ByGuest, b.FolioId, Uses = b.Uses.Select(u => new { u.ResourceId, u.Resource!.Name, u.Resource.Kind }).ToList() }).ToListAsync());
        api.MapPost("/service-bookings", (ServiceReq r, Ops ops) => ops.Run(async () => { var b = await ops.BookService(r); await ops.Db.SaveChangesAsync(); return new { b.Id, b.Code }; })).Needs("service.book");
        api.MapPost("/service-bookings/{id:int}/{status}", (int id, ServiceStatus status, Ops ops) => ops.Run(() => ops.StepService(id, status))).Needs("service.book");
        api.MapPost("/service-bookings/{id:int}/finish", (int id, SettleReq r, Ops ops) => ops.Run(async () => { var f = await ops.FinishService(id, r); return new { folioId = f.Id, f.Code }; })).Needs("service.book");

        // ---------- Sự kiện ----------
        api.MapGet("/venues", async (ResortDb db) => await db.Venues.OrderBy(v => v.Id).ToListAsync());
        api.Editable<Venue>("/venues", "Sảnh", (v, _) => { v.Name.Need("tên sảnh"); AppError.If(v.HalfDay < 0 || v.FullDay < 0, "Giá không được âm."); return Task.CompletedTask; }, perm: "event.venue");
        var g = api.MapGroup("/events");
        g.MapGet("/", async (ResortDb db, DateOnly? from, DateOnly? to, int? page, int? size) => await db.Events.Where(e => (from == null || e.End >= from.Value.Start()) && (to == null || e.Start < to.Value.AddDays(1).Start())).OrderBy(e => e.Status == EventStatus.Done || e.Status == EventStatus.Cancelled).ThenBy(e => e.Start).Select(e => new { e.Id, e.Code, e.Name, e.Kind, e.Status, e.VenueId, Venue = e.Venue!.Name, e.Start, e.End, e.Guests, e.Customer, e.Phone, Total = e.Lines.Sum(l => l.Qty * l.Price), Paid = e.Folios.Sum(f => f.Payments.Where(p => p.VoidedAt == null).Sum(p => p.Amount)) }).Paged(page ?? 1, size));
        g.MapGet("/{id:int}", async (int id, Ops ops) =>
        {
            var e = await ops.LoadEvent(id);
            return new { e.Id, e.Code, e.Name, e.Kind, e.Status, e.VenueId, venue = e.Venue?.Name, e.Start, e.End, e.Guests, e.Setup, e.Customer, e.Phone, e.Email, e.PartnerId, partner = e.Partner?.Name, e.Note, e.KitchenNote, e.BanquetNote, e.TechNote, e.Timeline, e.Billed, lines = e.Lines.OrderBy(l => l.Id), total = e.Lines.Sum(l => l.Qty * l.Price), folioId = e.Folios.FirstOrDefault()?.Id, charged = e.Folios.Sum(f => f.Charged()), paid = e.Folios.Sum(f => f.Paid()), payments = e.Folios.SelectMany(f => f.Payments).OrderBy(p => p.Id).Select(p => new { p.Id, p.Code, p.Date, p.Kind, p.Method, p.Amount, p.Ref, p.VoidedAt }) };
        });
        g.MapPost("/", (EventReq r, Ops ops) => ops.Run(async () => { var e = new Event { Code = await ops.Number("SK"), CreatedAt = Clock.UtcNow }; ops.Db.Events.Add(e); await Fill(ops, e, r); await ops.Db.SaveChangesAsync(); return new { e.Id, e.Code }; })).Needs("event.edit");
        g.MapPut("/{id:int}", (int id, EventReq r, Ops ops) => ops.Run(async () => { var e = await ops.LoadEvent(id); AppError.If(e.Status is EventStatus.Done or EventStatus.Cancelled, "Sự kiện đã kết thúc."); await Fill(ops, e, r); })).Needs("event.edit");
        g.MapPost("/{id:int}/status", (int id, EventStatus status, Ops ops) => ops.Run(async () => await ops.StepEvent(await ops.LoadEvent(id), status))).Needs("event.edit");
        g.MapPost("/{id:int}/bill", (int id, Ops ops) => ops.Run(async () => await ops.BillEvent(await ops.LoadEvent(id)))).Needs("event.edit");
        g.MapPost("/{id:int}/pay", (int id, PayReq r, Ops ops) => ops.Run(async () => { var e = await ops.LoadEvent(id); await ops.Pay(e.Folios.FirstOrDefault(f => f.ClosedAt is null) ?? throw new AppError("Giữ sảnh hoặc xác nhận sự kiện trước khi thu tiền."), r); })).Needs("event.pay");
        g.MapPost("/{id:int}/cancel-fee", (int id, decimal amount, Ops ops) => ops.Run(async () => { var e = await ops.LoadEvent(id); AppError.If(amount <= 0 || amount > e.Folios.Sum(f => -f.Balance()), "Phí hủy không vượt quá số tiền cọc."); await ops.Charge(e.Folios.First(f => f.ClosedAt is null), LineKind.Fee, "Phí hủy sự kiện", amount); })).Needs("event.cancelFee");
    }

    private static async Task Fill(Ops ops, Event e, EventReq r)
    {
        AppError.If(r.End <= r.Start, "Giờ kết thúc phải sau giờ bắt đầu.");
        AppError.If(r.Guests is < 1 or > 5000, "Số khách không hợp lệ.");
        var v = r.VenueId is null ? null : await ops.Db.Venues.FirstOrDefaultAsync(x => x.Id == r.VenueId) ?? throw AppError.NotFound("Sảnh");
        AppError.If(v is not null && Math.Max(v.Theatre, v.Banquet) > 0 && r.Guests > Math.Max(v.Theatre, v.Banquet), $"Sảnh {v?.Name} chứa tối đa {Math.Max(v?.Theatre ?? 0, v?.Banquet ?? 0)} khách.");
        (e.Name, e.Kind, e.VenueId, e.Start, e.End, e.Guests, e.Setup, e.Customer, e.Phone, e.Email, e.PartnerId) = (r.Name.Need("tên sự kiện"), r.Kind, r.VenueId, r.Start, r.End, r.Guests, r.Setup.Cut(100), r.Customer.Need("tên khách hàng"), r.Phone.Phone(false), r.Email.Mail(), r.PartnerId);
        (e.Note, e.KitchenNote, e.BanquetNote, e.TechNote, e.Timeline) = (r.Note.Cut(3000), r.KitchenNote.Cut(3000), r.BanquetNote.Cut(3000), r.TechNote.Cut(3000), r.Timeline.Cut(3000));
        if (r.Lines is null || e.Billed) return;
        AppError.If(r.Lines.Any(l => l.Qty <= 0 || l.Price < 0), "Số lượng phải lớn hơn 0, đơn giá không âm.");
        e.Lines.Clear();
        e.Lines.AddRange(r.Lines.Select(l => new EventLine { Group = l.Group.Cut(60), Text = l.Text.Need("nội dung báo giá", 300), Qty = l.Qty, Price = l.Price, Tax = l.Tax }));
    }
}
