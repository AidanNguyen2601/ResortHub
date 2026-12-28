using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

public static class Reports
{
    private record Sum(DateOnly Date, LineKind Kind, int? OutletId, decimal Gross, decimal Net, decimal Service, decimal Tax);

    /// <summary>Doanh thu theo ngày và bộ phận. Giảm trừ tính vào bộ phận được giảm; bồi thường không phải doanh thu.</summary>
    private static async Task<List<Sum>> Revenue(ResortDb db, int property, DateOnly from, DateOnly to) =>
        (await db.FolioLines.IgnoreQueryFilters().Where(l => l.Folio!.PropertyId == property && l.VoidedAt == null && l.Kind != LineKind.Damage && l.Date >= from && l.Date <= to)
            .GroupBy(l => new { l.Date, Kind = l.Against ?? l.Kind, l.OutletId, l.ServicePercent, l.TaxPercent }).Select(g => new { g.Key, Amount = g.Sum(l => l.Amount) }).ToListAsync())
        .Select(x => { var s = Money.Split(x.Amount, x.Key.ServicePercent, x.Key.TaxPercent); return new Sum(x.Key.Date, x.Key.Kind, x.Key.OutletId, x.Amount, s.Net, s.Service, s.Tax); }).ToList();

    private static async Task<object> Occupancy(ResortDb db, int property, DateOnly from, DateOnly to, List<Sum> revenue)
    {
        var stats = await db.DailyStats.IgnoreQueryFilters().Where(d => d.PropertyId == property && d.Date >= from && d.Date <= to).OrderBy(d => d.Date).ToListAsync();
        var room = revenue.Where(r => r.Kind == LineKind.Room).GroupBy(r => r.Date).ToDictionary(g => g.Key, g => g.Sum(r => r.Net));
        var all = revenue.GroupBy(r => r.Date).ToDictionary(g => g.Key, g => g.Sum(r => r.Net));
        static object Row(object date, int rooms, int sold, int guests, decimal room, decimal total) => new { date, rooms, sold, guests, percent = rooms == 0 ? 0 : Math.Round(100m * sold / rooms, 1), adr = sold == 0 ? 0 : (room / sold).Whole(), revpar = rooms == 0 ? 0 : (room / rooms).Whole(), room, total };
        return new
        {
            days = stats.Select(d => Row(d.Date, d.Rooms - d.Blocked, d.Sold, d.Guests, room.GetValueOrDefault(d.Date), all.GetValueOrDefault(d.Date))),
            total = Row("", stats.Sum(d => d.Rooms - d.Blocked), stats.Sum(d => d.Sold), stats.Sum(d => d.Guests), stats.Sum(d => room.GetValueOrDefault(d.Date)), stats.Sum(d => all.GetValueOrDefault(d.Date)))
        };
    }

    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/dashboard", async (Ops ops) =>
        {
            var (db, me, d) = (ops.Db, ops.Me, await ops.Today());
            var money = me.Can("today.money");
            var (free, rooms) = (await ops.Free(d, d.AddDays(14)), await db.Rooms.CountAsync(r => r.IsActive));
            var revenue = money ? await Revenue(db, db.Prop, d.AddDays(-6), d) : [];
            var now = Clock.UtcNow;
            return new
            {
                date = d, behind = Clock.Today.DayNumber - d.DayNumber, rooms,
                inHouse = await db.Stays.CountAsync(s => s.Status == StayStatus.InHouse), guests = await db.Stays.Where(s => s.Status == StayStatus.InHouse).SumAsync(s => s.Adults + s.Children),
                arrivals = await db.Stays.Where(s => s.Status == StayStatus.Booked && s.Arrival <= d && s.Reservation!.Status != ResStatus.Hold).OrderBy(s => s.Reservation!.ArrivalTime == "").ThenBy(s => s.Reservation!.ArrivalTime).Select(s => new { s.Id, s.ReservationId, s.Reservation!.Code, Guest = s.Reservation.Guest!.FullName, s.Reservation.Guest.Vip, Type = s.RoomType!.Name, Room = s.Room!.Number, Hk = s.Room == null ? (HkStatus?)null : s.Room.Hk, s.Reservation.ArrivalTime, s.Adults, s.Children, s.Departure }).ToListAsync(),
                arrived = await db.Stays.CountAsync(s => s.Arrival == d && (s.Status == StayStatus.InHouse || s.Status == StayStatus.Out)),
                departures = await db.Stays.Where(s => s.Status == StayStatus.InHouse && s.Departure <= d).OrderBy(s => s.Room!.Number).Select(s => new { s.Id, s.ReservationId, s.Reservation!.Code, Guest = s.Reservation.Guest!.FullName, s.Reservation.Guest.Vip, Room = s.Room!.Number, s.Departure, Balance = s.Reservation.Folios.Sum(f => f.Lines.Where(l => l.VoidedAt == null).Sum(l => l.Amount)) - s.Reservation.Folios.Sum(f => f.Payments.Where(p => p.VoidedAt == null).Sum(p => p.Amount)) + s.Reservation.Stays.Where(x => x.Status == StayStatus.InHouse).Sum(x => x.Nights.Where(n => !n.Posted && n.Date < d).Sum(n => n.Price)) }).ToListAsync(),
                departed = await db.Stays.CountAsync(s => s.Status == StayStatus.Out && s.Departure == d),
                hk = await db.Rooms.Where(r => r.IsActive).GroupBy(r => r.Hk).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key.ToString(), x => x.N),
                forecast = d.To(d.AddDays(14)).Select(x => new { date = x, sold = rooms - free.Where(f => f.Key.Date == x).Sum(f => f.Value) }),
                waiting = new
                {
                    claims = await db.Reservations.CountAsync(r => r.Status == ResStatus.Hold && r.ClaimedAt != null), holds = await db.Reservations.CountAsync(r => r.Status == ResStatus.Hold),
                    requests = await db.Requests.CountAsync(r => r.Status == RequestStatus.Open), tickets = await db.Tickets.CountAsync(t => t.Status == TicketStatus.Open || t.Status == TicketStatus.Doing),
                    purchases = await db.Purchases.CountAsync(p => p.Status == PurchaseStatus.Pending), events = await db.Events.CountAsync(e => e.Status == EventStatus.Inquiry), orders = await db.Orders.CountAsync(o => o.Status == OrderStatus.Open),
                    lowStock = await db.Balances.CountAsync(b => b.Warehouse!.PropertyId == db.Prop && b.Qty < b.Item!.MinQty), feedbacks = await db.Feedbacks.CountAsync(f => f.Reply == ""),
                },
                revenue = money ? revenue.GroupBy(r => r.Date).OrderBy(g => g.Key).Select(g => new { date = g.Key, total = g.Sum(x => x.Gross) }) : null,
                today = money ? revenue.Where(r => r.Date == d).GroupBy(r => r.Kind).Select(g => new { kind = g.Key, amount = g.Sum(x => x.Gross) }).OrderByDescending(x => x.amount) : null,
                events = await db.Events.Where(e => e.End >= now && e.Start < now.AddDays(7) && (e.Status == EventStatus.Confirmed || e.Status == EventStatus.Tentative)).OrderBy(e => e.Start).Select(e => new { e.Id, e.Name, e.Start, Venue = e.Venue!.Name, e.Guests, e.Status }).ToListAsync()
            };
        });

        var g = api.MapGroup("/reports").Needs("report.view");
        g.MapGet("/occupancy", async (ResortDb db, DateOnly from, DateOnly to) => await Occupancy(db, db.Prop, from, to, await Revenue(db, db.Prop, from, to)));
        g.MapGet("/revenue", async (ResortDb db, DateOnly from, DateOnly to) =>
        {
            var r = await Revenue(db, db.Prop, from, to);
            var outlets = await db.Outlets.ToDictionaryAsync(o => o.Id, o => o.Name);
            return new
            {
                kinds = r.GroupBy(x => x.Kind).Select(x => new { kind = x.Key, gross = x.Sum(y => y.Gross), net = x.Sum(y => y.Net), service = x.Sum(y => y.Service), tax = x.Sum(y => y.Tax) }).OrderByDescending(x => x.gross),
                outlets = r.Where(x => x.OutletId != null).GroupBy(x => x.OutletId!.Value).Select(x => new { id = x.Key, name = outlets.GetValueOrDefault(x.Key), gross = x.Sum(y => y.Gross), net = x.Sum(y => y.Net) }).OrderByDescending(x => x.gross),
                days = r.GroupBy(x => x.Date).OrderBy(x => x.Key).Select(x => new { date = x.Key, room = x.Where(y => y.Kind == LineKind.Room).Sum(y => y.Gross), food = x.Where(y => y.Kind is LineKind.Food or LineKind.Beverage or LineKind.Minibar).Sum(y => y.Gross), other = x.Where(y => y.Kind is not (LineKind.Room or LineKind.Food or LineKind.Beverage or LineKind.Minibar)).Sum(y => y.Gross) }),
                methods = await db.Payments.Where(p => p.Folio!.PropertyId == db.Prop && p.VoidedAt == null && p.Date >= from && p.Date <= to).GroupBy(p => p.Method).Select(x => new { Method = x.Key, In = x.Where(p => p.Amount > 0).Sum(p => p.Amount), Out = x.Where(p => p.Amount < 0).Sum(p => -p.Amount), Count = x.Count() }).ToListAsync()
            };
        });
        g.MapGet("/channels", async (ResortDb db, DateOnly from, DateOnly to) =>
            (await db.Stays.Where(s => s.Status == StayStatus.InHouse || s.Status == StayStatus.Out || s.Status == StayStatus.Booked).Select(s => new { s.Reservation!.ChannelId, s.Reservation.Channel!.Name, s.Reservation.Channel.Kind, s.Reservation.Channel.Commission, s.ReservationId, Nights = s.Nights.Count(n => n.Date >= from && n.Date <= to), Revenue = s.Nights.Where(n => n.Date >= from && n.Date <= to).Sum(n => n.Price) }).Where(x => x.Nights > 0).ToListAsync())
            .GroupBy(x => new { x.ChannelId, x.Name, x.Kind, x.Commission }).Select(x => new { id = x.Key.ChannelId, x.Key.Name, x.Key.Kind, bookings = x.Select(y => y.ReservationId).Distinct().Count(), nights = x.Sum(y => y.Nights), revenue = x.Sum(y => y.Revenue), x.Key.Commission, fee = (x.Sum(y => y.Revenue) * x.Key.Commission / 100).Whole() }).OrderByDescending(x => x.revenue));
        g.MapGet("/menu", async (ResortDb db, DateOnly from, DateOnly to, int? outletId) => await db.OrderLines.Where(l => l.Order!.PropertyId == db.Prop && l.Order.Status == OrderStatus.Closed && l.Status == DishStatus.Served && l.Order.ClosedAt >= from.Start() && l.Order.ClosedAt < to.AddDays(1).Start() && (outletId == null || l.Order.OutletId == outletId))
            .GroupBy(l => new { l.MenuItemId, l.MenuItem!.Name, Category = l.MenuItem.Category!.Name }).Select(x => new { id = x.Key.MenuItemId, x.Key.Name, x.Key.Category, qty = x.Sum(l => l.Qty), revenue = x.Sum(l => l.Qty * l.Price * (1 - l.Order!.DiscountPercent / 100)), cost = x.Sum(l => l.Cost) }).OrderByDescending(x => x.revenue).ToListAsync());
        g.MapGet("/housekeeping", async (ResortDb db, DateOnly from, DateOnly to) => (await db.HkTasks.Where(t => t.Date >= from && t.Date <= to && t.DoneAt != null && t.UserId != null).Select(t => new { t.UserId, t.User!.FullName, t.Kind, t.StartedAt, t.DoneAt }).ToListAsync())
            .GroupBy(t => new { t.UserId, t.FullName }).Select(x => new { id = x.Key.UserId, name = x.Key.FullName, rooms = x.Count(), checkout = x.Count(t => t.Kind == HkKind.Checkout), minutes = x.Where(t => t.StartedAt != null).Select(t => (t.DoneAt!.Value - t.StartedAt!.Value).TotalMinutes).DefaultIfEmpty().Average() }).OrderByDescending(x => x.rooms));
        g.MapGet("/forecast", async (Ops ops) =>
        {
            var d = await ops.Today(); var to = d.AddDays(60); var free = await ops.Free(d, to); var rooms = await ops.Db.Rooms.CountAsync(r => r.IsActive);
            var nights = await ops.Db.Stays.Where(s => (s.Status == StayStatus.Booked || s.Status == StayStatus.InHouse) && s.Departure > d && s.Arrival < to).SelectMany(s => s.Nights).Where(n => n.Date >= d && n.Date < to).GroupBy(n => n.Date).Select(x => new { x.Key, V = x.Sum(n => n.Price) }).ToDictionaryAsync(x => x.Key, x => x.V);
            return d.To(to).Select(x => { var sold = rooms - free.Where(f => f.Key.Date == x).Sum(f => f.Value); return new { date = x, rooms, sold, percent = rooms == 0 ? 0 : Math.Round(100m * sold / rooms, 1), revenue = nights.GetValueOrDefault(x) }; });
        });
        // Hủy và không đến theo kênh bán, tính trên ngày đến.
        g.MapGet("/cancellations", async (ResortDb db, DateOnly from, DateOnly to) =>
        {
            var list = await db.Reservations.Where(r => r.Arrival >= from && r.Arrival <= to && r.Status != ResStatus.Hold).Select(r => new { r.ChannelId, r.Channel!.Name, r.Status, r.Arrival, r.Departure, Fee = r.Folios.SelectMany(f => f.Lines).Where(l => l.Kind == LineKind.Fee && l.VoidedAt == null).Sum(l => (decimal?)l.Amount) ?? 0 }).ToListAsync();
            return list.GroupBy(x => new { x.ChannelId, x.Name }).Select(x => new { id = x.Key.ChannelId, name = x.Key.Name, total = x.Count(), cancelled = x.Count(y => y.Status == ResStatus.Cancelled), noShow = x.Count(y => y.Status == ResStatus.NoShow), lostNights = x.Where(y => y.Status is ResStatus.Cancelled or ResStatus.NoShow).Sum(y => y.Departure.DayNumber - y.Arrival.DayNumber), fee = x.Sum(y => y.Fee), rate = Math.Round(100m * x.Count(y => y.Status is ResStatus.Cancelled or ResStatus.NoShow) / x.Count(), 1) }).OrderByDescending(x => x.rate);
        });
        // Nhập, xuất, tồn theo mặt hàng: tồn đầu kỳ, nhập, xuất trong kỳ, tồn cuối kỳ theo số lượng; giá trị theo giá vốn bình quân hiện tại.
        g.MapGet("/stock", async (ResortDb db, DateOnly from, DateOnly to, int? warehouseId) =>
        {
            var (a, b) = (from.Start(), to.AddDays(1).Start());
            var moves = await db.Moves.Where(m => m.Warehouse!.PropertyId == db.Prop && (warehouseId == null || m.WarehouseId == warehouseId) && m.At < b).GroupBy(m => m.ItemId)
                .Select(x => new { id = x.Key, open = x.Where(m => m.At < a).Sum(m => m.Qty), qin = x.Where(m => m.At >= a && m.Qty > 0).Sum(m => m.Qty), qout = x.Where(m => m.At >= a && m.Qty < 0).Sum(m => -m.Qty) }).ToListAsync();
            var items = await db.StockItems.Where(i => moves.Select(m => m.id).Contains(i.Id)).ToDictionaryAsync(i => i.Id);
            var cost = (await db.Balances.Where(x => x.Warehouse!.PropertyId == db.Prop && (warehouseId == null || x.WarehouseId == warehouseId)).Select(x => new { x.ItemId, x.Qty, x.AvgCost }).ToListAsync()).GroupBy(x => x.ItemId).ToDictionary(x => x.Key, x => x.Sum(y => y.Qty) is var q && q > 0 ? x.Sum(y => y.Qty * y.AvgCost) / q : x.Average(y => y.AvgCost));
            return moves.Select(m => { var i = items[m.id]; var close = m.open + m.qin - m.qout; return new { m.id, i.Code, i.Name, i.Category, i.Unit, m.open, m.qin, m.qout, close, value = (close * cost.GetValueOrDefault(m.id)).Whole() }; }).OrderBy(x => x.Category).ThenBy(x => x.Name);
        });
        // So sánh các cơ sở người dùng được vào.
        g.MapGet("/chain", async (ResortDb db, Me me, DateOnly from, DateOnly to) =>
        {
            var list = new List<object>();
            foreach (var p in await db.Properties.Where(p => p.IsActive && (me.User.Role == Role.Admin || me.User.PropertyIds.Contains(p.Id))).OrderBy(p => p.Id).ToListAsync())
            {
                var r = await Revenue(db, p.Id, from, to);
                list.Add(new { p.Id, p.Name, p.City, occupancy = await Occupancy(db, p.Id, from, to, r), room = r.Where(x => x.Kind == LineKind.Room).Sum(x => x.Net), food = r.Where(x => x.Kind is LineKind.Food or LineKind.Beverage or LineKind.Minibar).Sum(x => x.Net), other = r.Where(x => x.Kind is not (LineKind.Room or LineKind.Food or LineKind.Beverage or LineKind.Minibar)).Sum(x => x.Net) });
            }
            return list;
        });
    }
}
