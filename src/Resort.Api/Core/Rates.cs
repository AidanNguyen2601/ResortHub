using Microsoft.EntityFrameworkCore;
using Resort.Api.Data;

namespace Resort.Api.Core;

public record Night(DateOnly Date, decimal Price);

/// <summary>Bảng giá đã nạp cho một khoảng ngày. Thứ tự: giá riêng của ngày, mùa ưu tiên cao nhất, giá gốc của loại phòng.</summary>
public class RateBook(List<RoomType> types, List<Season> seasons, List<DayRate> days)
{
    public IReadOnlyList<RoomType> Types => types;
    public static bool IsWeekend(DateOnly d) => d.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday;
    public DayRate? Day(int type, DateOnly d) => days.FirstOrDefault(x => x.RoomTypeId == type && x.Date == d);
    public Season? SeasonOf(int type, DateOnly d) => seasons.Where(s => s.From <= d && s.To >= d && s.Prices.Any(p => p.RoomTypeId == type)).OrderByDescending(s => s.Priority).ThenByDescending(s => s.Id).FirstOrDefault();
    public decimal Base(RoomType t, DateOnly d)
    {
        if (Day(t.Id, d)?.Price is { } own) return own;
        if (SeasonOf(t.Id, d) is { } s) { var p = s.Prices.First(x => x.RoomTypeId == t.Id); return IsWeekend(d) ? p.Weekend : p.Weekday; }
        return IsWeekend(d) ? t.Weekend : t.Weekday;
    }
    public decimal Price(RoomType t, RatePlan plan, DateOnly d, int adults, int children, decimal markup = 0, decimal promo = 0)
    {
        var room = Base(t, d) * (1 + plan.Percent / 100) * (1 + markup / 100) + Math.Max(0, adults - t.BaseAdults) * t.ExtraAdult + children * t.ExtraChild;
        return ((room + adults * plan.PerAdult + children * plan.PerChild) * (1 - promo / 100)).Thousand();
    }
    public List<Night> Nights(RoomType t, RatePlan plan, DateOnly from, DateOnly to, int adults, int children, decimal markup = 0, decimal promo = 0) =>
        from.To(to).Select(d => new Night(d, Price(t, plan, d, adults, children, markup, promo))).ToList();
    /// <summary>Lý do không bán trực tuyến được trong khoảng này; null là bán được.</summary>
    public string? Closed(int type, DateOnly from, DateOnly to)
    {
        var nights = to.DayNumber - from.DayNumber;
        if (from.To(to).Any(d => Day(type, d)?.StopSell == true)) return "Ngừng bán trong khoảng ngày này.";
        var min = Day(type, from)?.MinStay ?? 1;
        return nights < min ? $"Ngày này cần ở từ {min} đêm." : null;
    }
}

public partial class Ops
{
    public async Task<RateBook> Rates(DateOnly from, DateOnly to) => new(
        await db.RoomTypes.OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync(),
        await db.Seasons.AsNoTracking().Include(s => s.Prices).Where(s => s.From < to && s.To >= from).ToListAsync(),
        await db.DayRates.AsNoTracking().Where(d => d.Date >= from && d.Date < to).ToListAsync());

    /// <summary>Số phòng còn trống của từng loại trong từng đêm. Phòng khóa và lượt ở trừ vào loại của phòng thật.</summary>
    public async Task<Dictionary<(int Type, DateOnly Date), int>> Free(DateOnly from, DateOnly to, ICollection<int>? except = null)
    {
        except ??= [];
        var rooms = await db.Rooms.AsNoTracking().Where(r => r.IsActive).Select(r => new { r.Id, r.RoomTypeId }).ToListAsync();
        var typeOf = rooms.ToDictionary(r => r.Id, r => r.RoomTypeId);
        var blocks = await db.Blocks.AsNoTracking().Where(b => b.ReleasedAt == null && b.From < to && b.To > from).Select(b => new { b.RoomId, b.From, b.To }).ToListAsync();
        var stays = await db.Stays.AsNoTracking().Where(s => (s.Status == StayStatus.Booked || s.Status == StayStatus.InHouse) && s.Arrival < to && s.Departure > from && !except.Contains(s.Id)).Select(s => new { s.RoomId, s.RoomTypeId, s.Arrival, s.Departure }).ToListAsync();
        var map = new Dictionary<(int, DateOnly), int>();
        foreach (var t in await db.RoomTypes.AsNoTracking().Select(t => t.Id).ToListAsync())
        {
            var total = rooms.Count(r => r.RoomTypeId == t);
            foreach (var d in from.To(to))
                map[(t, d)] = total
                    - blocks.Where(b => b.From <= d && b.To > d && typeOf.GetValueOrDefault(b.RoomId) == t).Select(b => b.RoomId).Distinct().Count()
                    - stays.Count(s => s.Arrival <= d && s.Departure > d && (s.RoomId is { } r && typeOf.TryGetValue(r, out var rt) ? rt : s.RoomTypeId) == t);
        }
        return map;
    }
    private async Task NeedRooms(IEnumerable<(int Type, DateOnly From, DateOnly To)> wants, ICollection<int>? except = null)
    {
        var list = wants.ToList();
        if (list.Count == 0) return;
        var free = await Free(list.Min(w => w.From), list.Max(w => w.To), except);
        foreach (var g in list.SelectMany(w => w.From.To(w.To).Select(d => (w.Type, d))).GroupBy(x => x))
            if (free.GetValueOrDefault(g.Key) < g.Count())
            {
                var name = await db.RoomTypes.Where(t => t.Id == g.Key.Type).Select(t => t.Name).FirstOrDefaultAsync() ?? throw AppError.NotFound("Loại phòng");
                var left = Math.Max(0, free.GetValueOrDefault(g.Key));
                throw new AppError(left == 0 ? $"Hết phòng {name} đêm {g.Key.d:dd/MM/yyyy}." : $"Loại {name} đêm {g.Key.d:dd/MM/yyyy} chỉ còn {left} phòng.", 409);
            }
    }
}
