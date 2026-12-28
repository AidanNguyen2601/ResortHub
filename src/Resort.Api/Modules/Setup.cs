using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

public record BlockReq(int RoomId, DateOnly From, DateOnly To, string Reason);
public record DayRateReq(List<int> RoomTypeIds, DateOnly From, DateOnly To, List<DayOfWeek>? Days, decimal? Price, bool ClearPrice, bool? StopSell, int? MinStay);

public static class Setup
{
    private static IQueryable<AuditLog> Audit(ResortDb db, string? q, DateOnly? from, DateOnly? to, int? userId, string? module, string? kind) =>
        db.Audit.Where(a => (q == null || EF.Functions.ILike(a.Action + " " + a.Detail + " " + a.Path, $"%{q}%")) && (from == null || a.At >= from.Value.Start()) && (to == null || a.At < to.Value.AddDays(1).Start())
            && (userId == null || a.UserId == userId) && (module == null || a.Module == module) && (kind == null || a.Kind == kind));

    public static void Map(RouteGroupBuilder api)
    {
        // ---------- Cơ sở ----------
        api.MapGet("/properties", async (ResortDb db) => await db.Properties.OrderBy(p => p.Id).ToListAsync()).Needs("chain.manage");
        api.MapGet("/property", async (Ops ops) => await ops.Property());
        api.Editable<Property>("/properties", "Cơ sở", (p, _) =>
        {
            p.Code = p.Code.Need("mã cơ sở", 6).ToUpperInvariant(); p.Name.Need("tên cơ sở");
            AppError.If(p.ServicePercent is < 0 or > 30 || p.DepositPercent is < 0 or > 100, "Tỷ lệ phần trăm không hợp lệ.");
            AppError.If(p.HoldMinutes is < 5 or > 10080, "Thời gian giữ chỗ từ 5 phút đến 7 ngày.");
            if (p.BusinessDate == default) p.BusinessDate = Clock.Today;
            return Task.CompletedTask;
        }, (_, real) => { if (real.Id == 0) real.BusinessDate = Clock.Today; }, [nameof(Property.BusinessDate)]);
        // Cơ sở mới cần tối thiểu kênh bán, gói giá, kho để dùng được ngay.
        api.MapPost("/properties/{id:int}/prepare", async (int id, ResortDb db) =>
        {
            AppError.If(!await db.Properties.AnyAsync(p => p.Id == id), "Cơ sở không tồn tại.");
            db.Prop = id;
            await Seed.Basics(db);
            await db.SaveChangesAsync();
        }).Needs("chain.manage");
        api.MapGet("/taxes", async (ResortDb db) => await db.TaxRates.OrderBy(t => t.Kind).ThenBy(t => t.From).ToListAsync());
        api.Editable<TaxRate>("/taxes", "Thuế suất", (t, _) => { AppError.If(t.Percent is < 0 or > 50, "Thuế suất không hợp lệ."); return Task.CompletedTask; });
        api.Remove<TaxRate>("/taxes", "Thuế suất");
        api.MapGet("/settings", async (ResortDb db) => await db.Settings.ToDictionaryAsync(s => s.Key, s => s.Value));
        api.MapPut("/settings", async (Dictionary<string, decimal> r, Ops ops) => await ops.Run(async () =>
        {
            foreach (var (k, v) in r.Where(x => x.Key is "PointPer" or "PointValue"))
            {
                AppError.If(v <= 0, "Giá trị phải lớn hơn 0.");
                var s = await ops.Db.Settings.FindAsync(k) ?? ops.Db.Settings.Add(new Setting { Key = k }).Entity;
                s.Value = v.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            ops.Log("Sửa thiết lập chuỗi", string.Join(", ", r.Select(x => $"{x.Key}={x.Value}")));
        })).Needs("chain.manage");
        api.MapGet("/audit", async (ResortDb db, int? page, int? size, string? q, DateOnly? from, DateOnly? to, int? userId, string? module, string? kind) => await Audit(db, q, from, to, userId, module, kind).OrderByDescending(a => a.Id).Select(a => new { a.Id, a.At, User = a.User!.FullName, a.UserId, a.Action, a.Detail, a.Module, a.Kind, a.Path, a.Ip }).Paged(page ?? 1, size)).Needs("audit.view");
        api.MapGet("/audit/stats", async (ResortDb db, string? q, DateOnly? from, DateOnly? to, int? userId, string? module, string? kind) =>
        {
            var x = Audit(db, q, from, to, userId, module, kind);
            return new
            {
                total = await x.CountAsync(),
                users = await x.GroupBy(a => new { a.UserId, Name = a.User!.FullName }).Select(g => new { id = g.Key.UserId, name = g.Key.Name ?? "Khách hoặc hệ thống", n = g.Count() }).OrderByDescending(g => g.n).Take(12).ToListAsync(),
                modules = await x.GroupBy(a => a.Module).Select(g => new { key = g.Key, n = g.Count() }).OrderByDescending(g => g.n).ToListAsync(),
                kinds = await x.GroupBy(a => a.Kind).Select(g => new { key = g.Key, n = g.Count() }).OrderByDescending(g => g.n).ToListAsync(),
            };
        }).Needs("audit.view");

        // ---------- Phòng ----------
        api.MapGet("/room-types", async (ResortDb db) => await db.RoomTypes.OrderBy(t => t.SortOrder).ThenBy(t => t.Id).Select(t => new { t.Id, t.Code, t.Name, t.NameEn, t.Description, t.DescriptionEn, t.Area, t.Bed, t.View, t.ViewEn, t.Balcony, t.PrivatePool, t.Amenities, t.BaseAdults, t.MaxAdults, t.MaxChildren, t.Weekday, t.Weekend, t.ExtraAdult, t.ExtraChild, t.SortOrder, t.IsActive, Rooms = db.Rooms.Count(r => r.RoomTypeId == t.Id && r.IsActive) }).ToListAsync());
        api.Editable<RoomType>("/room-types", "Loại phòng", (t, _) =>
        {
            t.Code.Need("mã loại phòng", 20); t.Name.Need("tên loại phòng"); t.Amenities = (t.Amenities ?? []).Select(a => a.Cut(60)).Where(a => a != "").ToList();
            AppError.If(t.Weekday < 0 || t.Weekend < 0 || t.ExtraAdult < 0 || t.ExtraChild < 0, "Giá không được âm.");
            AppError.If(t.MaxAdults < t.BaseAdults || t.BaseAdults < 1, "Số khách tối đa phải từ số khách chuẩn trở lên.");
            return Task.CompletedTask;
        }, perm: "setup.room");
        api.MapGet("/rooms", async (ResortDb db) =>
        {
            var today = await db.Properties.Where(p => p.Id == db.Prop).Select(p => p.BusinessDate).FirstAsync();
            return await db.Rooms.OrderBy(r => r.Number).Select(r => new
            {
                r.Id, r.Number, r.Zone, r.RoomTypeId, Type = r.RoomType!.Name, TypeCode = r.RoomType.Code, r.Hk, r.Note, r.IsActive,
                Block = db.Blocks.Where(b => b.RoomId == r.Id && b.ReleasedAt == null && b.From <= today && b.To > today).Select(b => b.Reason).FirstOrDefault(),
                Stay = db.Stays.Where(s => s.RoomId == r.Id && s.Status == StayStatus.InHouse).Select(s => new { s.Id, s.ReservationId, s.Reservation!.Code, Guest = s.Reservation.Guest!.FullName, s.Reservation.Guest.Vip, s.Arrival, s.Departure, s.Adults, s.Children, Breakfast = s.RatePlan!.Meal != MealPlan.RoomOnly }).FirstOrDefault(),
                Next = db.Stays.Where(s => s.RoomId == r.Id && s.Status == StayStatus.Booked && s.Arrival == today).Select(s => new { s.Id, s.ReservationId, Guest = s.Reservation!.Guest!.FullName, s.Reservation.Guest.Vip }).FirstOrDefault()
            }).ToListAsync();
        });
        api.Editable<Room>("/rooms", "Phòng", async (r, o) => { r.Number.Need("số phòng", 20); AppError.If(!await o.Db.RoomTypes.AnyAsync(t => t.Id == r.RoomTypeId), "Loại phòng không tồn tại."); }, keep: [nameof(Room.Hk)], perm: "setup.room");
        api.MapPost("/rooms/{id:int}/status", (int id, HkStatus status, Ops ops) => ops.Run(async () =>
        {
            var r = await ops.Db.Rooms.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Phòng");
            r.Hk = status;
            if (status is HkStatus.Clean or HkStatus.Inspected) foreach (var t in await ops.Db.HkTasks.Where(t => t.RoomId == id && (t.Status == HkTaskStatus.Open || t.Status == HkTaskStatus.Doing)).ToListAsync()) (t.Status, t.DoneAt, t.UserId) = (HkTaskStatus.Done, Clock.UtcNow, t.UserId ?? ops.Me.Id);
            ops.Log("Đổi trạng thái phòng", $"{r.Number}: {status switch { HkStatus.Dirty => "bẩn", HkStatus.Cleaning => "đang dọn", HkStatus.Clean => "sạch", _ => "đã kiểm" }}");
        })).Needs("hk.status");
        api.MapGet("/blocks", async (ResortDb db) => await db.Blocks.Where(b => b.ReleasedAt == null && b.To > Clock.Today.AddDays(-1)).OrderBy(b => b.From).Select(b => new { b.Id, b.RoomId, Room = b.Room!.Number, b.From, b.To, b.Reason }).ToListAsync());
        api.MapPost("/blocks", (BlockReq r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(r.To <= r.From, "Ngày kết thúc phải sau ngày bắt đầu.");
            var room = await ops.Db.Rooms.FirstOrDefaultAsync(x => x.Id == r.RoomId) ?? throw AppError.NotFound("Phòng");
            AppError.If(await ops.Db.Stays.AnyAsync(s => s.RoomId == room.Id && (s.Status == StayStatus.Booked || s.Status == StayStatus.InHouse) && s.Arrival < r.To && s.Departure > r.From), "Phòng có khách trong khoảng ngày này. Đổi phòng cho khách trước.");
            var free = await ops.Free(r.From, r.To);
            AppError.If(r.From.To(r.To).Any(d => free[(room.RoomTypeId, d)] <= 0), "Loại phòng này đã bán hết trong khoảng ngày, không khóa thêm được.");
            ops.Db.Blocks.Add(new RoomBlock { RoomId = room.Id, From = r.From, To = r.To, Reason = r.Reason.Need("lý do khóa phòng") });
            ops.Log("Khóa phòng", $"{room.Number}, {r.From:dd/MM} đến {r.To:dd/MM}. {r.Reason}");
        })).Needs("hk.status");
        api.MapPost("/blocks/{id:int}/release", (int id, Ops ops) => ops.Run(async () =>
        {
            var b = await ops.Db.Blocks.Include(x => x.Room).FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Lệnh khóa");
            b.ReleasedAt = Clock.UtcNow;
            ops.Log("Mở khóa phòng", b.Room!.Number);
        })).Needs("hk.status");

        // ---------- Giá ----------
        api.MapGet("/seasons", async (ResortDb db) => await db.Seasons.Include(s => s.Prices).OrderBy(s => s.From).ToListAsync());
        api.Editable<Season>("/seasons", "Mùa giá", async (s, o) =>
        {
            s.Name.Need("tên mùa"); AppError.If(s.To < s.From, "Ngày kết thúc phải sau ngày bắt đầu.");
            var types = await o.Db.RoomTypes.Select(t => t.Id).ToListAsync();
            AppError.If((s.Prices ?? []).Any(p => p.Weekday < 0 || p.Weekend < 0 || !types.Contains(p.RoomTypeId)), "Giá theo mùa không hợp lệ.");
        }, (dto, e) => { e.Prices.Clear(); e.Prices.AddRange((dto.Prices ?? []).Where(p => p.Weekday > 0 && p.Weekend > 0).DistinctBy(p => p.RoomTypeId).Select(p => new SeasonPrice { RoomTypeId = p.RoomTypeId, Weekday = p.Weekday, Weekend = p.Weekend })); }, perm: "rates.edit");
        api.Remove<Season>("/seasons", "Mùa giá", "rates.edit");
        api.MapGet("/rate-plans", async (ResortDb db) => await db.RatePlans.OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync());
        api.Editable<RatePlan>("/rate-plans", "Gói giá", (p, _) => { p.Code.Need("mã gói", 20); p.Name.Need("tên gói"); AppError.If(p.Percent is < -90 or > 500 || p.PerAdult < 0 || p.PerChild < 0 || p.FreeCancelDays < 0, "Số liệu gói giá không hợp lệ."); return Task.CompletedTask; }, perm: "rates.edit");
        api.MapGet("/promos", async (ResortDb db) => await db.Promos.OrderByDescending(p => p.Id).ToListAsync());
        api.Editable<Promo>("/promos", "Mã khuyến mại", (p, _) => { p.Code = p.Code.Need("mã", 30).ToUpperInvariant(); AppError.If(p.Percent is <= 0 or > 90, "Mức giảm từ 1 đến 90%."); AppError.If(p.To < p.From, "Ngày kết thúc phải sau ngày bắt đầu."); return Task.CompletedTask; }, keep: [nameof(Promo.Uses)], perm: "rates.edit");
        api.MapGet("/rate-calendar", async (DateOnly from, int? days, Ops ops) =>
        {
            var to = from.AddDays(Math.Clamp(days ?? 14, 1, 62));
            var (book, free) = (await ops.Rates(from, to), await ops.Free(from, to));
            return new { dates = from.To(to), types = book.Types.Where(t => t.IsActive).Select(t => new { t.Id, t.Name, days = from.To(to).Select(d => new { date = d, price = book.Base(t, d), own = book.Day(t.Id, d)?.Price != null, season = book.SeasonOf(t.Id, d)?.Name, stop = book.Day(t.Id, d)?.StopSell ?? false, min = book.Day(t.Id, d)?.MinStay ?? 1, free = free[(t.Id, d)] }) }) };
        });
        api.MapPost("/rate-calendar", (DayRateReq r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(r.To < r.From || r.To.DayNumber - r.From.DayNumber > 366, "Khoảng ngày không hợp lệ.");
            AppError.If(r.Price is < 0 || r.MinStay is < 1 or > 30, "Giá hoặc số đêm tối thiểu không hợp lệ.");
            var types = await ops.Db.RoomTypes.Where(t => r.RoomTypeIds.Contains(t.Id)).Select(t => t.Id).ToListAsync();
            var have = await ops.Db.DayRates.Where(d => types.Contains(d.RoomTypeId) && d.Date >= r.From && d.Date <= r.To).ToListAsync();
            foreach (var t in types)
                foreach (var d in r.From.To(r.To.AddDays(1)).Where(d => r.Days is not { Count: > 0 } || r.Days.Contains(d.DayOfWeek)))
                {
                    var x = have.FirstOrDefault(h => h.RoomTypeId == t && h.Date == d) ?? ops.Db.DayRates.Add(new DayRate { RoomTypeId = t, Date = d }).Entity;
                    if (r.ClearPrice) x.Price = null; else if (r.Price is { } p) x.Price = p;
                    if (r.StopSell is { } s) x.StopSell = s;
                    if (r.MinStay is { } m) x.MinStay = m;
                    if (x.Price is null && !x.StopSell && x.MinStay == 1) ops.Db.DayRates.Remove(x);
                }
            ops.Log("Chỉnh giá theo ngày", $"{types.Count} loại phòng, {r.From:dd/MM} đến {r.To:dd/MM/yyyy}");
        })).Needs("rates.edit");
        api.MapGet("/channels", async (ResortDb db) => await db.Channels.Include(c => c.Allots).OrderBy(c => c.Id).Select(c => new { c.Id, c.Name, c.Kind, c.Commission, c.Markup, c.PartnerId, Partner = c.Partner!.Name, c.IsActive, c.Allots, HasKey = c.KeyHash != "" }).ToListAsync());
        api.Editable<Channel>("/channels", "Kênh bán", (c, _) => { c.Name.Need("tên kênh"); AppError.If(c.Commission is < 0 or > 60 || c.Markup is < -50 or > 200, "Tỷ lệ không hợp lệ."); return Task.CompletedTask; },
            (dto, e) => { e.Allots.Clear(); e.Allots.AddRange((dto.Allots ?? []).Where(a => a.MaxRooms >= 0).DistinctBy(a => a.RoomTypeId).Select(a => new ChannelAllot { RoomTypeId = a.RoomTypeId, MaxRooms = a.MaxRooms })); }, perm: "rates.edit");
        api.MapPost("/channels/{id:int}/key", (int id, Ops ops) => ops.Run(async () =>
        {
            var c = await ops.Db.Channels.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Kênh bán");
            var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
            c.KeyHash = Passwords.Hash(secret);
            ops.Log("Cấp khóa kênh bán", c.Name);
            return new { key = secret };
        })).Needs("rates.channelKey");
    }
}
