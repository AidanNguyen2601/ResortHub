using Microsoft.EntityFrameworkCore;
using Resort.Api.Data;

namespace Resort.Api.Core;

public record QtyReq(int ItemId, decimal Qty);

public partial class Ops
{
    private async Task<StockBalance> Balance(int warehouseId, int itemId)
    {
        var b = db.Balances.Local.FirstOrDefault(x => x.WarehouseId == warehouseId && x.ItemId == itemId) ?? await db.Balances.FirstOrDefaultAsync(x => x.WarehouseId == warehouseId && x.ItemId == itemId);
        if (b is not null) return b;
        AppError.If(!await db.Warehouses.AnyAsync(w => w.Id == warehouseId), "Kho không tồn tại.");
        // Chưa từng nhập ở kho này: lấy giá vốn của kho khác trong cơ sở làm giá tạm.
        var cost = await db.Balances.Where(x => x.ItemId == itemId && x.Warehouse!.PropertyId == db.Prop && x.AvgCost > 0).Select(x => (decimal?)x.AvgCost).FirstOrDefaultAsync() ?? 0;
        return db.Balances.Add(new StockBalance { WarehouseId = warehouseId, ItemId = itemId, AvgCost = cost }).Entity;
    }

    /// <summary>Ghi một biến động kho. Dương là nhập, âm là xuất. Chỉ bán hàng (món, minibar) được phép làm tồn âm.</summary>
    public async Task<StockMove> Move(int warehouseId, int itemId, decimal qty, MoveKind kind, decimal? cost = null, string? note = null, Action<StockMove>? link = null)
    {
        qty = Math.Round(qty, 4);
        AppError.If(qty == 0, "Số lượng phải khác 0.");
        var b = await Balance(warehouseId, itemId);
        if (qty < 0 && b.Qty + qty < 0 && kind is not (MoveKind.Sale or MoveKind.Minibar))
        {
            var name = await db.StockItems.Where(i => i.Id == itemId).Select(i => i.Name).FirstOrDefaultAsync();
            throw new AppError($"{name} chỉ còn {b.Qty:#,0.###} trong kho.");
        }
        if (qty > 0 && cost is { } c) b.AvgCost = b.Qty <= 0 ? c : Math.Round((b.Qty * b.AvgCost + qty * c) / (b.Qty + qty), 4);
        var m = new StockMove { WarehouseId = warehouseId, ItemId = itemId, Qty = qty, UnitCost = cost ?? b.AvgCost, Kind = kind, At = Clock.UtcNow, Note = note.Cut(300), UserId = me.Id };
        b.Qty += qty;
        link?.Invoke(m);
        db.Moves.Add(m);
        return m;
    }

    public async Task Transfer(int from, int to, List<QtyReq> lines, string? note)
    {
        AppError.If(from == to, "Hai kho phải khác nhau.");
        AppError.If(lines.Count == 0 || lines.Any(l => l.Qty <= 0), "Nhập số lượng lớn hơn 0.");
        foreach (var l in lines)
        {
            var m = await Move(from, l.ItemId, -l.Qty, MoveKind.TransferOut, note: note);
            await Move(to, l.ItemId, l.Qty, MoveKind.TransferIn, m.UnitCost, note);
        }
        Log("Chuyển kho", $"{lines.Count} mặt hàng. {note}");
    }
    public async Task Take(int warehouseId, MoveKind kind, List<QtyReq> lines, string? note)
    {
        AppError.If(kind is not (MoveKind.Issue or MoveKind.Waste or MoveKind.SupplierReturn), "Loại phiếu xuất không hợp lệ.");
        AppError.If(lines.Count == 0 || lines.Any(l => l.Qty <= 0), "Nhập số lượng lớn hơn 0.");
        note = note.Need("lý do xuất");
        foreach (var l in lines) await Move(warehouseId, l.ItemId, -l.Qty, kind, note: note);
        Log(kind == MoveKind.Waste ? "Hủy hàng" : kind == MoveKind.Issue ? "Xuất dùng" : "Trả nhà cung cấp", $"{lines.Count} mặt hàng. {note}");
    }
    /// <summary>Kiểm kê: nhập số đếm được, hệ thống ghi phần chênh lệch.</summary>
    public async Task<int> CountStock(int warehouseId, List<QtyReq> lines, string? note)
    {
        AppError.If(lines.Any(l => l.Qty < 0), "Số đếm không được âm.");
        var n = 0;
        foreach (var l in lines)
        {
            var diff = l.Qty - (await Balance(warehouseId, l.ItemId)).Qty;
            if (diff == 0) continue;
            await Move(warehouseId, l.ItemId, diff, MoveKind.Count, note: note);
            n++;
        }
        Log("Kiểm kê", $"{lines.Count} mặt hàng, {n} chênh lệch. {note}");
        return n;
    }

    public async Task<Purchase> Receive(int purchaseId, List<QtyReq> lines)
    {
        var p = await db.Purchases.Include(x => x.Lines).ThenInclude(l => l.Item).FirstOrDefaultAsync(x => x.Id == purchaseId) ?? throw AppError.NotFound("Đơn mua");
        AppError.If(p.Status != PurchaseStatus.Approved, p.Status == PurchaseStatus.Pending ? "Đơn mua chưa được duyệt." : "Đơn mua không còn nhận hàng.");
        AppError.If(lines.All(l => l.Qty <= 0), "Nhập số lượng nhận.");
        foreach (var r in lines.Where(l => l.Qty > 0))
        {
            var l = p.Lines.FirstOrDefault(x => x.ItemId == r.ItemId) ?? throw AppError.NotFound("Mặt hàng trong đơn");
            AppError.If(l.Received + r.Qty > l.Qty * 1.1m, $"{l.Item!.Name}: nhận vượt quá 10% số đặt.");
            await Move(p.WarehouseId, l.ItemId, r.Qty, MoveKind.Receive, l.Price, p.Code, m => m.PurchaseId = p.Id);
            l.Received += r.Qty;
        }
        if (p.Lines.All(l => l.Received >= l.Qty)) p.Status = PurchaseStatus.Received;
        Log("Nhận hàng mua", p.Code);
        return p;
    }

    /// <summary>Ghi minibar khách đã dùng vào hóa đơn của phòng và trừ kho minibar.</summary>
    public async Task<decimal> Minibar(int roomId, List<QtyReq> lines)
    {
        lines = lines.Where(l => l.Qty > 0).ToList();
        AppError.If(lines.Count == 0, "Chọn món khách đã dùng.");
        var s = await db.Stays.Include(x => x.Room).FirstOrDefaultAsync(x => x.RoomId == roomId && x.Status == StayStatus.InHouse) ?? throw new AppError("Phòng không có khách đang ở. Báo lễ tân để tính vào hóa đơn.");
        var folio = await MainFolio(s.ReservationId);
        var store = await db.Warehouses.Where(w => w.IsMinibar && w.IsActive).Select(w => (int?)w.Id).FirstOrDefaultAsync() ?? throw new AppError("Cơ sở chưa có kho minibar.");
        decimal sum = 0;
        foreach (var l in lines)
        {
            var i = await db.StockItems.FirstOrDefaultAsync(x => x.Id == l.ItemId && x.MinibarPrice > 0) ?? throw AppError.NotFound("Món minibar");
            await Move(store, i.Id, -l.Qty, MoveKind.Minibar, note: "Phòng " + s.Room!.Number);
            await Charge(folio, LineKind.Minibar, $"Minibar {i.Name}, phòng {s.Room.Number}", i.MinibarPrice * l.Qty, l.Qty, i.Tax, x => x.StayId = s.Id);
            sum += i.MinibarPrice * l.Qty;
        }
        return sum;
    }
}
