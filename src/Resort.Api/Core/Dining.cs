using Microsoft.EntityFrameworkCore;
using Resort.Api.Data;

namespace Resort.Api.Core;

public record DishReq(int MenuItemId, decimal Qty = 1, string? Note = null);
public record OrderReq(int OutletId, OrderKind Kind = OrderKind.DineIn, int? TableId = null, int? StayId = null, int Covers = 1, string? Note = null, List<DishReq>? Dishes = null, bool Send = false);

public partial class Ops
{
    public async Task<Order> LoadOrder(int id) => await db.Orders.Include(o => o.Lines).Include(o => o.Outlet).Include(o => o.Table).Include(o => o.Stay).ThenInclude(s => s!.Room).FirstOrDefaultAsync(o => o.Id == id) ?? throw AppError.NotFound("Phiếu gọi món");
    private static void Open(Order o) => AppError.If(o.Status != OrderStatus.Open, "Phiếu đã đóng.");

    public async Task<Order> OpenOrder(OrderReq r, bool byGuest = false)
    {
        var outlet = await db.Outlets.FirstOrDefaultAsync(x => x.Id == r.OutletId && x.IsActive) ?? throw AppError.NotFound("Điểm bán");
        AppError.If(r.Covers is < 1 or > 500, "Số khách không hợp lệ.");
        if (r.Kind == OrderKind.DineIn)
        {
            AppError.If(r.TableId is null, "Chọn bàn.");
            AppError.If(!await db.Tables.AnyAsync(t => t.Id == r.TableId && t.OutletId == outlet.Id && t.IsActive), "Bàn không thuộc điểm bán này.");
        }
        if (r.StayId is { } stay) AppError.If(!await db.Stays.AnyAsync(s => s.Id == stay && s.Status == StayStatus.InHouse), "Khách không còn ở.");
        AppError.If(r.Kind == OrderKind.RoomService && r.StayId is null, "Chọn phòng gọi món.");
        var o = new Order { Code = await Number("GM"), OutletId = outlet.Id, Outlet = outlet, Kind = r.Kind, TableId = r.Kind == OrderKind.DineIn ? r.TableId : null, StayId = r.StayId, Covers = r.Covers, Note = r.Note.Cut(300), OpenedAt = Clock.UtcNow, UserId = me.Id, ByGuest = byGuest };
        db.Orders.Add(o);
        if (r.Dishes is { Count: > 0 }) await AddDishes(o, r.Dishes);
        if (r.Send) await Send(o);
        return o;
    }

    public async Task AddDishes(Order o, List<DishReq> dishes)
    {
        Open(o);
        var ids = dishes.Select(d => d.MenuItemId).ToList();
        var menu = await db.MenuItems.Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id);
        foreach (var d in dishes)
        {
            if (!menu.TryGetValue(d.MenuItemId, out var m) || !m.IsActive || m.OutletIds.Count > 0 && !m.OutletIds.Contains(o.OutletId)) throw new AppError("Món không có ở điểm bán này.");
            AppError.If(!m.Available, $"Món {m.Name} đã hết.");
            AppError.If(d.Qty is <= 0 or > 500, "Số lượng món không hợp lệ.");
            var same = o.Lines.FirstOrDefault(l => l.Status == DishStatus.Draft && l.MenuItemId == m.Id && l.Note == d.Note.Cut(200));
            if (same is not null) same.Qty += d.Qty;
            else o.Lines.Add(new OrderLine { MenuItemId = m.Id, Name = m.Name, Qty = d.Qty, Price = m.Price, Note = d.Note.Cut(200), Station = m.Station, Tax = m.Tax });
        }
    }

    /// <summary>Gửi các món nháp xuống bếp, bar; trừ kho theo định lượng.</summary>
    public async Task Send(Order o)
    {
        Open(o);
        var drafts = o.Lines.Where(l => l.Status == DishStatus.Draft).ToList();
        AppError.If(drafts.Count == 0, "Không có món mới để gửi.");
        await db.SaveChangesAsync();
        var ids = drafts.Select(l => l.MenuItemId).ToList();
        var recipes = await db.MenuItems.Include(m => m.Recipe).Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.Recipe);
        var store = await db.Outlets.Where(x => x.Id == o.OutletId).Select(x => x.WarehouseId).FirstAsync();
        foreach (var l in drafts)
        {
            foreach (var r in recipes[l.MenuItemId])
            {
                var m = await Move(store, r.StockItemId, -l.Qty * r.Qty * (1 + r.WastePercent / 100), MoveKind.Sale, note: o.Code, link: x => x.OrderLineId = l.Id);
                l.Cost += -m.Qty * m.UnitCost;
            }
            (l.Status, l.SentAt) = (DishStatus.Sent, Clock.UtcNow);
        }
    }

    public async Task VoidDish(Order o, int lineId, string? reason)
    {
        Open(o);
        var l = o.Lines.FirstOrDefault(x => x.Id == lineId) ?? throw AppError.NotFound("Món");
        if (l.Status == DishStatus.Draft) { o.Lines.Remove(l); return; }
        AppError.If(l.Status == DishStatus.Voided, "Món này đã hủy.");
        AppError.If(!me.Can("pos.voidSent"), "Món đã gửi bếp, chỉ thu ngân hoặc quản lý được hủy.");
        l.VoidReason = reason.Need("lý do hủy món");
        // Bếp chưa làm thì trả nguyên liệu về kho; đã làm thì tính vào hao phí.
        if (l.Status == DishStatus.Sent)
        {
            var used = await db.Moves.Where(m => m.OrderLineId == l.Id && m.Kind == MoveKind.Sale).ToListAsync();
            var whole = used.Sum(m => -m.Qty * m.UnitCost); // món đã tách bớt sang phiếu khác thì chỉ trả phần còn lại
            foreach (var m in used) await Move(m.WarehouseId, m.ItemId, -m.Qty * (whole > 0 ? l.Cost / whole : 1), MoveKind.SaleVoid, m.UnitCost, "Hủy món " + o.Code, x => x.OrderLineId = l.Id);
            l.Cost = 0;
        }
        l.Status = DishStatus.Voided;
        Log("Hủy món", $"{o.Code}: {l.Name} x{l.Qty:0.##}. {reason}");
    }

    public async Task<Order> Step(int lineId, DishStatus to)
    {
        var l = await db.OrderLines.Include(x => x.Order).FirstOrDefaultAsync(x => x.Id == lineId && x.Order!.PropertyId == db.Prop) ?? throw AppError.NotFound("Món");
        var ok = (l.Status, to) is (DishStatus.Sent, DishStatus.Cooking) or (DishStatus.Sent, DishStatus.Ready) or (DishStatus.Cooking, DishStatus.Ready) or (DishStatus.Ready, DishStatus.Served) or (DishStatus.Ready, DishStatus.Cooking);
        AppError.If(!ok, "Món đã chuyển trạng thái, tải lại để xem.");
        l.Status = to;
        if (to == DishStatus.Ready) l.ReadyAt = Clock.UtcNow;
        return l.Order!;
    }

    public async Task MoveTable(Order o, int tableId)
    {
        Open(o);
        var t = await db.Tables.FirstOrDefaultAsync(x => x.Id == tableId && x.OutletId == o.OutletId && x.IsActive) ?? throw AppError.NotFound("Bàn");
        (o.Kind, o.TableId, o.Table) = (OrderKind.DineIn, t.Id, t);
    }
    /// <summary>Tách một số món sang phiếu mới cùng bàn, để khách trả riêng.</summary>
    public async Task<Order> SplitOrder(Order o, List<QtyReq> lines)
    {
        Open(o);
        var n = new Order { Code = await Number("GM"), OutletId = o.OutletId, Kind = o.Kind, TableId = o.TableId, StayId = o.StayId, Covers = 1, OpenedAt = Clock.UtcNow, UserId = me.Id, DiscountPercent = o.DiscountPercent, DiscountReason = o.DiscountReason };
        foreach (var r in lines.Where(x => x.Qty > 0))
        {
            var l = o.Lines.FirstOrDefault(x => x.Id == r.ItemId && x.Status is not (DishStatus.Voided or DishStatus.Draft)) ?? throw AppError.NotFound("Món");
            AppError.If(r.Qty > l.Qty, $"{l.Name} chỉ có {l.Qty:0.##} phần.");
            var cost = Math.Round(l.Cost * r.Qty / l.Qty, 4);
            n.Lines.Add(new OrderLine { MenuItemId = l.MenuItemId, Name = l.Name, Qty = r.Qty, Price = l.Price, Note = l.Note, Station = l.Station, Tax = l.Tax, Status = l.Status, SentAt = l.SentAt, ReadyAt = l.ReadyAt, Cost = cost });
            (l.Qty, l.Cost) = (l.Qty - r.Qty, l.Cost - cost);
        }
        AppError.If(n.Lines.Count == 0, "Chọn món cần tách.");
        o.Lines.RemoveAll(l => l.Qty == 0);
        AppError.If(o.Lines.All(l => l.Status is DishStatus.Voided or DishStatus.Draft), "Phiếu cũ phải còn ít nhất một món.");
        db.Orders.Add(n);
        return n;
    }

    public static decimal Total(Order o) => (o.Lines.Where(l => l.Status is not (DishStatus.Voided or DishStatus.Draft)).Sum(l => l.Qty * l.Price) * (1 - o.DiscountPercent / 100)).Whole();

    public async Task<Folio?> CloseOrder(Order o, SettleReq r)
    {
        Open(o);
        AppError.If(o.Lines.Any(l => l.Status == DishStatus.Draft), "Còn món chưa gửi bếp. Gửi hoặc xóa trước khi tính tiền.");
        var live = o.Lines.Where(l => l.Status != DishStatus.Voided).ToList();
        AppError.If(live.Count == 0, "Phiếu không có món. Hủy phiếu thay vì tính tiền.");
        AppError.If(r.StayId is null && !me.Can("pos.pay"), "Chỉ thu ngân được thu tiền.");
        var name = $"{o.Outlet!.Name}{(o.Table is null ? "" : ", bàn " + o.Table.Name)}";
        var f = await Settle(r, FolioKind.Outlet, name, async (folio, stay) =>
        {
            // Phần lẻ do giảm giá dồn vào nhóm cuối để tổng khớp phiếu.
            var groups = live.GroupBy(l => (l.Station, l.Tax)).OrderBy(g => g.Key).ToList();
            var left = Total(o);
            foreach (var g in groups)
            {
                var amount = g == groups[^1] ? left : (g.Sum(l => l.Qty * l.Price) * (1 - o.DiscountPercent / 100)).Whole();
                left -= amount;
                await Charge(folio, g.Key.Station == Station.Kitchen ? LineKind.Food : LineKind.Beverage, $"{name}, {(g.Key.Station == Station.Kitchen ? "món ăn" : g.Key.Tax == TaxKind.Alcohol ? "rượu bia" : "đồ uống")}, phiếu {o.Code}", amount, tax: g.Key.Tax, link: l => (l.OrderId, l.OutletId, l.StayId) = (o.Id, o.OutletId, stay));
            }
        });
        foreach (var l in live) l.Status = DishStatus.Served;
        (o.Status, o.ClosedAt) = (OrderStatus.Closed, Clock.UtcNow);
        if (r.StayId is not null) o.StayId = r.StayId;
        await db.SaveChangesAsync();
        o.FolioId = f.Id;
        return f;
    }

    public void DiscountOrder(Order o, decimal percent, string? reason)
    {
        Open(o);
        AppError.If(!me.Can("pos.discount"), "Chỉ thu ngân hoặc quản lý được giảm giá.");
        AppError.If(percent is < 0 or > 100 || percent > 10 && !me.Can("pos.discountHigh"), "Thu ngân giảm tối đa 10%. Mức cao hơn cần quản lý.");
        (o.DiscountPercent, o.DiscountReason) = (percent, percent == 0 ? "" : reason.Need("lý do giảm giá"));
        Log("Giảm giá phiếu", $"{o.Code}: {percent:0.#}%. {reason}");
    }
    public void CancelOrder(Order o)
    {
        Open(o);
        AppError.If(o.Lines.Any(l => l.Status is not (DishStatus.Voided or DishStatus.Draft)), "Còn món đã gửi bếp. Hủy từng món trước.");
        o.Lines.RemoveAll(l => l.Status == DishStatus.Draft);
        (o.Status, o.ClosedAt) = (OrderStatus.Cancelled, Clock.UtcNow);
    }
}
