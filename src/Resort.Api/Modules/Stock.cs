using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

public record PurchaseLineReq(int ItemId, decimal Qty, decimal Price);
public record PurchaseReq(int SupplierId, int WarehouseId, DateOnly? Expected, string? Note, List<PurchaseLineReq> Lines);
public record StockReq(int WarehouseId, List<QtyReq> Lines, string? Note = null, int? ToId = null, MoveKind? Kind = null);

public static class Stock
{
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/warehouses", async (ResortDb db) => await db.Warehouses.OrderBy(w => w.Id).ToListAsync());
        api.Editable<Warehouse>("/warehouses", "Kho", (w, _) => { w.Code.Need("mã kho", 20); w.Name.Need("tên kho"); return Task.CompletedTask; }, perm: "stock.warehouse");
        api.MapGet("/stock-items", async (ResortDb db) => await db.StockItems.OrderBy(i => i.Category).ThenBy(i => i.Name).ToListAsync());
        api.Editable<StockItem>("/stock-items", "Mặt hàng", (i, _) => { i.Code = i.Code.Need("mã hàng", 30).ToUpperInvariant(); i.Name.Need("tên hàng"); i.Unit.Need("đơn vị", 20); AppError.If(i.MinQty < 0 || i.MinibarPrice < 0, "Số không được âm."); return Task.CompletedTask; }, perm: "stock.item");
        var g = api.MapGroup("/stock").Needs("stock.view");
        g.MapGet("/", async (ResortDb db, int? warehouseId) => await db.Balances.Where(b => b.Warehouse!.PropertyId == db.Prop && (warehouseId == null || b.WarehouseId == warehouseId)).OrderBy(b => b.Item!.Category).ThenBy(b => b.Item!.Name).Select(b => new { b.Id, b.WarehouseId, Warehouse = b.Warehouse!.Name, b.ItemId, b.Item!.Code, b.Item.Name, b.Item.Category, b.Item.Unit, b.Qty, b.AvgCost, Value = b.Qty * b.AvgCost, b.Item.MinQty, Low = b.Qty < b.Item.MinQty }).ToListAsync());
        g.MapGet("/moves", async (ResortDb db, int? warehouseId, int? itemId, MoveKind? kind, DateOnly? from, DateOnly? to, int? page, int? size) => await db.Moves.Where(m => m.Warehouse!.PropertyId == db.Prop && (warehouseId == null || m.WarehouseId == warehouseId) && (itemId == null || m.ItemId == itemId) && (kind == null || m.Kind == kind) && (from == null || m.At >= from.Value.Start()) && (to == null || m.At < to.Value.AddDays(1).Start())).OrderByDescending(m => m.Id).Select(m => new { m.Id, m.At, Warehouse = m.Warehouse!.Name, Item = m.Item!.Name, m.Item.Unit, m.Qty, m.UnitCost, Value = m.Qty * m.UnitCost, m.Kind, m.Note, User = m.User!.FullName }).Paged(page ?? 1, size));
        g.MapPost("/transfer", (StockReq r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(!await ops.Db.Warehouses.AnyAsync(w => w.Id == r.WarehouseId) || !await ops.Db.Warehouses.AnyAsync(w => w.Id == r.ToId), "Kho không tồn tại.");
            await ops.Transfer(r.WarehouseId, r.ToId ?? 0, r.Lines, r.Note);
        })).Needs("stock.move");
        g.MapPost("/take", (StockReq r, Ops ops) => ops.Run(async () => { await Own(ops, r.WarehouseId); await ops.Take(r.WarehouseId, r.Kind ?? MoveKind.Issue, r.Lines, r.Note); })).Needs("stock.move");
        g.MapPost("/count", (StockReq r, Ops ops) => ops.Run(async () => { await Own(ops, r.WarehouseId); return new { changed = await ops.CountStock(r.WarehouseId, r.Lines, r.Note) }; })).Needs("stock.count");

        var p = api.MapGroup("/purchases").Needs("purchase.view");
        p.MapGet("/", async (ResortDb db, PurchaseStatus? status, int? page, int? size) => await db.Purchases.Where(x => status == null || x.Status == status).OrderByDescending(x => x.Id).Select(x => new { x.Id, x.Code, x.SupplierId, Supplier = x.Supplier!.Name, x.WarehouseId, Warehouse = x.Warehouse!.Name, x.Date, x.Expected, x.Status, x.Note, User = x.User!.FullName, x.ApprovedBy, Total = x.Lines.Sum(l => l.Qty * l.Price), Received = x.Lines.Sum(l => l.Received * l.Price), Lines = x.Lines.Select(l => new { l.Id, l.ItemId, Item = l.Item!.Name, l.Item.Unit, l.Qty, l.Price, l.Received }).ToList() }).Paged(page ?? 1, size));
        p.MapPost("/", (PurchaseReq r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(r.Lines is not { Count: > 0 } || r.Lines.Any(l => l.Qty <= 0 || l.Price < 0), "Nhập số lượng và đơn giá cho từng mặt hàng.");
            AppError.If(r.Lines.Select(l => l.ItemId).Distinct().Count() != r.Lines.Count, "Mỗi mặt hàng chỉ ghi một dòng.");
            AppError.If(!await ops.Db.Partners.AnyAsync(x => x.Id == r.SupplierId && x.Kind == PartnerKind.Supplier && x.IsActive), "Chọn nhà cung cấp.");
            await Own(ops, r.WarehouseId);
            var limit = (await ops.Property()).PurchaseLimit;
            var total = r.Lines.Sum(l => l.Qty * l.Price);
            var free = limit <= 0 || total < limit || ops.Me.Can("purchase.approve");
            var x = new Purchase { Code = await ops.Number("DM"), SupplierId = r.SupplierId, WarehouseId = r.WarehouseId, Date = await ops.Today(), Expected = r.Expected, Note = r.Note.Cut(300), UserId = ops.Me.Id, Status = free ? PurchaseStatus.Approved : PurchaseStatus.Pending, ApprovedBy = free && ops.Me.Can("purchase.approve") ? ops.Me.Name : "", Lines = r.Lines.Select(l => new PurchaseLine { ItemId = l.ItemId, Qty = l.Qty, Price = l.Price }).ToList() };
            ops.Db.Purchases.Add(x);
            ops.Log("Lập đơn mua", $"{x.Code}: {total.Vnd()}");
            await ops.Db.SaveChangesAsync();
            return new { x.Id, x.Code, x.Status };
        })).Needs("purchase.add");
        p.MapPost("/{id:int}/approve", (int id, Ops ops) => ops.Run(async () => { var x = await One(ops, id); AppError.If(x.Status != PurchaseStatus.Pending, "Đơn không chờ duyệt."); (x.Status, x.ApprovedBy) = (PurchaseStatus.Approved, ops.Me.Name); ops.Log("Duyệt đơn mua", x.Code); })).Needs("purchase.approve");
        p.MapPost("/{id:int}/receive", (int id, List<QtyReq> lines, Ops ops) => ops.Run(async () => { await ops.Receive(id, lines); })).Needs("purchase.receive");
        p.MapPost("/{id:int}/close", (int id, Ops ops) => ops.Run(async () => { var x = await One(ops, id); AppError.If(x.Status is PurchaseStatus.Closed or PurchaseStatus.Cancelled or PurchaseStatus.Received, "Đơn đã kết thúc."); x.Status = await ops.Db.Moves.AnyAsync(m => m.PurchaseId == id) ? PurchaseStatus.Closed : PurchaseStatus.Cancelled; ops.Log("Kết thúc đơn mua", x.Code); })).Needs("purchase.receive");
    }
    private static async Task Own(Ops ops, int id) => AppError.If(!await ops.Db.Warehouses.AnyAsync(w => w.Id == id), "Kho không tồn tại.");
    private static async Task<Purchase> One(Ops ops, int id) => await ops.Db.Purchases.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Đơn mua");
}
