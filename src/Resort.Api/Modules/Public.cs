using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

public record PublicBookReq(DateOnly Arrival, DateOnly Departure, List<RoomWant> Rooms, string FullName, string Phone, string? Email, string? PromoCode, string? GuestNote, string? ArrivalTime);
public record InquiryReq(string Name, EventKind Kind, DateOnly Date, int Guests, string Customer, string Phone, string? Email, string? Note);
public record GuestLoginReq(string Code, string Phone);

/// <summary>Website khách: không cần đăng nhập, giới hạn số lần gọi mỗi phút.</summary>
public static class PublicApi
{
    private static async Task<Property> Enter(ResortDb db, string code)
    {
        var p = await db.Properties.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code.ToUpper() && x.IsActive) ?? throw AppError.NotFound("Cơ sở");
        db.Prop = p.Id;
        return p;
    }
    private static object Card(Property p, Dictionary<string, List<Guid>> img) => new { p.Code, p.Name, p.Kind, p.City, p.Address, p.Phone, p.Email, p.Scene, p.Intro, p.IntroEn, p.Policy, p.PolicyEn, p.CheckIn, p.CheckOut, p.DepositPercent, p.HoldMinutes, p.LegalName, p.TaxCode, images = img.GetValueOrDefault($"property:{p.Id}") ?? [] };

    /// <summary>Trang đơn cho khách, kèm mã QR đặt cọc khi còn giữ chỗ.</summary>
    public static async Task<object> Page(Ops ops, Reservation r, bool payhub = false)
    {
        var p = await ops.Property();
        var due = Math.Max(0, r.DepositDue - r.Folios.Sum(f => f.Paid()));
        return new
        {
            payhub = payhub ? PayHubLink.Due(r).Whole() : 0,
            property = new { p.Code, p.Name, p.Address, p.Phone, p.Email, p.CheckIn, p.CheckOut, p.City, p.Scene }, r = Booking.Detail(r, false), secret = r.Secret.ToString("N"), total = r.Stays.Where(s => s.Status is not (StayStatus.Cancelled or StayStatus.NoShow)).Sum(s => s.Nights.Sum(n => n.Price)),
            deposit = r.Status == ResStatus.Hold && due > 0 && p.BankAccount != "" ? new { amount = due, p.BankAccount, p.BankHolder, p.BankBin, content = "RH " + r.Code, qr = VietQr.Payload(p.BankBin, p.BankAccount, due, "RH " + r.Code) } : null,
            cancelFee = r.Status is ResStatus.Hold or ResStatus.Confirmed ? await ops.CancelFee(r) : (decimal?)null
        };
    }
    private static async Task<Reservation> Find(Ops ops, string code, string key)
    {
        code = code.Trim().ToUpperInvariant();
        var x = Guid.TryParse(key, out var k) ? await ops.Db.Reservations.IgnoreQueryFilters().Where(r => r.Code == code && r.Secret == k).Select(r => new { r.Id, r.PropertyId }).FirstOrDefaultAsync() : null;
        if (x is null) throw AppError.NotFound("Đơn đặt phòng");
        ops.Db.Prop = x.PropertyId;
        return await ops.Load(x.Id);
    }

    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/properties", async (ResortDb db) =>
        {
            var list = await db.Properties.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Id).ToListAsync();
            var img = await Files.Images(db, list.Select(p => $"property:{p.Id}"));
            var from = await db.RoomTypes.IgnoreQueryFilters().Where(t => t.IsActive).GroupBy(t => t.PropertyId).Select(x => new { x.Key, P = x.Min(t => t.Weekday) }).ToDictionaryAsync(x => x.Key, x => x.P);
            return list.Select(p => new { card = Card(p, img), from = from.GetValueOrDefault(p.Id) });
        });
        g.MapGet("/properties/{code}", async (string code, ResortDb db) =>
        {
            var p = await Enter(db, code);
            var types = await db.RoomTypes.Where(t => t.IsActive).OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync();
            var services = await db.Services.Where(s => s.IsActive && s.IsPublic).OrderBy(s => s.Kind).ThenBy(s => s.Id).ToListAsync();
            var img = await Files.Images(db, [$"property:{p.Id}", .. types.Select(t => $"roomtype:{t.Id}"), .. services.Select(s => $"service:{s.Id}")]);
            return new
            {
                card = Card(p, img),
                types = types.Select(t => new { t.Id, t.Name, t.NameEn, t.Description, t.DescriptionEn, t.Area, t.Bed, t.View, t.ViewEn, t.Balcony, t.PrivatePool, t.Amenities, t.MaxAdults, t.MaxChildren, from = t.Weekday, images = img.GetValueOrDefault($"roomtype:{t.Id}") ?? [] }),
                outlets = await db.Outlets.Where(o => o.IsActive).OrderBy(o => o.Id).Select(o => new { o.Id, o.Name, o.NameEn, o.Kind, o.Open, o.Close, o.Intro, o.IntroEn, o.TakesBookings }).ToListAsync(),
                services = services.Select(s => new { s.Id, s.Kind, s.Name, s.NameEn, s.Description, s.DescriptionEn, s.Price, s.ChildPrice, s.Minutes, images = img.GetValueOrDefault($"service:{s.Id}") ?? [] }),
                venues = await db.Venues.Where(v => v.IsActive).OrderBy(v => v.Id).Select(v => new { v.Id, v.Name, v.NameEn, v.Area, v.Theatre, v.Banquet }).ToListAsync(),
                feedbacks = await db.Feedbacks.Where(f => f.Comment != "" && f.Room + f.Service >= 8).OrderByDescending(f => f.Id).Take(40).Select(f => new { f.Id, f.Comment, f.Room, f.Service, Guest = f.Stay!.Reservation!.Guest!.FullName, f.At }).ToListAsync().ContinueWith(t => t.Result.DistinctBy(f => f.Comment).Take(4).Select(f => new { f.Id, f.Comment, f.Room, f.Service, guest = Mask(f.Guest), f.At }))
            };
        });
        g.MapGet("/properties/{code}/offers", async (string code, DateOnly from, DateOnly to, int adults, int? children, string? promo, Ops ops) =>
        {
            var p = await Enter(ops.Db, code);
            AppError.If(from < p.BusinessDate, "Ngày đến đã qua.");
            await ops.Run(ops.ExpireHolds);
            var img = await Files.Images(ops.Db, (await ops.Db.RoomTypes.Select(t => t.Id).ToListAsync()).Select(i => $"roomtype:{i}"));
            return new { offers = await Booking.Offers(ops, from, to, adults, children ?? 0, true, string.IsNullOrWhiteSpace(promo) ? null : promo), images = img.ToDictionary(x => x.Key.Split(':')[1], x => x.Value) };
        });
        g.MapGet("/properties/{code}/menu", async (string code, int outletId, ResortDb db) =>
        {
            await Enter(db, code);
            var items = await db.MenuItems.Where(m => m.IsActive && (m.OutletIds.Count == 0 || m.OutletIds.Contains(outletId))).OrderBy(m => m.Category!.SortOrder).ThenBy(m => m.Id).Select(m => new { m.Id, m.CategoryId, Category = m.Category!.Name, CategoryEn = m.Category.NameEn, m.Name, m.NameEn, m.Description, m.DescriptionEn, m.Price, m.Available }).ToListAsync();
            var img = await Files.Images(db, items.Select(i => $"menu:{i.Id}"));
            return items.Select(i => new { i.Id, i.CategoryId, i.Category, i.CategoryEn, i.Name, i.NameEn, i.Description, i.DescriptionEn, i.Price, i.Available, image = img.GetValueOrDefault($"menu:{i.Id}")?.FirstOrDefault() });
        });
        g.MapPost("/properties/{code}/book", async (string code, PublicBookReq r, Ops ops) =>
        {
            await Enter(ops.Db, code);
            var phone = r.Phone.Phone();
            return await ops.Run(async () =>
            {
                await ops.ExpireHolds();
                AppError.If(await ops.Db.Reservations.CountAsync(x => x.Status == ResStatus.Hold && x.Guest!.Phone == phone) >= 3, "Số điện thoại này đang có 3 đơn chờ đặt cọc. Đặt cọc hoặc hủy bớt trước khi đặt thêm.");
                AppError.If(string.IsNullOrWhiteSpace(r.Email), "Email không hợp lệ.");
                var x = await ops.Book(new BookReq(r.Arrival, r.Departure, new GuestReq(r.FullName, phone, r.Email), r.Rooms, PromoCode: r.PromoCode, GuestNote: r.GuestNote, ArrivalTime: r.ArrivalTime, Hold: true), true);
                return new { x.Code, key = x.Secret.ToString("N") };
            });
        });
        g.MapGet("/bookings/{code}", async (string code, string key, Ops ops, PayHubGate gate) => await Page(ops, await Find(ops, code, key), gate.On));
        g.MapPost("/bookings/{code}/payhub", async (string code, string key, Ops ops, PayHubGate gate) => { var r = await Find(ops, code, key); return await PayHubLink.Start(gate, r, $"/don/{r.Code}?key={key}"); });
        g.MapPost("/bookings/find", async (GuestLoginReq r, ResortDb db) =>
        {
            var x = await Match(db, r);
            return new { x.Code, key = x.Secret.ToString("N") };
        });
        g.MapPost("/bookings/{code}/claim", async (string code, string key, Ops ops) =>
        {
            var id = (await Find(ops, code, key)).Id;
            await ops.Run(async () =>
            {
                var r = await ops.Load(id);
                AppError.If(r.Status != ResStatus.Hold, "Đơn không ở trạng thái giữ chỗ.");
                (r.ClaimedAt, r.HoldUntil) = (r.ClaimedAt ?? Clock.UtcNow, null); // lễ tân đối chiếu, không tự nhả nữa
            });
        });
        g.MapPost("/bookings/{code}/cancel", async (string code, string key, Ops ops) =>
        {
            var id = (await Find(ops, code, key)).Id;
            await ops.Run(async () => await ops.Cancel(await ops.Load(id), "Khách hủy trên website"));
        });
        g.MapPost("/properties/{code}/tables", async (string code, TableBookingReq r, Ops ops) =>
        {
            await Enter(ops.Db, code);
            return await ops.Run(async () => { var b = await Dining.BookTable(ops, r with { TableId = null }); return new { b.Code }; });
        });
        g.MapPost("/properties/{code}/events", async (string code, InquiryReq r, Ops ops) =>
        {
            await Enter(ops.Db, code);
            return await ops.Run(async () =>
            {
                AppError.If(r.Date < Clock.Today, "Giờ này đã qua.");
                AppError.If(r.Guests is < 1 or > 5000, "Số khách không hợp lệ.");
                var e = new Event { Code = await ops.Number("SK"), Name = r.Name.Need("tên sự kiện"), Kind = r.Kind, Start = r.Date.At(new(9, 0)), End = r.Date.At(new(17, 0)), Guests = r.Guests, Customer = r.Customer.Need("họ tên"), Phone = r.Phone.Phone(), Email = r.Email.Mail(), Note = r.Note.Cut(3000), CreatedAt = Clock.UtcNow };
                ops.Db.Events.Add(e);
                return new { e.Code };
            });
        });
        // Khách vào app bằng mã đặt phòng và số điện thoại.
        g.MapPost("/guest-login", async (GuestLoginReq r, ResortDb db, IConfiguration cfg) =>
        {
            var x = await Match(db, r);
            return new { token = Users.Token(cfg, TimeSpan.FromDays(30), new("rid", x.Id.ToString()), new("role", "Guest"), new("stamp", x.Secret.ToString("N"))) };
        });
    }
    private static string Mask(string name) { var p = name.Split(' ', StringSplitOptions.RemoveEmptyEntries); return p.Length < 2 ? name : p[0] + " " + string.Join(" ", p.Skip(1).Select(x => x[..1].ToUpper() + ".")); }
    private static async Task<Reservation> Match(ResortDb db, GuestLoginReq r)
    {
        var (code, phone) = (r.Code.Cut(10).ToUpperInvariant(), r.Phone.Phone());
        Attempts.Check(code); Attempts.Check(phone);
        var x = await db.Reservations.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.Code == code && x.Guest!.Phone == phone);
        if (x is null) { Attempts.Fail(code); Attempts.Fail(phone); throw new AppError("Không tìm thấy đơn với mã và số điện thoại này.", 404); }
        Attempts.Clear(code); Attempts.Clear(phone);
        return x;
    }
}

/// <summary>App của khách, chỉ trong phạm vi đơn của mình.</summary>
public static class GuestApi
{
    public record RequestReq(string Kind, string? Text);
    public record GuestOrderReq(int OutletId, List<DishReq> Dishes, string? Note);
    public record GuestServiceReq(int ServiceId, DateTimeOffset Start, int Adults = 1, int Children = 0, string? Note = null);
    public record FeedbackReq(int Room, int Service, int Food, string? Comment);
    public record PartyReq2(int StayId, List<GuestReq> Guests);

    private static async Task<Stay> Living(Ops ops) => await ops.Db.Stays.OrderBy(s => s.Id).FirstOrDefaultAsync(s => s.ReservationId == ops.Me.ReservationId && s.Status == StayStatus.InHouse) ?? throw new AppError("Chỉ gọi món khi đang ở.");

    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/me", async (Ops ops) => await PublicApi.Page(ops, await ops.Load(ops.Me.ReservationId!.Value)));
        // Điền trước giấy tờ để nhận phòng nhanh.
        g.MapPost("/party", (PartyReq2 r, Ops ops) => ops.Run(async () =>
        {
            var s = await Booking.One(ops, r.StayId);
            AppError.If(s.ReservationId != ops.Me.ReservationId || s.Status != StayStatus.Booked, "Chỉ khai báo trước khi nhận phòng.");
            // Khách chỉ sửa được người đã khai trong chính phòng này, không sửa hồ sơ khách khác bằng mã.
            await Booking.SaveParty(ops, s, r.Guests.Select((x, i) => x with { Id = i == 0 ? s.Guests.First(p => p.Primary).GuestId : s.Guests.Any(p => p.GuestId == x.Id) ? x.Id : null, Vip = null, Preferences = null }).ToList(), false);
        }));
        g.MapGet("/outlets", async (ResortDb db) => await db.Outlets.Where(o => o.IsActive).OrderBy(o => o.Kind != OutletKind.RoomService).ThenBy(o => o.Id).Select(o => new { o.Id, o.Name, o.NameEn, o.Kind, o.Open, o.Close, o.Intro, o.IntroEn, o.TakesBookings }).ToListAsync());
        g.MapGet("/menu", async (ResortDb db, int outletId) => await db.MenuItems.Where(m => m.IsActive && m.Available && (m.OutletIds.Count == 0 || m.OutletIds.Contains(outletId))).OrderBy(m => m.Category!.SortOrder).ThenBy(m => m.Id).Select(m => new { m.Id, Category = m.Category!.Name, CategoryEn = m.Category.NameEn, m.Name, m.NameEn, m.Description, m.DescriptionEn, m.Price }).ToListAsync());
        g.MapGet("/orders", async (Ops ops) => (await ops.Db.Orders.Include(o => o.Lines).Include(o => o.Outlet).Where(o => o.Stay!.ReservationId == ops.Me.ReservationId).OrderByDescending(o => o.Id).Take(30).ToListAsync()).Select(Dining.View));
        g.MapPost("/orders", (GuestOrderReq r, Ops ops) => ops.Run(async () =>
        {
            var s = await Living(ops);
            AppError.If(r.Dishes is not { Count: > 0 }, "Món cần chọn ít nhất một phần.");
            var o = await ops.OpenOrder(new OrderReq(r.OutletId, OrderKind.RoomService, StayId: s.Id, Covers: Math.Max(1, s.Adults), Note: r.Note, Dishes: r.Dishes, Send: true), true);
            await ops.Db.SaveChangesAsync();
            return new { o.Id, o.Code };
        }));
        g.MapPost("/tables", (TableBookingReq r, Ops ops) => ops.Run(async () => { var s = await ops.Db.Stays.FirstAsync(s => s.ReservationId == ops.Me.ReservationId); var b = await Dining.BookTable(ops, r with { TableId = null }, s.Id); return new { b.Code }; }));
        g.MapGet("/services", async (ResortDb db) => await db.Services.Where(s => s.IsActive && s.IsPublic).OrderBy(s => s.Kind).ThenBy(s => s.Id).Select(s => new { s.Id, s.Kind, s.Name, s.NameEn, s.Description, s.DescriptionEn, s.Price, s.ChildPrice, s.Minutes }).ToListAsync());
        g.MapGet("/services/{id:int}/slots", async (int id, DateOnly date, Ops ops) => await ops.Slots(await ops.Db.Services.FirstOrDefaultAsync(s => s.Id == id && s.IsPublic) ?? throw AppError.NotFound("Dịch vụ"), date));
        g.MapGet("/bookings", async (Ops ops) => await ops.Db.ServiceBookings.Where(b => b.Stay!.ReservationId == ops.Me.ReservationId).OrderByDescending(b => b.Start).Select(b => new { b.Id, b.Code, Service = b.Service!.Name, ServiceEn = b.Service.NameEn, b.Start, b.Adults, b.Children, b.Amount, b.Status }).ToListAsync());
        g.MapPost("/bookings", (GuestServiceReq r, Ops ops) => ops.Run(async () =>
        {
            var s = await ops.Db.Stays.OrderBy(s => s.Id).FirstOrDefaultAsync(s => s.ReservationId == ops.Me.ReservationId && (s.Status == StayStatus.InHouse || s.Status == StayStatus.Booked && s.Reservation!.Status == ResStatus.Confirmed)) ?? throw new AppError("Đặt dịch vụ khi đơn đã được xác nhận.");
            var b = await ops.BookService(new ServiceReq(r.ServiceId, r.Start, r.Adults, r.Children, s.Id, Note: r.Note), true);
            return new { b.Code };
        }));
        g.MapPost("/bookings/{id:int}/cancel", (int id, Ops ops) => ops.Run(async () =>
        {
            AppError.If(!await ops.Db.ServiceBookings.AnyAsync(b => b.Id == id && b.Stay!.ReservationId == ops.Me.ReservationId && b.Start > Clock.UtcNow.AddHours(2)), "Chỉ hủy được trước giờ hẹn 2 tiếng.");
            await ops.StepService(id, ServiceStatus.Cancelled);
        }));
        g.MapGet("/requests", async (Ops ops) => await ops.Db.Requests.Where(r => r.Stay!.ReservationId == ops.Me.ReservationId).OrderByDescending(r => r.Id).Select(r => new { r.Id, r.Kind, r.Text, r.Status, r.At }).ToListAsync());
        g.MapPost("/requests", (RequestReq r, Ops ops) => ops.Run(async () =>
        {
            var s = await Living(ops);
            AppError.If(await ops.Db.Requests.CountAsync(x => x.StayId == s.Id && x.Status == RequestStatus.Open) >= 10, "Đang có nhiều yêu cầu chờ xử lý. Gọi lễ tân nếu cần gấp.");
            ops.Db.Requests.Add(new GuestRequest { StayId = s.Id, Kind = r.Kind.Need("loại yêu cầu", 50), Text = r.Text.Cut(1000), At = Clock.UtcNow });
        }));
        g.MapPost("/feedback", (FeedbackReq r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(new[] { r.Room, r.Service, r.Food }.Any(x => x is < 1 or > 5), "Chấm điểm từ 1 đến 5.");
            var s = await ops.Db.Stays.OrderBy(s => s.Id).FirstOrDefaultAsync(s => s.ReservationId == ops.Me.ReservationId && (s.Status == StayStatus.InHouse || s.Status == StayStatus.Out)) ?? throw new AppError("Đánh giá sau khi đã nhận phòng.");
            AppError.If(await ops.Db.Feedbacks.AnyAsync(f => f.StayId == s.Id), "Bạn đã gửi đánh giá.");
            ops.Db.Feedbacks.Add(new Feedback { StayId = s.Id, Room = r.Room, Service = r.Service, Food = r.Food, Comment = r.Comment.Cut(2000), At = Clock.UtcNow });
        }));
    }
}

/// <summary>Cổng cho phần mềm quản lý kênh: lấy phòng trống, đẩy đơn OTA về. Xác thực bằng khóa của kênh ở header X-Channel-Key.</summary>
public static class OtaApi
{
    public record OtaRoom(string RoomType, string RatePlan, int Adults = 2, int Children = 0, decimal? NightPrice = null);
    public record OtaBooking(string Ref, DateOnly Arrival, DateOnly Departure, string GuestName, string? Phone, string? Email, string? Nationality, string? Note, List<OtaRoom> Rooms);

    private static async Task<Channel> Enter(HttpContext http, ResortDb db)
    {
        var key = http.Request.Headers["X-Channel-Key"].ToString();
        var hash = Passwords.Hash(key);
        var c = key.Length < 20 ? null : await db.Channels.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.KeyHash == hash && x.IsActive);
        if (c is null) throw new AppError("Khóa kênh không hợp lệ.", 401);
        db.Prop = c.PropertyId;
        return c;
    }
    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/availability", async (HttpContext http, DateOnly from, DateOnly to, Ops ops) =>
        {
            var c = await Enter(http, ops.Db);
            AppError.If(to <= from || to.DayNumber - from.DayNumber > 366, "Khoảng ngày không hợp lệ.");
            var (book, free, allots) = (await ops.Rates(from, to), await ops.Free(from, to), await ops.Db.Set<ChannelAllot>().Where(a => a.ChannelId == c.Id).ToDictionaryAsync(a => a.RoomTypeId, a => a.MaxRooms));
            return book.Types.Where(t => t.IsActive).Select(t => new { roomType = t.Code, t.Name, days = from.To(to).Select(d => new { date = d, free = book.Day(t.Id, d)?.StopSell == true ? 0 : Math.Max(0, Math.Min(free[(t.Id, d)], allots.GetValueOrDefault(t.Id, int.MaxValue))), price = (book.Base(t, d) * (1 + c.Markup / 100)).Thousand(), minStay = book.Day(t.Id, d)?.MinStay ?? 1 }) });
        });
        // Gửi lại cùng mã thì không tạo đơn thứ hai.
        g.MapPost("/reservations", async (HttpContext http, OtaBooking r, Ops ops) =>
        {
            var c = await Enter(http, ops.Db);
            return await ops.Run(async () =>
            {
                var code = r.Ref.Need("mã đơn của kênh", 100);
                if (await ops.Db.Reservations.FirstOrDefaultAsync(x => x.ChannelId == c.Id && x.ExternalRef == code) is { } old) return new { old.Code, old.Status, existed = true };
                AppError.If(r.Rooms is not { Count: > 0 }, "Chọn ít nhất một phòng.");
                var types = await ops.Db.RoomTypes.ToDictionaryAsync(t => t.Code, t => t.Id);
                var plans = await ops.Db.RatePlans.ToDictionaryAsync(p => p.Code, p => p.Id);
                await ops.ExpireHolds();
                var x = await ops.Book(new BookReq(r.Arrival, r.Departure, new GuestReq(r.GuestName, r.Phone, r.Email, r.Nationality), r.Rooms.Select(w => new RoomWant(types.TryGetValue(w.RoomType, out var t) ? t : throw AppError.NotFound($"Loại phòng {w.RoomType}"), plans.TryGetValue(w.RatePlan, out var p) ? p : throw AppError.NotFound($"Gói giá {w.RatePlan}"), w.Adults, w.Children, Price: w.NightPrice)).ToList(), c.Id, Note: r.Note, ExternalRef: code), true);
                return new { x.Code, x.Status, existed = false };
            });
        });
        g.MapDelete("/reservations/{reference}", async (HttpContext http, string reference, Ops ops) =>
        {
            var c = await Enter(http, ops.Db);
            await ops.Run(async () =>
            {
                var id = await ops.Db.Reservations.Where(x => x.ChannelId == c.Id && x.ExternalRef == reference).Select(x => (int?)x.Id).FirstOrDefaultAsync() ?? throw AppError.NotFound("Đơn đặt phòng");
                var r = await ops.Load(id);
                if (r.Status != ResStatus.Cancelled) await ops.Cancel(r, "Kênh hủy đơn");
            });
        });
    }
}

/// <summary>Mỗi phút nhả các đơn giữ chỗ quá hạn của mọi cơ sở.</summary>
public class Housekeeper(IServiceScopeFactory scopes, ILogger<Housekeeper> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(ct))
            try
            {
                List<int> ids;
                await using (var s = scopes.CreateAsyncScope()) { var now = DateTimeOffset.UtcNow; ids = await s.ServiceProvider.GetRequiredService<ResortDb>().Reservations.IgnoreQueryFilters().Where(r => r.Status == ResStatus.Hold && r.HoldUntil < now).Select(r => r.PropertyId).Distinct().ToListAsync(ct); }
                foreach (var id in ids)
                {
                    await using var s = scopes.CreateAsyncScope();
                    var ops = s.ServiceProvider.GetRequiredService<Ops>();
                    ops.Db.Prop = id;
                    await ops.Run(ops.ExpireHolds);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { log.LogWarning(ex, "Chưa nhả được đơn quá hạn"); }
    }
}
