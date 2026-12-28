using Microsoft.EntityFrameworkCore;
using Resort.Api.Data;

namespace Resort.Api.Core;

public record GuestReq(string FullName, string? Phone, string? Email = null, string? Nationality = null, string? IdType = null, string? IdNumber = null, DateOnly? BirthDate = null, string? Gender = null, string? Address = null, bool? Vip = null, string? Preferences = null, int? Id = null);
public record RoomWant(int RoomTypeId, int RatePlanId, int Adults = 1, int Children = 0, int? RoomId = null, decimal? Price = null);
public record BookReq(DateOnly Arrival, DateOnly Departure, GuestReq Guest, List<RoomWant> Rooms, int? ChannelId = null, int? PartnerId = null, string? GroupName = null, string? PromoCode = null, string? Note = null, string? GuestNote = null, string? ArrivalTime = null, bool Hold = false, decimal? Deposit = null, string? ExternalRef = null);

public partial class Ops
{
    // ---------- Khách ----------
    /// <param name="trusted">false khi chính khách nhập trên website, app: không sửa hồ sơ có sẵn của người khác.</param>
    public async Task<Guest> SaveGuest(GuestReq r, bool phoneRequired = true, bool trusted = true)
    {
        var (name, phone, mail, idNo) = (r.FullName.Need("họ tên", 150), r.Phone.Phone(phoneRequired), r.Email.Mail(), r.IdNumber.Cut(50).ToUpperInvariant());
        Guest? g = r.Id is { } id ? await db.Guests.FindAsync(id) ?? throw AppError.NotFound("Khách") : null;
        // Trùng số giấy tờ, hoặc trùng cả tên và số điện thoại, là cùng một khách.
        g ??= idNo != "" && trusted ? await db.Guests.FirstOrDefaultAsync(x => x.IdNumber == idNo) : null;
        g ??= phone != "" ? await db.Guests.FirstOrDefaultAsync(x => x.Phone == phone && x.FullName == name) : null;
        if (!trusted && r.Id is null && g is not null) return g;
        g ??= db.Guests.Local.FirstOrDefault(x => x.FullName == name && x.Phone == phone && x.IdNumber == idNo);
        g ??= db.Guests.Add(new Guest { CreatedAt = Clock.UtcNow }).Entity;
        g.FullName = name;
        if (phone != "") g.Phone = phone;
        if (mail != "") g.Email = mail;
        if (idNo != "") g.IdNumber = idNo;
        if (!string.IsNullOrWhiteSpace(r.Nationality)) g.Nationality = r.Nationality.Cut(60);
        if (!string.IsNullOrWhiteSpace(r.IdType)) g.IdType = r.IdType.Cut(20);
        if (r.BirthDate is not null) g.BirthDate = r.BirthDate;
        if (!string.IsNullOrWhiteSpace(r.Gender)) g.Gender = r.Gender.Cut(10);
        if (!string.IsNullOrWhiteSpace(r.Address)) g.Address = r.Address.Cut(300);
        if (r.Vip is { } vip) g.Vip = vip;
        if (r.Preferences is not null) g.Preferences = r.Preferences.Cut(1000);
        return g;
    }

    // ---------- Đặt phòng ----------
    public async Task<Reservation> Load(int id) => await db.Reservations.Include(r => r.Guest).Include(r => r.Channel).Include(r => r.Stays).ThenInclude(s => s.Nights).Include(r => r.Stays).ThenInclude(s => s.Room).Include(r => r.Stays).ThenInclude(s => s.RoomType).Include(r => r.Stays).ThenInclude(s => s.RatePlan).Include(r => r.Stays).ThenInclude(s => s.Guests).ThenInclude(g => g.Guest)
        .Include(r => r.Folios).ThenInclude(f => f.Lines).Include(r => r.Folios).ThenInclude(f => f.Payments).AsSplitQuery().FirstOrDefaultAsync(r => r.Id == id) ?? throw AppError.NotFound("Đơn đặt phòng");

    public async Task<Promo?> FindPromo(string? code, DateOnly arrival, DateOnly departure)
    {
        code = code.Cut(30).ToUpperInvariant();
        if (code == "") return null;
        var p = await db.Promos.FirstOrDefaultAsync(x => x.Code == code);
        AppError.If(p is null || !p.IsActive || arrival < p.From || arrival > p.To || departure.DayNumber - arrival.DayNumber < p.MinNights || p.MaxUses > 0 && p.Uses >= p.MaxUses, "Mã khuyến mại không dùng được cho đơn này.");
        return p;
    }

    /// <param name="online">Đơn từ website hoặc kênh: áp ngừng bán, số đêm tối thiểu, hạn mức kênh; không nhận giá tay.</param>
    public async Task<Reservation> Book(BookReq r, bool online = false)
    {
        var p = await Property();
        AppError.If(r.Departure <= r.Arrival, "Ngày đi phải sau ngày đến.");
        AppError.If(r.Arrival < p.BusinessDate, "Ngày đến đã qua.");
        AppError.If(r.Departure.DayNumber - r.Arrival.DayNumber > 90 || r.Arrival > p.BusinessDate.AddDays(730), "Mỗi đơn tối đa 90 đêm, đặt trước tối đa 2 năm.");
        AppError.If(r.Rooms is not { Count: > 0 }, "Chọn ít nhất một phòng.");
        AppError.If(r.Rooms.Count > (online ? 9 : 200), online ? "Mỗi đơn tối đa 9 phòng. Đoàn lớn hơn vui lòng gọi trực tiếp." : "Mỗi đơn tối đa 200 phòng.");
        var channel = r.ChannelId is { } c ? await db.Channels.Include(x => x.Allots).FirstOrDefaultAsync(x => x.Id == c) ?? throw AppError.NotFound("Kênh bán") : await db.Channels.Include(x => x.Allots).Where(x => x.Kind == (online ? ChannelKind.Website : ChannelKind.Direct)).OrderBy(x => x.Id).FirstAsync();
        AppError.If(!channel.IsActive, "Kênh bán này đã tắt.");
        var book = await Rates(r.Arrival, r.Departure);
        var plans = await db.RatePlans.Where(x => x.IsActive).ToDictionaryAsync(x => x.Id);
        await NeedRooms(r.Rooms.Select(w => (w.RoomTypeId, r.Arrival, r.Departure)));
        if (online)
        {
            foreach (var t in r.Rooms.Select(w => w.RoomTypeId).Distinct()) if (book.Closed(t, r.Arrival, r.Departure) is { } why) throw new AppError(why);
            foreach (var a in channel.Allots.Where(a => r.Rooms.Any(w => w.RoomTypeId == a.RoomTypeId)))
            {
                var held = await db.Stays.Where(s => s.Reservation!.ChannelId == channel.Id && s.RoomTypeId == a.RoomTypeId && (s.Status == StayStatus.Booked || s.Status == StayStatus.InHouse) && s.Arrival < r.Departure && s.Departure > r.Arrival).Select(s => new { s.Arrival, s.Departure }).ToListAsync();
                var peak = r.Arrival.To(r.Departure).Max(d => held.Count(h => h.Arrival <= d && h.Departure > d));
                AppError.If(peak + r.Rooms.Count(w => w.RoomTypeId == a.RoomTypeId) > a.MaxRooms, "Hết phòng dành cho kênh này.");
            }
        }
        var promo = await FindPromo(r.PromoCode, r.Arrival, r.Departure);
        if (promo is not null) promo.Uses++;
        var guest = await SaveGuest(r.Guest, online && channel.Kind == ChannelKind.Website, !online);
        var res = new Reservation
        {
            Code = await NewCode(), Guest = guest, Channel = channel, ChannelId = channel.Id, PartnerId = r.PartnerId ?? channel.PartnerId, GroupName = r.GroupName.Cut(150), Arrival = r.Arrival, Departure = r.Departure,
            PromoCode = promo?.Code, PromoPercent = promo?.Percent ?? 0, ExternalRef = string.IsNullOrWhiteSpace(r.ExternalRef) ? null : r.ExternalRef.Cut(100), Note = r.Note.Cut(2000), GuestNote = r.GuestNote.Cut(2000), ArrivalTime = r.ArrivalTime.Cut(20),
            CreatedAt = Clock.UtcNow, CreatedById = me.Id, Secret = Guid.NewGuid(), Status = r.Hold ? ResStatus.Hold : ResStatus.Confirmed, HoldUntil = r.Hold ? Clock.UtcNow.AddMinutes(p.HoldMinutes) : null
        };
        foreach (var w in r.Rooms)
        {
            var type = book.Types.FirstOrDefault(t => t.Id == w.RoomTypeId && t.IsActive) ?? throw AppError.NotFound("Loại phòng");
            if (!plans.TryGetValue(w.RatePlanId, out var plan) || online && !plan.IsPublic && channel.Kind == ChannelKind.Website) throw AppError.NotFound("Gói giá");
            AppError.If(w.Adults < 1 || w.Adults > type.MaxAdults || w.Children < 0 || w.Children > type.MaxChildren, $"Phòng {type.Name} nhận tối đa {type.MaxAdults} người lớn và {type.MaxChildren} trẻ em.");
            AppError.If(w.Price is < 0, "Giá phòng không được âm.");
            var stay = new Stay { RoomTypeId = type.Id, RatePlanId = plan.Id, Arrival = r.Arrival, Departure = r.Departure, Adults = w.Adults, Children = w.Children };
            var own = online && channel.Kind == ChannelKind.Website ? null : w.Price;
            stay.Nights.AddRange(book.Nights(type, plan, r.Arrival, r.Departure, w.Adults, w.Children, channel.Markup, res.PromoPercent).Select(n => new StayNight { Date = n.Date, Price = own ?? n.Price }));
            stay.Guests.Add(new StayGuest { Guest = guest, Primary = true });
            if (w.RoomId is { } room && !online) await Assign(stay, room);
            res.Stays.Add(stay);
        }
        res.DepositDue = r.Deposit?.Whole() ?? (channel.Kind is ChannelKind.Direct or ChannelKind.Website ? (res.Stays.Sum(s => s.Nights.Sum(n => n.Price)) * p.DepositPercent / 100).Thousand() : 0);
        var folio = await NewFolio(FolioKind.Reservation, guest.FullName);
        res.Folios.Add(folio);
        db.Reservations.Add(res);
        await db.SaveChangesAsync();
        Log("Đặt phòng", $"{res.Code}, {guest.FullName}, {res.Stays.Count} phòng, {r.Arrival:dd/MM} đến {r.Departure:dd/MM/yyyy}, kênh {channel.Name}");
        return res;
    }
    private async Task<string> NewCode() { for (; ; ) { var c = Code(); if (!await db.Reservations.IgnoreQueryFilters().AnyAsync(x => x.Code == c)) return c; } }

    /// <summary>Nhả các đơn giữ chỗ đã quá hạn mà khách chưa báo chuyển tiền.</summary>
    public async Task<int> ExpireHolds()
    {
        var now = Clock.UtcNow;
        var list = await db.Reservations.Include(r => r.Stays).Include(r => r.Folios).ThenInclude(f => f.Payments).Where(r => r.Status == ResStatus.Hold && r.ClaimedAt == null && r.HoldUntil < now).ToListAsync();
        foreach (var r in list.Where(r => r.Folios.Sum(f => f.Paid()) == 0)) await Drop(r, ResStatus.Cancelled, "Quá hạn đặt cọc");
        return list.Count;
    }
    private async Task Drop(Reservation r, ResStatus to, string reason)
    {
        foreach (var s in r.Stays.Where(s => s.Status == StayStatus.Booked)) { s.Status = to == ResStatus.NoShow ? StayStatus.NoShow : StayStatus.Cancelled; s.RoomId = null; }
        (r.Status, r.CancelledAt, r.CancelReason, r.HoldUntil) = (to, Clock.UtcNow, reason, null);
        if (r.PromoCode is not null && to == ResStatus.Cancelled && await db.Promos.FirstOrDefaultAsync(p => p.Code == r.PromoCode) is { } promo) promo.Uses = Math.Max(0, promo.Uses - 1);
        var ids = r.Stays.Select(s => s.Id).ToList();
        foreach (var b in await db.ServiceBookings.Include(b => b.Uses).Where(b => b.StayId != null && ids.Contains(b.StayId.Value) && b.Status == ServiceStatus.Booked).ToListAsync()) CancelUse(b);
    }

    public void Confirm(Reservation r)
    {
        AppError.If(r.Status != ResStatus.Hold, "Đơn không ở trạng thái giữ chỗ.");
        (r.Status, r.HoldUntil, r.ClaimedAt) = (ResStatus.Confirmed, null, null);
        Log("Xác nhận đơn", r.Code);
    }

    /// <summary>Phí hủy theo gói giá: trong hạn miễn phí là 0, quá hạn mất đêm đầu, gói không hoàn mất toàn bộ. Không vượt số khách đã trả.</summary>
    public async Task<decimal> CancelFee(Reservation r)
    {
        var today = await Today();
        var full = r.Stays.Where(s => s.Status == StayStatus.Booked).Sum(s =>
            !s.RatePlan!.Refundable ? s.Nights.Sum(n => n.Price) : today > s.Arrival.AddDays(-s.RatePlan.FreeCancelDays) ? s.Nights.OrderBy(n => n.Date).FirstOrDefault()?.Price ?? 0 : 0);
        return Math.Min(full, Math.Max(0, r.Folios.Sum(f => f.Paid() - f.Charged())));
    }
    public async Task Cancel(Reservation r, string reason, bool waive = false, bool noShow = false)
    {
        AppError.If(r.Status is not (ResStatus.Hold or ResStatus.Confirmed), "Đơn này không còn hủy được.");
        AppError.If(waive && !me.Can("booking.waive"), "Chỉ quản lý được miễn phí hủy.");
        var fee = waive ? 0 : await CancelFee(r);
        if (fee > 0) await Charge(r.Folios.OrderBy(f => f.Id).First(f => f.ClosedAt is null), LineKind.Fee, noShow ? "Phí không đến" : "Phí hủy đặt phòng", fee);
        await Drop(r, noShow ? ResStatus.NoShow : ResStatus.Cancelled, reason.Need("lý do hủy"));
        Log(noShow ? "Khách không đến" : "Hủy đặt phòng", $"{r.Code}: {reason}. Phí {fee.Vnd()}");
    }

    /// <summary>Thêm một phòng vào đơn đã có, theo ngày của đơn.</summary>
    public async Task AddRoom(Reservation r, RoomWant w)
    {
        var from = r.Arrival < await Today() ? await Today() : r.Arrival;
        AppError.If(r.Departure <= from, "Đơn đã đến ngày đi, gia hạn trước khi thêm phòng.");
        var book = await Rates(from, r.Departure);
        var type = book.Types.FirstOrDefault(t => t.Id == w.RoomTypeId && t.IsActive) ?? throw AppError.NotFound("Loại phòng");
        var plan = await db.RatePlans.FirstOrDefaultAsync(p => p.Id == w.RatePlanId && p.IsActive) ?? throw AppError.NotFound("Gói giá");
        AppError.If(w.Adults < 1 || w.Adults > type.MaxAdults || w.Children < 0 || w.Children > type.MaxChildren, $"Phòng {type.Name} nhận tối đa {type.MaxAdults} người lớn và {type.MaxChildren} trẻ em.");
        await NeedRooms([(type.Id, from, r.Departure)]);
        var s = new Stay { RoomTypeId = type.Id, RatePlanId = plan.Id, Arrival = from, Departure = r.Departure, Adults = w.Adults, Children = w.Children };
        s.Nights.AddRange(book.Nights(type, plan, from, r.Departure, w.Adults, w.Children, r.Channel!.Markup, r.PromoPercent).Select(n => new StayNight { Date = n.Date, Price = w.Price ?? n.Price }));
        s.Guests.Add(new StayGuest { GuestId = r.GuestId, Primary = true });
        if (w.RoomId is { } room) await Assign(s, room);
        r.Stays.Add(s);
        Log("Thêm phòng vào đơn", $"{r.Code}: {type.Name}");
    }
    /// <summary>Bỏ một phòng khỏi đơn nhiều phòng.</summary>
    public async Task DropRoom(Reservation r, int stayId, string? reason)
    {
        var s = r.Stays.First(x => x.Id == stayId);
        AppError.If(s.Status != StayStatus.Booked, "Chỉ bỏ được phòng chưa nhận.");
        AppError.If(r.Stays.Count(x => x.Status is StayStatus.Booked or StayStatus.InHouse) == 1, "Đây là phòng cuối của đơn. Hủy cả đơn thay vì bỏ phòng.");
        (s.Status, s.RoomId) = (StayStatus.Cancelled, null);
        foreach (var b in await db.ServiceBookings.Include(b => b.Uses).Where(b => b.StayId == s.Id && b.Status == ServiceStatus.Booked).ToListAsync()) CancelUse(b);
        Span(r);
        Log("Bỏ phòng khỏi đơn", $"{r.Code}: {s.RoomType?.Name}. {reason}");
    }

    // ---------- Phòng ----------
    /// <summary>Xếp phòng cho lượt ở. Cơ sở dữ liệu chặn trùng, ở đây báo lỗi dễ hiểu hơn.</summary>
    public async Task Assign(Stay s, int? roomId)
    {
        if (roomId is null) { AppError.If(s.Status != StayStatus.Booked, "Khách đang ở, chỉ chuyển sang phòng khác được."); s.RoomId = null; s.Room = null; return; }
        var room = await db.Rooms.Include(x => x.RoomType).FirstOrDefaultAsync(x => x.Id == roomId && x.IsActive) ?? throw AppError.NotFound("Phòng");
        var from = s.Status == StayStatus.InHouse ? await Today() : s.Arrival;
        var to = s.Departure > from ? s.Departure : from.AddDays(1);
        AppError.If(await db.Stays.AnyAsync(x => x.Id != s.Id && x.RoomId == room.Id && (x.Status == StayStatus.Booked || x.Status == StayStatus.InHouse) && x.Arrival < s.Departure && x.Departure > s.Arrival)
            || db.Stays.Local.Any(x => x != s && x.RoomId == room.Id && x.Status is StayStatus.Booked or StayStatus.InHouse && x.RoomId == room.Id && x.Arrival < s.Departure && x.Departure > s.Arrival), $"Phòng {room.Number} đã có khách khác trong khoảng ngày này.");
        AppError.If(await db.Blocks.AnyAsync(b => b.RoomId == room.Id && b.ReleasedAt == null && b.From < to && b.To > from), $"Phòng {room.Number} đang khóa trong khoảng ngày này.");
        // Sang loại khác thì loại đó phải còn chỗ, kể cả cho các đơn chưa xếp phòng.
        var current = s.RoomId is { } old ? await db.Rooms.Where(x => x.Id == old).Select(x => x.RoomTypeId).FirstAsync() : s.RoomTypeId;
        if (room.RoomTypeId != current && s.Id != 0 || s.Id == 0 && room.RoomTypeId != s.RoomTypeId) await NeedRooms([(room.RoomTypeId, from, to)], [s.Id]);
        (s.RoomId, s.Room) = (room.Id, room);
    }

    public async Task MoveRoom(Stay s, int roomId, string? reason)
    {
        AppError.If(s.Status is not (StayStatus.Booked or StayStatus.InHouse), "Lượt ở đã kết thúc.");
        var old = s.Room;
        if (old?.Id == roomId) return;
        await Assign(s, roomId);
        if (s.Status == StayStatus.InHouse)
        {
            AppError.If(s.Room!.Hk is HkStatus.Dirty or HkStatus.Cleaning, $"Phòng {s.Room.Number} chưa dọn xong.");
            if (old is not null) { old.Hk = HkStatus.Dirty; await AddHk(old.Id, HkKind.Checkout); }
        }
        Log("Đổi phòng", $"{old?.Number ?? "chưa xếp"} sang {s.Room!.Number}. {reason}");
    }

    /// <summary>Đổi ngày ở. Đêm cũ giữ giá đã báo, đêm thêm tính theo bảng giá.</summary>
    public async Task ChangeDates(Stay s, DateOnly arrival, DateOnly departure)
    {
        var today = await Today();
        AppError.If(s.Status is not (StayStatus.Booked or StayStatus.InHouse), "Lượt ở đã kết thúc.");
        AppError.If(departure <= arrival, "Ngày đi phải sau ngày đến.");
        AppError.If(s.Status == StayStatus.InHouse && arrival != s.Arrival, "Khách đã nhận phòng, không đổi ngày đến được.");
        AppError.If(s.Status == StayStatus.Booked && arrival < today, "Ngày đến đã qua.");
        AppError.If(s.Status == StayStatus.InHouse && departure < today, "Ngày đi đã qua.");
        AppError.If(departure.DayNumber - arrival.DayNumber > 90, "Mỗi đơn tối đa 90 đêm.");
        var kind = s.RoomId is { } r0 ? await db.Rooms.Where(x => x.Id == r0).Select(x => x.RoomTypeId).FirstAsync() : s.RoomTypeId;
        var start = s.Status == StayStatus.InHouse ? today : arrival;
        if (departure > start) await NeedRooms([(kind, start, departure)], [s.Id]);
        if (s.RoomId is { } room)
        {
            AppError.If(await db.Stays.AnyAsync(x => x.Id != s.Id && x.RoomId == room && (x.Status == StayStatus.Booked || x.Status == StayStatus.InHouse) && x.Arrival < departure && x.Departure > arrival), "Phòng đã có khách khác trong khoảng ngày này. Đổi phòng trước.");
            AppError.If(await db.Blocks.AnyAsync(b => b.RoomId == room && b.ReleasedAt == null && b.From < departure && b.To > start), "Phòng bị khóa trong khoảng ngày này. Đổi phòng trước.");
        }
        AppError.If(s.Nights.Any(n => n.Posted && n.Date >= departure), "Đã ghi tiền phòng sau ngày đi mới.");
        s.Nights.RemoveAll(n => n.Date < arrival || n.Date >= departure);
        var res = s.Reservation ?? await db.Reservations.Include(x => x.Channel).Include(x => x.Stays).FirstAsync(x => x.Id == s.ReservationId);
        var channel = res.Channel ?? await db.Channels.FirstAsync(x => x.Id == res.ChannelId);
        var (book, plan) = (await Rates(arrival, departure), s.RatePlan ?? await db.RatePlans.FirstAsync(x => x.Id == s.RatePlanId));
        var type = book.Types.First(t => t.Id == s.RoomTypeId);
        foreach (var d in arrival.To(departure).Where(d => s.Nights.All(n => n.Date != d)))
            s.Nights.Add(new StayNight { Date = d, Price = book.Price(type, plan, d, s.Adults, s.Children, channel.Markup, res.PromoPercent) });
        Log("Đổi ngày", $"{res.Code}: {s.Arrival:dd/MM}–{s.Departure:dd/MM} thành {arrival:dd/MM}–{departure:dd/MM/yyyy}");
        (s.Arrival, s.Departure) = (arrival, departure);
        Span(res);
    }
    private static void Span(Reservation r)
    {
        var live = r.Stays.Where(s => s.Status is not (StayStatus.Cancelled or StayStatus.NoShow)).ToList();
        if (live.Count > 0) (r.Arrival, r.Departure) = (live.Min(s => s.Arrival), live.Max(s => s.Departure));
    }

    // ---------- Nhận, trả phòng ----------
    public async Task CheckIn(Reservation r, int stayId)
    {
        var s = r.Stays.FirstOrDefault(x => x.Id == stayId) ?? throw AppError.NotFound("Phòng");
        var today = await Today();
        AppError.If(r.Status == ResStatus.Hold, "Đơn còn đang giữ chỗ. Xác nhận đơn trước khi nhận phòng.");
        AppError.If(s.Status != StayStatus.Booked, "Phòng này không ở trạng thái chờ nhận.");
        AppError.If(s.Arrival > today, $"Ngày đến là {s.Arrival:dd/MM/yyyy}. Đổi ngày đến nếu khách tới sớm.");
        AppError.If(s.Arrival < today, "Ngày đến đã qua. Đổi ngày đến thành hôm nay trước khi nhận phòng.");
        AppError.If(s.Room is null, "Xếp phòng trước khi nhận.");
        AppError.If(s.Room!.Hk is HkStatus.Dirty or HkStatus.Cleaning, $"Phòng {s.Room.Number} chưa dọn xong.");
        AppError.If(await db.Stays.AnyAsync(x => x.Id != s.Id && x.RoomId == s.RoomId && x.Status == StayStatus.InHouse), $"Phòng {s.Room.Number} vẫn còn khách chưa trả.");
        AppError.If(await db.Blocks.AnyAsync(b => b.RoomId == s.RoomId && b.ReleasedAt == null && b.From <= today && b.To > today), $"Phòng {s.Room.Number} đang khóa.");
        AppError.If(s.Guests.All(g => string.IsNullOrWhiteSpace(g.Guest?.IdNumber)), "Nhập số giấy tờ của ít nhất một khách để khai báo tạm trú.");
        (s.Status, s.CheckedInAt, r.Status) = (StayStatus.InHouse, Clock.UtcNow, ResStatus.InHouse);
        Log("Nhận phòng", $"{r.Code}, phòng {s.Room.Number}");
    }

    /// <summary>Phụ thu trả muộn gợi ý theo giờ hiện tại: đến 15 giờ 30%, đến 18 giờ 50%, sau đó 100% giá đêm cuối.</summary>
    public async Task<decimal> LateFee(Stay s)
    {
        var p = await Property();
        if (s.Departure != p.BusinessDate || Clock.Today != p.BusinessDate) return 0;
        var now = TimeOnly.FromDateTime(Clock.Now);
        if (now <= p.CheckOut.AddMinutes(30)) return 0;
        var night = s.Nights.OrderByDescending(n => n.Date).FirstOrDefault()?.Price ?? 0;
        return (night * (now <= new TimeOnly(15, 0) ? 0.3m : now <= new TimeOnly(18, 0) ? 0.5m : 1)).Thousand();
    }

    /// <summary>Ghi tiền phòng cho các đêm đã ở đến trước ngày until mà chưa ghi.</summary>
    private async Task PostNights(Stay s, Folio f, DateOnly until)
    {
        foreach (var n in s.Nights.Where(n => !n.Posted && n.Date < until).OrderBy(n => n.Date))
        {
            await Charge(f, LineKind.Room, $"Phòng {s.Room?.Number}, đêm {n.Date:dd/MM/yyyy}", n.Price, link: l => (l.StayId, l.Night) = (s.Id, n.Date));
            n.Posted = true;
        }
    }

    public async Task CheckOut(Reservation r, int stayId, decimal lateFee = 0)
    {
        var s = r.Stays.FirstOrDefault(x => x.Id == stayId) ?? throw AppError.NotFound("Phòng");
        AppError.If(s.Status != StayStatus.InHouse, "Phòng này không có khách đang ở.");
        AppError.If(lateFee < 0, "Phụ thu không được âm.");
        var today = await Today();
        AppError.If(await db.Orders.AnyAsync(o => o.StayId == s.Id && o.Status == OrderStatus.Open), "Còn phiếu gọi món chưa ghi vào phòng hoặc chưa thanh toán.");
        var now = Clock.UtcNow;
        AppError.If(await db.ServiceBookings.AnyAsync(b => b.StayId == s.Id && (b.Status == ServiceStatus.Doing || b.Status == ServiceStatus.Booked && b.Start < now)), "Còn dịch vụ chưa hoàn tất hoặc chưa tính tiền.");
        var folio = r.Folios.OrderBy(f => f.Id).FirstOrDefault(f => f.ClosedAt is null) ?? throw new AppError("Đơn không còn hóa đơn đang mở.");
        // Về ngay trong ngày đến vẫn tính một đêm.
        var end = today > s.Arrival ? today : s.Arrival.AddDays(1);
        await PostNights(s, folio, end < s.Departure ? end : s.Departure);
        if (lateFee > 0) await Charge(folio, LineKind.Room, $"Phụ thu trả phòng muộn, phòng {s.Room!.Number}", lateFee, link: l => l.StayId = s.Id);
        var last = r.Stays.All(x => x.Id == s.Id || x.Status is not (StayStatus.InHouse or StayStatus.Booked));
        if (last)
            foreach (var f in r.Folios.Where(f => f.ClosedAt is null))
            {
                var b = f.Balance();
                AppError.If(b > 0, $"Hóa đơn {f.Code} còn {b.Vnd()} chưa thu.");
                AppError.If(b < 0, $"Hóa đơn {f.Code} thừa {(-b).Vnd()}, hoàn lại cho khách trước.");
                f.ClosedAt = now;
            }
        s.Nights.RemoveAll(n => !n.Posted);
        (s.Status, s.CheckedOutAt, s.Departure) = (StayStatus.Out, now, today < s.Departure ? today : s.Departure);
        s.Room!.Hk = HkStatus.Dirty;
        await AddHk(s.RoomId!.Value, HkKind.Checkout);
        foreach (var b in await db.ServiceBookings.Include(b => b.Uses).Where(b => b.StayId == s.Id && b.Status == ServiceStatus.Booked).ToListAsync()) CancelUse(b);
        if (last)
        {
            r.Status = ResStatus.CheckedOut;
            var spent = r.Folios.Sum(f => f.Lines.Where(l => l.VoidedAt == null && l.Kind != LineKind.Damage).Sum(l => l.Amount));
            r.Guest!.Spent += spent;
            r.Guest.StayCount++;
            r.Guest.Points += (int)(spent / await Setting("PointPer", 100_000));
        }
        Log("Trả phòng", $"{r.Code}, phòng {s.Room.Number}");
    }

    // ---------- Chốt ngày ----------
    public record AuditCheck(DateOnly Date, bool Ready, string? Blocker, List<object> Arrivals, List<object> Departures, int OpenOrders, int OpenShifts, int InHouse, decimal RoomRevenue);
    public async Task<AuditCheck> CheckDay()
    {
        var d = await Today();
        var late = await db.Stays.Where(s => s.Status == StayStatus.Booked && s.Arrival <= d).Select(s => new { s.Id, s.ReservationId, s.Reservation!.Code, Guest = s.Reservation.Guest!.FullName, Room = s.Room!.Number, s.Arrival }).ToListAsync();
        var over = await db.Stays.Where(s => s.Status == StayStatus.InHouse && s.Departure <= d).Select(s => new { s.Id, s.ReservationId, s.Reservation!.Code, Guest = s.Reservation.Guest!.FullName, Room = s.Room!.Number, s.Departure }).ToListAsync();
        var stays = await db.Stays.Include(s => s.Nights).Where(s => s.Status == StayStatus.InHouse).ToListAsync();
        var early = d > Clock.Today || d == Clock.Today && Clock.Now.Hour < 20;
        return new(d, !early && over.Count == 0, d > Clock.Today ? "Ngày này chưa tới." : early ? "Chốt ngày từ 20 giờ trở đi." : over.Count > 0 ? "Còn khách quá ngày đi. Trả phòng hoặc gia hạn trước." : null,
            [.. late], [.. over], await db.Orders.CountAsync(o => o.Status == OrderStatus.Open), await db.Shifts.CountAsync(s => s.ClosedAt == null), stays.Count, stays.Sum(s => s.Nights.Where(n => n.Date == d).Sum(n => n.Price)));
    }
    public async Task<DailyStat> CloseDay()
    {
        var p = await Property();
        var check = await CheckDay();
        AppError.If(!check.Ready, check.Blocker ?? "Chưa chốt được ngày.");
        var d = p.BusinessDate;
        foreach (var id in await db.Stays.Where(s => s.Status == StayStatus.Booked && s.Arrival <= d).Select(s => s.ReservationId).Distinct().ToListAsync())
        {
            var r = await Load(id);
            if (r.Status is ResStatus.Hold or ResStatus.Confirmed && r.Stays.All(s => s.Status != StayStatus.Booked || s.Arrival <= d)) await Cancel(r, "Không đến trong ngày " + d.ToString("dd/MM/yyyy"), noShow: true);
            else foreach (var s in r.Stays.Where(s => s.Status == StayStatus.Booked && s.Arrival <= d)) (s.Status, s.RoomId) = (StayStatus.NoShow, null);
        }
        await db.SaveChangesAsync();
        var stays = await db.Stays.Include(s => s.Nights).Include(s => s.Room).Where(s => s.Status == StayStatus.InHouse).ToListAsync();
        foreach (var s in stays) await PostNights(s, await MainFolio(s.ReservationId), d.AddDays(1));
        await db.SaveChangesAsync();
        var lines = await db.FolioLines.Where(l => l.Folio!.PropertyId == p.Id && l.Date == d && l.VoidedAt == null).Select(l => new { l.Kind, l.Against, l.Amount, l.Night }).ToListAsync();
        var stat = new DailyStat
        {
            Date = d, Rooms = await db.Rooms.CountAsync(r => r.IsActive), Blocked = await db.Blocks.Where(b => b.ReleasedAt == null && b.From <= d && b.To > d).Select(b => b.RoomId).Distinct().CountAsync(),
            Sold = stays.Count, Guests = stays.Sum(s => s.Adults + s.Children), RoomRevenue = lines.Where(l => (l.Against ?? l.Kind) == LineKind.Room).Sum(l => l.Amount), TotalRevenue = lines.Where(l => l.Kind != LineKind.Damage).Sum(l => l.Amount), ClosedAt = Clock.UtcNow, ClosedBy = me.Name
        };
        db.DailyStats.Add(stat);
        p.BusinessDate = d.AddDays(1);
        // Phòng có khách qua đêm cần dọn vào ngày mới.
        foreach (var s in stays.Where(s => s.Departure > p.BusinessDate)) { s.Room!.Hk = HkStatus.Dirty; await AddHk(s.RoomId!.Value, HkKind.Stayover); }
        Log("Chốt ngày", $"{d:dd/MM/yyyy}: {stat.Sold}/{stat.Rooms} phòng, doanh thu {stat.TotalRevenue.Vnd()}");
        return stat;
    }

    // ---------- Buồng phòng ----------
    public async Task<HkTask> AddHk(int roomId, HkKind kind, int? userId = null, string note = "", bool urgent = false)
    {
        var date = await Today();
        var t = db.HkTasks.Local.FirstOrDefault(x => x.RoomId == roomId && x.Status is HkTaskStatus.Open) ?? await db.HkTasks.FirstOrDefaultAsync(x => x.RoomId == roomId && x.Status == HkTaskStatus.Open)
                ?? db.HkTasks.Add(new HkTask { RoomId = roomId }).Entity;
        (t.Kind, t.Date) = (kind, date);
        if (note != "") t.Note = note;
        if (userId is not null) t.UserId = userId;
        if (urgent) t.Urgent = true;
        return t;
    }
    public async Task<HkTask> StepHk(int id, string step, string? note)
    {
        var t = await db.HkTasks.Include(x => x.Room).FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Việc dọn phòng");
        var lead = me.Can("hk.lead");
        AppError.If(!lead && t.UserId is not null && t.UserId != me.Id, "Việc này đã giao cho người khác.");
        switch (step)
        {
            case "start": AppError.If(t.Status != HkTaskStatus.Open, "Việc này đã bắt đầu."); (t.Status, t.StartedAt, t.UserId, t.Room!.Hk) = (HkTaskStatus.Doing, Clock.UtcNow, t.UserId ?? me.Id, HkStatus.Cleaning); break;
            case "done": AppError.If(t.Status != HkTaskStatus.Doing, "Bấm bắt đầu trước."); (t.Status, t.DoneAt, t.Room!.Hk) = (HkTaskStatus.Done, Clock.UtcNow, HkStatus.Clean); break;
            case "pass": AppError.If(!lead, "Chỉ tổ trưởng được kiểm phòng."); AppError.If(t.Status != HkTaskStatus.Done, "Phòng chưa dọn xong."); (t.Status, t.InspectedBy, t.Room!.Hk) = (HkTaskStatus.Passed, me.Name, HkStatus.Inspected); break;
            case "redo": AppError.If(!lead, "Chỉ tổ trưởng được kiểm phòng."); AppError.If(t.Status != HkTaskStatus.Done, "Phòng chưa dọn xong."); (t.Status, t.StartedAt, t.DoneAt, t.Room!.Hk) = (HkTaskStatus.Open, null, null, HkStatus.Dirty); break;
            default: throw new AppError("Thao tác không hợp lệ.");
        }
        if (!string.IsNullOrWhiteSpace(note)) t.Note = note.Cut(300);
        return t;
    }
}
