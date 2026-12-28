using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

public record DatesReq(DateOnly Arrival, DateOnly Departure);
public record ReasonReq(string? Reason, bool Waive = false);
public record PartyReq(int Adults, int Children, List<GuestReq> Guests);
public record PriceReq(List<Night> Nights);
public record EditResReq(string? GroupName, string? Note, string? GuestNote, string? ArrivalTime, int? PartnerId, decimal? Deposit, GuestReq? Guest);

public static class Booking
{

    /// <summary>Phòng trống theo loại kèm giá từng gói; dùng chung cho lễ tân và website.</summary>
    public static async Task<List<object>> Offers(Ops ops, DateOnly from, DateOnly to, int adults, int children, bool online, string? promo = null)
    {
        AppError.If(to <= from, "Ngày đi phải sau ngày đến.");
        AppError.If(to.DayNumber - from.DayNumber > 90, "Mỗi đơn tối đa 90 đêm, đặt trước tối đa 2 năm.");
        var (book, free) = (await ops.Rates(from, to), await ops.Free(from, to));
        var channel = await ops.Db.Channels.Include(c => c.Allots).AsNoTracking().FirstOrDefaultAsync(c => c.Kind == (online ? ChannelKind.Website : ChannelKind.Direct));
        var plans = await ops.Db.RatePlans.AsNoTracking().Where(p => p.IsActive && (!online || p.IsPublic)).OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync();
        var off = promo is null ? null : await ops.FindPromo(promo, from, to);
        return book.Types.Where(t => t.IsActive && t.MaxAdults >= adults && t.MaxChildren >= children).Select(t =>
        {
            var closed = book.Closed(t.Id, from, to);
            var left = from.To(to).Min(d => free[(t.Id, d)]);
            if (online && channel?.Allots.FirstOrDefault(a => a.RoomTypeId == t.Id) is { } a) left = Math.Min(left, a.MaxRooms);
            return (object)new
            {
                t.Id, t.Code, t.Name, t.NameEn, t.Description, t.DescriptionEn, t.Area, t.Bed, t.View, t.ViewEn, t.Balcony, t.PrivatePool, t.Amenities, t.BaseAdults, t.MaxAdults, t.MaxChildren, closed, left = online && closed != null ? 0 : Math.Max(0, left),
                plans = plans.Select(p => { var n = book.Nights(t, p, from, to, adults, children, online ? channel?.Markup ?? 0 : 0, off?.Percent ?? 0); return new { p.Id, p.Code, p.Name, p.NameEn, p.Meal, p.Refundable, p.FreeCancelDays, nights = n, total = n.Sum(x => x.Price) }; })
            };
        }).ToList();
    }

    /// <summary>Số giấy tờ hiện cho khách chỉ còn ba số cuối.</summary>
    private static string Hide(string id) => id.Length <= 3 ? id : new string('*', id.Length - 3) + id[^3..];

    public static object Detail(Reservation r, bool staff = true) => new
    {
        r.Id, r.Code, r.Status, r.Arrival, r.Departure, r.GroupName, r.PromoCode, r.PromoPercent, r.DepositDue, r.HoldUntil, r.ClaimedAt, r.GuestNote, r.ArrivalTime, r.CreatedAt, r.CancelReason, r.CancelledAt,
        note = staff ? r.Note : null, r.ExternalRef, r.PartnerId, channel = r.Channel!.Name, r.ChannelId,
        guest = staff ? r.Guest : new Guest { FullName = r.Guest!.FullName, Phone = r.Guest.Phone, Email = r.Guest.Email, Nationality = r.Guest.Nationality, IdNumber = Hide(r.Guest.IdNumber), IdType = r.Guest.IdType, Points = r.Guest.Points },
        stays = r.Stays.OrderBy(s => s.Id).Select(s => new
        {
            s.Id, s.Status, s.Arrival, s.Departure, s.Adults, s.Children, s.RoomTypeId, type = s.RoomType!.Name, typeEn = s.RoomType.NameEn, s.RoomId, room = s.Room?.Number, hk = s.Room?.Hk, s.RatePlanId, plan = s.RatePlan!.Name, planEn = s.RatePlan.NameEn, s.RatePlan.Meal, s.RatePlan.Refundable, s.RatePlan.FreeCancelDays, s.CheckedInAt, s.CheckedOutAt,
            nights = s.Nights.OrderBy(n => n.Date).Select(n => new { n.Date, n.Price, n.Posted }), guests = s.Guests.OrderByDescending(g => g.Primary).Select(g => new { g.Id, g.Primary, Guest = staff ? g.Guest : new Guest { Id = g.Guest!.Id, FullName = g.Guest.FullName, IdNumber = Hide(g.Guest.IdNumber) } })
        }),
        folios = r.Folios.OrderBy(f => f.Id).Select(f => new
        {
            f.Id, f.Code, f.Name, f.ClosedAt, f.BillTo, f.BillTaxCode, f.BillAddress, charged = f.Charged(), paid = f.Paid(), balance = f.Balance(),
            lines = f.Lines.Where(l => staff || l.VoidedAt == null).OrderBy(l => l.Date).ThenBy(l => l.Id).Select(l => { var x = Money.Split(l.Amount, l.ServicePercent, l.TaxPercent); return new { l.Id, l.Date, l.Kind, l.Text, l.Qty, l.Amount, l.ServicePercent, l.TaxPercent, x.Net, x.Service, x.Tax, l.StayId, l.OrderId, l.VoidedAt, l.VoidReason, l.VoidedBy }; }),
            payments = f.Payments.Where(p => staff || p.VoidedAt == null).OrderBy(p => p.Id).Select(p => new { p.Id, p.Code, p.Date, p.At, p.Kind, p.Method, p.Amount, p.Ref, p.VoidedAt, p.VoidReason, p.VoidedBy })
        }),
        // Tiền phòng của các đêm chưa ghi vào hóa đơn.
        unposted = r.Stays.Where(s => s.Status is StayStatus.Booked or StayStatus.InHouse).Sum(s => s.Nights.Where(n => !n.Posted).Sum(n => n.Price)),
        charged = r.Folios.Sum(f => f.Charged()), paid = r.Folios.Sum(f => f.Paid())
    };

    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/offers", async (DateOnly from, DateOnly to, int? adults, int? children, string? promo, Ops ops) => await Offers(ops, from, to, adults ?? 1, children ?? 0, false, promo)).Needs("booking.add");
        api.MapPost("/reservations", async (BookReq r, Ops ops) => { var x = await ops.Run(async () => { await ops.ExpireHolds(); return await ops.Book(r); }); return new { x.Id, x.Code }; }).Needs("booking.add");
        api.MapGet("/reservations", async (ResortDb db, string? tab, string? q, DateOnly? from, DateOnly? to, int? channelId, int? page, int? size) =>
        {
            var today = await db.Properties.Where(p => p.Id == db.Prop).Select(p => p.BusinessDate).FirstAsync();
            var x = db.Reservations.AsQueryable();
            if (!string.IsNullOrWhiteSpace(q)) { var like = $"%{q.Trim()}%"; x = x.Where(r => EF.Functions.ILike(r.Code, like) || EF.Functions.ILike(r.Guest!.FullName, like) || r.Guest.Phone.Contains(q.Trim()) || EF.Functions.ILike(r.GroupName, like) || r.ExternalRef == q.Trim() || r.Stays.Any(s => s.Room!.Number == q.Trim() && s.Status == StayStatus.InHouse)); }
            else x = tab switch
            {
                "arrivals" => x.Where(r => r.Stays.Any(s => s.Status == StayStatus.Booked && s.Arrival <= today)),
                "departures" => x.Where(r => r.Stays.Any(s => s.Status == StayStatus.InHouse && s.Departure <= today)),
                "inhouse" => x.Where(r => r.Status == ResStatus.InHouse),
                "claims" => x.Where(r => r.Status == ResStatus.Hold),
                "cancelled" => x.Where(r => r.Status == ResStatus.Cancelled || r.Status == ResStatus.NoShow),
                "upcoming" => x.Where(r => r.Status == ResStatus.Confirmed && r.Arrival >= today),
                _ => x
            };
            if (from is { } f) x = x.Where(r => r.Departure >= f);
            if (to is { } t) x = x.Where(r => r.Arrival <= t);
            if (channelId is { } c) x = x.Where(r => r.ChannelId == c);
            x = tab is "claims" ? x.OrderByDescending(r => r.ClaimedAt != null).ThenBy(r => r.HoldUntil) : tab is "upcoming" or "arrivals" ? x.OrderBy(r => r.Arrival).ThenBy(r => r.Id) : tab is "inhouse" or "departures" ? x.OrderBy(r => r.Departure).ThenBy(r => r.Id) : x.OrderByDescending(r => r.Id);
            return await x.Select(r => new
            {
                r.Id, r.Code, r.Status, r.Arrival, r.Departure, r.GroupName, Guest = r.Guest!.FullName, r.Guest.Phone, r.Guest.Vip, Channel = r.Channel!.Name, r.CreatedAt, r.HoldUntil, r.ClaimedAt, r.DepositDue, r.ArrivalTime,
                Rooms = r.Stays.Where(s => s.Status != StayStatus.Cancelled).OrderBy(s => s.Id).Select(s => new { s.Id, Type = s.RoomType!.Name, Room = s.Room!.Number, s.Status }).ToList(),
                Total = r.Stays.Sum(s => s.Nights.Sum(n => n.Price)), Paid = r.Folios.Sum(f => f.Payments.Where(p => p.VoidedAt == null).Sum(p => p.Amount))
            }).Paged(page ?? 1, size);
        });
        api.MapGet("/reservations/{id:int}", async (int id, Ops ops) => { var r = await ops.Load(id); return new { r = Detail(r), cancelFee = r.Status is ResStatus.Hold or ResStatus.Confirmed ? await ops.CancelFee(r) : 0 }; });
        api.MapPut("/reservations/{id:int}", (int id, EditResReq r, Ops ops) => ops.Run(async () =>
        {
            var x = await ops.Load(id);
            (x.GroupName, x.Note, x.GuestNote, x.ArrivalTime, x.PartnerId) = (r.GroupName.Cut(150), r.Note.Cut(2000), r.GuestNote.Cut(2000), r.ArrivalTime.Cut(20), r.PartnerId);
            if (r.Deposit is { } d) { AppError.If(d < 0, "Tiền cọc không được âm."); x.DepositDue = d; }
            if (r.Guest is { } g) await ops.SaveGuest(g with { Id = x.GuestId });
        })).Needs("booking.edit");
        api.MapPost("/reservations/{id:int}/confirm", (int id, Ops ops) => ops.Run(async () => ops.Confirm(await ops.Load(id)))).Needs("booking.edit");
        // Tiền chuyển khoản đã về: ghi cọc và xác nhận đơn.
        api.MapPost("/reservations/{id:int}/deposit", (int id, PayReq r, Ops ops) => ops.Run(async () =>
        {
            var x = await ops.Load(id);
            AppError.If(x.Status is ResStatus.Cancelled or ResStatus.NoShow or ResStatus.CheckedOut, "Đơn không còn nhận cọc.");
            await ops.Pay(await ops.MainFolio(id), r with { Kind = PayKind.Deposit });
            if (x.Status == ResStatus.Hold) ops.Confirm(x);
        })).Needs("booking.deposit");
        api.MapPost("/reservations/{id:int}/cancel", (int id, ReasonReq r, Ops ops) => ops.Run(async () => await ops.Cancel(await ops.Load(id), r.Reason ?? "", r.Waive))).Needs("booking.edit");
        api.MapPost("/reservations/{id:int}/no-show", (int id, ReasonReq r, Ops ops) => ops.Run(async () => { var x = await ops.Load(id); AppError.If(x.Arrival > await ops.Today(), "Chưa đến ngày nhận phòng."); await ops.Cancel(x, r.Reason ?? "Khách không đến", r.Waive, true); })).Needs("booking.checkin");
        api.MapPost("/reservations/{id:int}/rooms", (int id, RoomWant w, Ops ops) => ops.Run(async () =>
        {
            var x = await ops.Load(id);
            AppError.If(x.Status is not (ResStatus.Hold or ResStatus.Confirmed or ResStatus.InHouse), "Đơn đã kết thúc.");
            await ops.AddRoom(x, w);
        })).Needs("booking.edit");

        var s = api.MapGroup("/stays");
        s.MapGet("/{id:int}/late-fee", async (int id, Ops ops) => new { fee = await ops.LateFee(await ops.Db.Stays.Include(x => x.Nights).FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Phòng")) });
        s.MapGet("/{id:int}/rooms", async (int id, Ops ops) =>
        {
            var (db, x) = (ops.Db, await ops.Db.Stays.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Phòng"));
            var from = x.Status == StayStatus.InHouse ? await ops.Today() : x.Arrival;
            return await db.Rooms.Where(r => r.IsActive && r.Id != x.RoomId && !db.Stays.Any(o => o.Id != id && o.RoomId == r.Id && (o.Status == StayStatus.Booked || o.Status == StayStatus.InHouse) && o.Arrival < x.Departure && o.Departure > x.Arrival) && !db.Blocks.Any(b => b.RoomId == r.Id && b.ReleasedAt == null && b.From < x.Departure && b.To > from))
                .OrderBy(r => r.RoomTypeId != x.RoomTypeId).ThenBy(r => db.Stays.Any(o => o.RoomId == r.Id && o.Status == StayStatus.InHouse)).ThenBy(r => r.Number)
                .Select(r => new { r.Id, r.Number, r.Zone, Type = r.RoomType!.Name, Same = r.RoomTypeId == x.RoomTypeId, r.Hk, Busy = db.Stays.Any(o => o.Id != id && o.RoomId == r.Id && o.Status == StayStatus.InHouse) }).ToListAsync();
        });
        s.MapPost("/{id:int}/room", (int id, int? roomId, string? reason, Ops ops) => ops.Run(async () => { var x = await One(ops, id); if (roomId is null) await ops.Assign(x, null); else await ops.MoveRoom(x, roomId.Value, reason); })).Needs("booking.edit");
        s.MapPost("/{id:int}/dates", (int id, DatesReq r, Ops ops) => ops.Run(async () => await ops.ChangeDates(await One(ops, id), r.Arrival, r.Departure))).Needs("booking.edit");
        s.MapPost("/{id:int}/prices", (int id, PriceReq r, Ops ops) => ops.Run(async () =>
        {
            var x = await One(ops, id);
            AppError.If(r.Nights.Any(n => n.Price < 0), "Giá phòng không được âm.");
            foreach (var n in r.Nights) if (x.Nights.FirstOrDefault(m => m.Date == n.Date && !m.Posted) is { } m) m.Price = n.Price.Whole();
            ops.Log("Sửa giá phòng", $"{x.Reservation!.Code}: {string.Join(", ", r.Nights.Select(n => $"{n.Date:dd/MM} {n.Price.Vnd()}"))}");
        })).Needs("booking.price");
        s.MapPost("/{id:int}/party", (int id, PartyReq r, Ops ops) => ops.Run(async () =>
        {
            var x = await One(ops, id);
            AppError.If(r.Adults < 1 || r.Children < 0 || r.Adults > x.RoomType!.MaxAdults + 1 || r.Children > x.RoomType.MaxChildren + 1, "Số khách vượt sức chứa của phòng.");
            (x.Adults, x.Children) = (r.Adults, r.Children);
            await SaveParty(ops, x, r.Guests);
        })).Needs("booking.edit");
        s.MapPost("/{id:int}/check-in", (int id, Ops ops) => ops.Run(async () => await ops.CheckIn(await ops.Load((await One(ops, id)).ReservationId), id))).Needs("booking.checkin");
        s.MapPost("/{id:int}/check-out", (int id, decimal? lateFee, Ops ops) => ops.Run(async () => await ops.CheckOut(await ops.Load((await One(ops, id)).ReservationId), id, lateFee ?? 0))).Needs("booking.checkin");
        s.MapPost("/{id:int}/cancel", (int id, ReasonReq r, Ops ops) => ops.Run(async () => await ops.DropRoom(await ops.Load((await One(ops, id)).ReservationId), id, r.Reason))).Needs("booking.edit");
        // Khách đang ở, để ghi chi phí vào phòng.
        s.MapGet("/in-house", async (ResortDb db, string? q) => await db.Stays.Where(x => x.Status == StayStatus.InHouse && (q == null || x.Room!.Number.Contains(q) || EF.Functions.ILike(x.Reservation!.Guest!.FullName, $"%{q}%"))).OrderBy(x => x.Room!.Number).Select(x => new { x.Id, Room = x.Room!.Number, Guest = x.Reservation!.Guest!.FullName, x.Departure, x.Adults, x.Children, x.RatePlan!.Meal }).ToListAsync());

        // ---------- Sơ đồ phòng theo ngày ----------
        api.MapGet("/rack", async (DateOnly from, int? days, Ops ops) =>
        {
            var db = ops.Db; var to = from.AddDays(Math.Clamp(days ?? 14, 7, 45));
            var free = await ops.Free(from, to);
            return new
            {
                today = await ops.Today(), from, to,
                types = await db.RoomTypes.Where(t => t.IsActive).OrderBy(t => t.SortOrder).ThenBy(t => t.Id).Select(t => new { t.Id, t.Name, t.Code }).ToListAsync(),
                rooms = await db.Rooms.Where(r => r.IsActive).OrderBy(r => r.Number).Select(r => new { r.Id, r.Number, r.Zone, r.RoomTypeId, r.Hk }).ToListAsync(),
                free = free.Select(x => new { type = x.Key.Type, date = x.Key.Date, left = x.Value }),
                blocks = await db.Blocks.Where(b => b.ReleasedAt == null && b.From < to && b.To > from).Select(b => new { b.Id, b.RoomId, b.From, b.To, b.Reason }).ToListAsync(),
                stays = await db.Stays.Where(x => x.Status != StayStatus.Cancelled && x.Status != StayStatus.NoShow && x.Arrival < to && x.Departure >= from && x.Departure > x.Arrival).Select(x => new { x.Id, x.ReservationId, x.Reservation!.Code, x.RoomId, x.RoomTypeId, x.Status, Res = x.Reservation.Status, Guest = x.Reservation.Guest!.FullName, x.Reservation.Guest.Vip, x.Reservation.GroupName, x.Arrival, x.Departure, x.Adults, x.Children }).ToListAsync()
            };
        });

        // ---------- Chốt ngày ----------
        api.MapGet("/night-audit", async (Ops ops) => await ops.CheckDay()).Needs("nightaudit.view");
        api.MapPost("/night-audit", (Ops ops) => ops.Run(ops.CloseDay)).Needs("nightaudit.run");

        // ---------- Khách ----------
        api.MapGet("/guests", async (ResortDb db, string? q, int? page, int? size) => await db.Guests.Where(g => q == null || EF.Functions.ILike(g.FullName, $"%{q}%") || g.Phone.Contains(q) || g.IdNumber.Contains(q.ToUpper())).OrderByDescending(g => g.Vip).ThenByDescending(g => g.Spent).ThenBy(g => g.Id).Paged(page ?? 1, size)).Needs("guest.view");
        api.MapGet("/guests/{id:int}", async (int id, ResortDb db) => new
        {
            guest = await db.Guests.FindAsync(id) ?? throw AppError.NotFound("Khách"),
            stays = await db.StayGuests.IgnoreQueryFilters().Where(x => x.GuestId == id).Join(db.Stays.IgnoreQueryFilters(), x => x.StayId, x => x.Id, (_, x) => x).OrderByDescending(x => x.Arrival).Take(50).Select(x => new { x.Id, x.Reservation!.Code, Property = x.Property!.Name, Room = x.Room!.Number, x.Arrival, x.Departure, x.Status, Total = x.Nights.Sum(n => n.Price) }).ToListAsync()
        }).Needs("guest.view");
        api.MapPut("/guests/{id:int}", async (int id, GuestReq r, Ops ops) => await ops.Run(async () => { await ops.SaveGuest(r with { Id = id }, false); })).Needs("guest.edit");
        // Danh sách khách lưu trú để khai báo tạm trú.
        api.MapGet("/residence", async (ResortDb db, DateOnly date) => await db.StayGuests.Join(db.Stays.Where(x => (x.Status == StayStatus.InHouse || x.Status == StayStatus.Out) && x.Arrival <= date && x.Departure > date), g => g.StayId, x => x.Id, (g, x) => new { g.Id, g.Guest!.FullName, g.Guest.BirthDate, g.Guest.Gender, g.Guest.Nationality, g.Guest.IdType, g.Guest.IdNumber, g.Guest.Address, Room = x.Room!.Number, x.Arrival, x.Departure }).OrderBy(x => x.Room).ToListAsync()).Needs("guest.residence");

        // ---------- Khách yêu cầu, đánh giá ----------
        api.MapGet("/requests", async (ResortDb db, bool? open) => await db.Requests.Where(x => open != true || x.Status == RequestStatus.Open || x.Status == RequestStatus.Doing).OrderByDescending(x => x.Id).Take(200).Select(x => new { x.Id, x.Kind, x.Text, x.Status, x.At, x.DoneAt, Room = x.Stay!.Room!.Number, Guest = x.Stay.Reservation!.Guest!.FullName, User = x.User!.FullName }).ToListAsync());
        api.MapPost("/requests", (GuestRequest r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(!await ops.Db.Stays.AnyAsync(x => x.Id == r.StayId && x.Status == StayStatus.InHouse), "Khách không còn ở.");
            ops.Db.Requests.Add(new GuestRequest { StayId = r.StayId, Kind = r.Kind.Need("loại yêu cầu", 50), Text = r.Text.Cut(1000), At = Clock.UtcNow });
        }));
        api.MapPost("/requests/{id:int}/{status}", (int id, RequestStatus status, Ops ops) => ops.Run(async () =>
        {
            var x = await ops.Db.Requests.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Yêu cầu");
            (x.Status, x.UserId, x.DoneAt) = (status, ops.Me.Id, status == RequestStatus.Done ? Clock.UtcNow : null);
        }));
        api.MapGet("/feedbacks", async (ResortDb db, int? page, int? size) => await db.Feedbacks.OrderByDescending(x => x.Id).Select(x => new { x.Id, x.At, x.Room, x.Service, x.Food, x.Comment, x.Reply, Guest = x.Stay!.Reservation!.Guest!.FullName, RoomNo = x.Stay.Room!.Number }).Paged(page ?? 1, size));
        api.MapPost("/feedbacks/{id:int}/reply", (int id, ReasonReq r, Ops ops) => ops.Run(async () => { var x = await ops.Db.Feedbacks.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Đánh giá"); x.Reply = r.Reason.Need("nội dung trả lời", 2000); })).Needs("guest.edit");
    }

    public static async Task<Stay> One(Ops ops, int id) => await ops.Db.Stays.Include(x => x.Nights).Include(x => x.Room).Include(x => x.RoomType).Include(x => x.RatePlan).Include(x => x.Guests).Include(x => x.Reservation).ThenInclude(r => r!.Channel).Include(x => x.Reservation).ThenInclude(r => r!.Stays).FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Phòng");
    /// <summary>Ghi lại danh sách khách trong phòng; khách đầu tiên là người đại diện.</summary>
    public static async Task SaveParty(Ops ops, Stay x, List<GuestReq> guests, bool trusted = true)
    {
        AppError.If(guests.Count == 0, "Cần ít nhất một khách.");
        AppError.If(guests.Count > x.Adults + x.Children, "Danh sách khách nhiều hơn số khách của phòng.");
        var list = new List<Guest>();
        foreach (var g in guests) list.Add(await ops.SaveGuest(g, false, trusted));
        await ops.Db.SaveChangesAsync();
        AppError.If(list.Select(g => g.Id).Distinct().Count() != list.Count, "Có khách nhập trùng.");
        x.Guests.RemoveAll(g => list.All(n => n.Id != g.GuestId));
        foreach (var g in list) if (x.Guests.All(o => o.GuestId != g.Id)) x.Guests.Add(new StayGuest { GuestId = g.Id, Guest = g });
        foreach (var g in x.Guests) g.Primary = g.GuestId == list[0].Id;
    }
}
