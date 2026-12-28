using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

public record DiscountOrderReq(decimal Percent, string? Reason);
public record TableBookingReq(int OutletId, int? TableId, string Name, string Phone, DateTimeOffset At, int Covers, string? Note);

public static class Dining
{
    public static object View(Order o) => new
    {
        o.Id, o.Code, o.OutletId, outlet = o.Outlet?.Name, o.TableId, table = o.Table?.Name, o.StayId, room = o.Stay?.Room?.Number, o.Kind, o.Status, o.Covers, o.Note, o.DiscountPercent, o.DiscountReason, o.ByGuest, o.OpenedAt, o.FolioId, total = Ops.Total(o),
        lines = o.Lines.OrderBy(l => l.Id).Select(l => new { l.Id, l.MenuItemId, l.Name, l.Qty, l.Price, l.Note, l.Station, l.Status, l.SentAt, l.ReadyAt, l.VoidReason })
    };

    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/outlets", async (ResortDb db) => await db.Outlets.Include(o => o.Tables).OrderBy(o => o.Id).Select(o => new { o.Id, o.Code, o.Name, o.NameEn, o.Kind, o.Open, o.Close, o.Intro, o.IntroEn, o.WarehouseId, o.TakesBookings, o.IsActive, Tables = o.Tables.OrderBy(t => t.Id).ToList() }).ToListAsync());
        api.Editable<Outlet>("/outlets", "Điểm bán", async (x, o) => { x.Code.Need("mã", 20); x.Name.Need("tên điểm bán"); AppError.If(!await o.Db.Warehouses.AnyAsync(w => w.Id == x.WarehouseId), "Chọn kho xuất nguyên liệu."); }, perm: "setup.outlet");
        api.Editable<DiningTable>("/tables", "Bàn", async (x, o) => { x.Name.Need("tên bàn", 30); AppError.If(x.Seats is < 1 or > 100, "Số ghế không hợp lệ."); AppError.If(!await o.Db.Outlets.AnyAsync(y => y.Id == x.OutletId), "Điểm bán không tồn tại."); }, perm: "setup.outlet");
        api.MapGet("/menu-categories", async (ResortDb db) => await db.MenuCategories.OrderBy(c => c.SortOrder).ThenBy(c => c.Id).ToListAsync());
        api.Editable<MenuCategory>("/menu-categories", "Nhóm món", (x, _) => { x.Name.Need("tên nhóm"); return Task.CompletedTask; }, perm: "menu.edit");
        api.MapGet("/menu", async (ResortDb db, int? outletId, bool? full) =>
        {
            // Giá vốn định lượng lấy theo kho của điểm bán đầu tiên có món.
            var cost = await db.Balances.Where(b => b.Warehouse!.PropertyId == db.Prop && b.AvgCost > 0).GroupBy(b => b.ItemId).Select(g => new { g.Key, C = g.Max(b => b.AvgCost) }).ToDictionaryAsync(x => x.Key, x => x.C);
            var list = await db.MenuItems.Include(m => m.Recipe).ThenInclude(r => r.StockItem).Where(m => (full == true || m.IsActive) && (outletId == null || m.OutletIds.Count == 0 || m.OutletIds.Contains(outletId.Value))).OrderBy(m => m.CategoryId).ThenBy(m => m.Id).ToListAsync();
            return list.Select(m => new { m.Id, m.CategoryId, m.Name, m.NameEn, m.Description, m.DescriptionEn, m.Price, m.Station, m.Tax, m.OutletIds, m.Available, m.IsActive, recipe = m.Recipe.Select(r => new { r.StockItemId, item = r.StockItem!.Name, r.StockItem.Unit, r.Qty, r.WastePercent }), cost = m.Recipe.Sum(r => r.Qty * (1 + r.WastePercent / 100) * cost.GetValueOrDefault(r.StockItemId)) });
        });
        api.Editable<MenuItem>("/menu", "Món", async (x, o) =>
        {
            x.Name.Need("tên món"); AppError.If(x.Price < 0, "Giá không được âm.");
            AppError.If(!await o.Db.MenuCategories.AnyAsync(c => c.Id == x.CategoryId), "Chọn nhóm món.");
            AppError.If((x.Recipe ?? []).Any(r => r.Qty <= 0 || r.WastePercent is < 0 or > 100), "Định lượng phải lớn hơn 0, hao hụt từ 0 đến 100%.");
            x.OutletIds ??= [];
        }, (dto, e) => { e.Recipe.Clear(); e.Recipe.AddRange((dto.Recipe ?? []).DistinctBy(r => r.StockItemId).Select(r => new RecipeLine { StockItemId = r.StockItemId, Qty = r.Qty, WastePercent = r.WastePercent })); }, perm: "menu.edit");
        api.MapPost("/menu/{id:int}/available", (int id, bool on, Ops ops) => ops.Run(async () => { (await ops.Db.MenuItems.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Món")).Available = on; })).Needs("menu.available");

        // ---------- Phiếu gọi món ----------
        var g = api.MapGroup("/orders");
        g.MapGet("/", async (ResortDb db, int? outletId, bool? open, DateOnly? from, DateOnly? to, int? page, int? size) => await db.Orders.Where(o => (outletId == null || o.OutletId == outletId) && (open != true || o.Status == OrderStatus.Open) && (from == null || o.OpenedAt >= from.Value.Start()) && (to == null || o.OpenedAt < to.Value.AddDays(1).Start())).OrderByDescending(o => o.Id).Select(o => new
        {
            o.Id, o.Code, o.OutletId, Outlet = o.Outlet!.Name, o.TableId, Table = o.Table!.Name, Room = o.Stay!.Room!.Number, o.Kind, o.Status, o.Covers, o.OpenedAt, o.ClosedAt, o.ByGuest, o.DiscountPercent, User = o.User!.FullName, o.FolioId,
            Gross = o.Lines.Where(l => l.Status != DishStatus.Voided && l.Status != DishStatus.Draft).Sum(l => l.Qty * l.Price), Ready = o.Lines.Count(l => l.Status == DishStatus.Ready), Waiting = o.Lines.Count(l => l.Status == DishStatus.Sent || l.Status == DishStatus.Cooking), Drafts = o.Lines.Count(l => l.Status == DishStatus.Draft)
        }).Paged(page ?? 1, size));
        g.MapGet("/{id:int}", async (int id, Ops ops) => View(await ops.LoadOrder(id)));
        g.MapPost("/", (OrderReq r, Ops ops) => ops.Run(async () => { var o = await ops.OpenOrder(r); await ops.Db.SaveChangesAsync(); return new { o.Id, o.Code }; })).Needs("pos.order");
        g.MapPost("/{id:int}/dishes", (int id, List<DishReq> r, Ops ops) => ops.Run(async () => { var o = await ops.LoadOrder(id); await ops.AddDishes(o, r); await ops.Db.SaveChangesAsync(); return View(o); })).Needs("pos.order");
        g.MapPost("/{id:int}/dishes/{lineId:int}/qty", (int id, int lineId, decimal qty, string? note, Ops ops) => ops.Run(async () =>
        {
            var o = await ops.LoadOrder(id);
            var l = o.Lines.FirstOrDefault(x => x.Id == lineId && x.Status == DishStatus.Draft) ?? throw new AppError("Chỉ sửa được món chưa gửi bếp.");
            if (qty <= 0) o.Lines.Remove(l); else { l.Qty = Math.Min(qty, 500); if (note is not null) l.Note = note.Cut(200); }
        })).Needs("pos.order");
        g.MapPost("/{id:int}/send", (int id, Ops ops) => ops.Run(async () => { await ops.Send(await ops.LoadOrder(id)); })).Needs("pos.order");
        g.MapPost("/{id:int}/dishes/{lineId:int}/void", (int id, int lineId, ReasonReq r, Ops ops) => ops.Run(async () => await ops.VoidDish(await ops.LoadOrder(id), lineId, r.Reason))).Needs("pos.order");
        g.MapPost("/{id:int}/table", (int id, int tableId, Ops ops) => ops.Run(async () => await ops.MoveTable(await ops.LoadOrder(id), tableId))).Needs("pos.order");
        g.MapPost("/{id:int}/split", (int id, List<QtyReq> lines, Ops ops) => ops.Run(async () => { var n = await ops.SplitOrder(await ops.LoadOrder(id), lines); await ops.Db.SaveChangesAsync(); return new { n.Id, n.Code }; })).Needs("pos.order");
        g.MapPost("/{id:int}/discount", (int id, DiscountOrderReq r, Ops ops) => ops.Run(async () => ops.DiscountOrder(await ops.LoadOrder(id), r.Percent, r.Reason))).Needs("pos.discount");
        g.MapPost("/{id:int}/close", (int id, SettleReq r, Ops ops) => ops.Run(async () => { var f = await ops.CloseOrder(await ops.LoadOrder(id), r); return new { folioId = f?.Id, f?.Code }; })).Needs("pos.order");
        g.MapPost("/{id:int}/cancel", (int id, Ops ops) => ops.Run(async () => ops.CancelOrder(await ops.LoadOrder(id)))).Needs("pos.order");

        // ---------- Bếp, bar ----------
        api.MapGet("/kitchen", async (ResortDb db, Station? station, int? outletId) => await db.OrderLines.Where(l => l.Order!.PropertyId == db.Prop && l.Order.Status == OrderStatus.Open && (l.Status == DishStatus.Sent || l.Status == DishStatus.Cooking || l.Status == DishStatus.Ready) && (station == null || l.Station == station) && (outletId == null || l.Order.OutletId == outletId)).OrderBy(l => l.SentAt).ThenBy(l => l.Id)
            .Select(l => new { l.Id, l.OrderId, l.Order!.Code, Outlet = l.Order.Outlet!.Name, Table = l.Order.Table!.Name, Room = l.Order.Stay!.Room!.Number, l.Order.Kind, l.Order.Note, l.Name, l.Qty, Remark = l.Note, l.Station, l.Status, l.SentAt, l.ReadyAt }).ToListAsync());
        api.MapPost("/kitchen/{lineId:int}/{status}", (int lineId, DishStatus status, Ops ops) => ops.Run(async () => { await ops.Step(lineId, status); })).Needs("kitchen.view");

        // ---------- Đặt bàn ----------
        api.MapGet("/table-bookings", async (ResortDb db, DateOnly from, DateOnly to, int? outletId) => await db.TableBookings.Where(b => b.At >= from.Start() && b.At < to.AddDays(1).Start() && (outletId == null || b.OutletId == outletId)).OrderBy(b => b.At).Select(b => new { b.Id, b.Code, b.OutletId, Outlet = b.Outlet!.Name, b.TableId, Table = b.Table!.Name, b.Name, b.Phone, b.At, b.Covers, b.Note, b.Status }).ToListAsync());
        api.MapPost("/table-bookings", (TableBookingReq r, Ops ops) => ops.Run(async () => { var b = await BookTable(ops, r); return new { b.Code }; })).Needs("tablebook.add");
        api.MapPost("/table-bookings/{id:int}", (int id, TableBookingStatus status, int? tableId, Ops ops) => ops.Run(async () =>
        {
            var b = await ops.Db.TableBookings.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Đặt bàn");
            if (tableId is not null) { AppError.If(!await ops.Db.Tables.AnyAsync(t => t.Id == tableId && t.OutletId == b.OutletId), "Bàn không thuộc điểm bán này."); b.TableId = tableId; }
            b.Status = status;
        })).Needs("tablebook.edit");

        // ---------- Ăn sáng ----------
        api.MapGet("/breakfast", async (ResortDb db) =>
        {
            var today = Clock.Today;
            return await db.Stays.Where(s => s.Status == StayStatus.InHouse && s.Arrival < today && s.Departure >= today && s.RatePlan!.Meal != MealPlan.RoomOnly).OrderBy(s => s.Room!.Number).Select(s => new { s.Id, Room = s.Room!.Number, Guest = s.Reservation!.Guest!.FullName, Pax = s.Adults + s.Children, Used = db.Breakfasts.Where(b => b.StayId == s.Id && b.Date == today).Sum(b => b.Pax) }).ToListAsync();
        });
        api.MapPost("/breakfast/{stayId:int}", (int stayId, int pax, Ops ops) => ops.Run(async () =>
        {
            var s = await ops.Db.Stays.Include(x => x.RatePlan).FirstOrDefaultAsync(x => x.Id == stayId && x.Status == StayStatus.InHouse) ?? throw AppError.NotFound("Phòng");
            AppError.If(s.RatePlan!.Meal == MealPlan.RoomOnly, "Gói phòng này không kèm bữa sáng.");
            var used = await ops.Db.Breakfasts.Where(b => b.StayId == stayId && b.Date == Clock.Today).SumAsync(b => b.Pax);
            AppError.If(pax < 1 || used + pax > s.Adults + s.Children, $"Phòng này còn {s.Adults + s.Children - used} suất.");
            ops.Db.Breakfasts.Add(new BreakfastLog { StayId = stayId, Date = Clock.Today, Pax = pax, At = Clock.UtcNow });
        })).Needs("tablebook.edit");
    }

    public static async Task<TableBooking> BookTable(Ops ops, TableBookingReq r, int? stayId = null)
    {
        var o = await ops.Db.Outlets.FirstOrDefaultAsync(x => x.Id == r.OutletId && x.IsActive) ?? throw AppError.NotFound("Điểm bán");
        AppError.If(!o.TakesBookings, "Điểm bán này không nhận đặt bàn.");
        AppError.If(r.Covers is < 1 or > 300, "Số khách không hợp lệ.");
        AppError.If(r.At < Clock.UtcNow, "Giờ này đã qua.");
        var time = TimeOnly.FromDateTime(r.At.Local());
        AppError.If(o.Open < o.Close && (time < o.Open || time >= o.Close), $"Nhà hàng mở từ {o.Open:HH\\:mm} đến {o.Close:HH\\:mm}.");
        if (r.TableId is { } t)
        {
            AppError.If(!await ops.Db.Tables.AnyAsync(x => x.Id == t && x.OutletId == o.Id), "Bàn không thuộc điểm bán này.");
            AppError.If(await ops.Db.TableBookings.AnyAsync(b => b.TableId == t && b.Status == TableBookingStatus.Booked && b.At > r.At.AddHours(-2) && b.At < r.At.AddHours(2)), "Bàn đã có người đặt trong vòng 2 giờ.");
        }
        var x = new TableBooking { Code = Ops.Code(), OutletId = o.Id, Outlet = o, TableId = r.TableId, Name = r.Name.Need("tên khách", 150), Phone = r.Phone.Phone(), At = r.At, Covers = r.Covers, Note = r.Note.Cut(300), StayId = stayId };
        ops.Db.TableBookings.Add(x);
        return x;
    }
}
