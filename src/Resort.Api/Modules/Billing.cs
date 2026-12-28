using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

public record ChargeReq(LineKind Kind, string Text, decimal Amount, decimal Qty = 1, int? StayId = null, TaxKind Tax = TaxKind.Standard);
public record DiscountReq(LineKind Against, decimal Amount, string Reason);
public record MoveLinesReq(int[] LineIds, int? ToId, string? Name);
public record BillToReq(string? BillTo, string? BillTaxCode, string? BillAddress);
public record ShiftReq(decimal Amount, string? Note = null);
public record ReceiptReq(DateOnly? Date, decimal Amount, PayMethod Method, string? Note);

public static class Billing
{

    public static void Map(RouteGroupBuilder api)
    {
        var g = api.MapGroup("/folios");
        g.MapGet("/", async (ResortDb db, FolioKind? kind, bool? open, DateOnly? from, DateOnly? to, string? q, int? page, int? size) =>
        {
            var x = db.Folios.AsQueryable();
            if (kind is { } k) x = x.Where(f => f.Kind == k);
            if (open is { } o) x = x.Where(f => (f.ClosedAt == null) == o);
            if (from is { } a) x = x.Where(f => f.OpenedAt >= a.Start());
            if (to is { } b) x = x.Where(f => f.OpenedAt < b.AddDays(1).Start());
            if (!string.IsNullOrWhiteSpace(q)) x = x.Where(f => EF.Functions.ILike(f.Code + " " + f.Name + " " + f.BillTo, $"%{q.Trim()}%") || f.Reservation!.Code == q.Trim().ToUpper());
            return await x.OrderByDescending(f => f.Id).Select(f => new { f.Id, f.Code, f.Kind, f.Name, f.ReservationId, Reservation = f.Reservation!.Code, f.EventId, f.OpenedAt, f.ClosedAt, Charged = f.Lines.Where(l => l.VoidedAt == null).Sum(l => l.Amount), Paid = f.Payments.Where(p => p.VoidedAt == null).Sum(p => p.Amount) }).Paged(page ?? 1, size);
        }).Needs("billing.view");
        g.MapGet("/{id:int}", async (int id, Ops ops) =>
        {
            var f = await ops.LoadFolio(id);
            return new
            {
                f.Id, f.Code, f.Kind, f.Name, f.ReservationId, f.EventId, f.OpenedAt, f.ClosedAt, f.BillTo, f.BillTaxCode, f.BillAddress, charged = f.Charged(), paid = f.Paid(), balance = f.Balance(),
                lines = f.Lines.OrderBy(l => l.Date).ThenBy(l => l.Id).Select(l => { var x = Money.Split(l.Amount, l.ServicePercent, l.TaxPercent); return new { l.Id, l.Date, l.Kind, l.Text, l.Qty, l.Amount, l.ServicePercent, l.TaxPercent, x.Net, x.Service, x.Tax, l.OrderId, l.VoidedAt, l.VoidReason, l.VoidedBy }; }),
                payments = f.Payments.OrderBy(p => p.Id).Select(p => new { p.Id, p.Code, p.Date, p.At, p.Kind, p.Method, p.Amount, p.Ref, p.VoidedAt, p.VoidReason, p.VoidedBy })
            };
        }).Needs("billing.view");
        g.MapPost("/{id:int}/charge", (int id, ChargeReq r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(r.Kind is LineKind.Discount or LineKind.Room && !ops.Me.Can("billing.discount"), "Dùng đúng chức năng cho loại chi phí này.");
            AppError.If(r.Amount <= 0 || r.Qty <= 0, "Số tiền phải lớn hơn 0.");
            await ops.Charge(await ops.LoadFolio(id), r.Kind, r.Text.Need("nội dung", 300), r.Amount, r.Qty, r.Tax, l => l.StayId = r.StayId);
        })).Needs("billing.charge");
        g.MapPost("/{id:int}/discount", (int id, DiscountReq r, Ops ops) => ops.Run(async () => { await ops.Discount(id, r.Against, r.Amount.Whole(), r.Reason); })).Needs("billing.discount");
        g.MapPost("/{id:int}/pay", (int id, PayReq r, Ops ops) => ops.Run(async () =>
        {
            var f = await ops.LoadFolio(id);
            var p = await ops.Pay(f, r);
            await ops.Db.SaveChangesAsync();
            return new { p.Id, p.Code };
        })).Needs("billing.pay");
        g.MapPost("/{id:int}/move", (int id, MoveLinesReq r, Ops ops) => ops.Run(async () => { var f = await ops.MoveLines(id, r.LineIds, r.ToId, r.Name); await ops.Db.SaveChangesAsync(); return new { f.Id, f.Code }; })).Needs("billing.move");
        g.MapPut("/{id:int}/bill-to", (int id, BillToReq r, Ops ops) => ops.Run(async () => { var f = await ops.LoadFolio(id); (f.BillTo, f.BillTaxCode, f.BillAddress) = (r.BillTo.Cut(300), r.BillTaxCode.Cut(20), r.BillAddress.Cut(300)); })).Needs("billing.billTo");
        api.MapPost("/folio-lines/{id:int}/void", (int id, ReasonReq r, Ops ops) => ops.Run(() => ops.VoidLine(id, r.Reason ?? ""))).Needs("billing.voidLine");
        api.MapPost("/payments/{id:int}/void", (int id, ReasonReq r, Ops ops) => ops.Run(() => ops.VoidPayment(id, r.Reason ?? ""))).Needs("billing.voidPay");
        api.MapGet("/payments", async (ResortDb db, DateOnly from, DateOnly to, PayMethod? method, int? page, int? size) => await db.Payments.Where(p => p.Folio!.PropertyId == db.Prop && p.Date >= from && p.Date <= to && (method == null || p.Method == method)).OrderByDescending(p => p.Id).Select(p => new { p.Id, p.Code, p.Date, p.At, p.Kind, p.Method, p.Amount, p.Ref, Folio = p.Folio!.Code, p.Folio.Name, Partner = p.Partner!.Name, User = p.User!.FullName, p.VoidedAt, p.VoidReason }).Paged(page ?? 1, size)).Needs("billing.payments");

        // ---------- Ca thu ngân ----------
        var s = api.MapGroup("/shifts").Needs("shift.view");
        static IQueryable<object> View(ResortDb db, IQueryable<CashShift> q) => q.Select(x => (object)new
        {
            x.Id, x.Code, User = x.User!.FullName, x.UserId, x.OpenedAt, x.Opening, x.ClosedAt, x.Counted, x.Expected, x.Note,
            Cash = db.Payments.Where(p => p.ShiftId == x.Id && p.VoidedAt == null).Sum(p => p.Amount),
            Methods = db.Payments.Where(p => p.UserId == x.UserId && p.At >= x.OpenedAt && (x.ClosedAt == null || p.At <= x.ClosedAt) && p.VoidedAt == null && p.Folio!.PropertyId == db.Prop).GroupBy(p => p.Method).Select(m => new { Method = m.Key, Amount = m.Sum(p => p.Amount), Count = m.Count() }).ToList()
        });
        s.MapGet("/", async (ResortDb db, Me me, int? page, int? size) => await View(db, db.Shifts.Where(x => me.Can("shift.all") || x.UserId == me.Id).OrderByDescending(x => x.Id)).Paged(page ?? 1, size));
        s.MapGet("/current", async (ResortDb db, Me me) => new { shift = await View(db, db.Shifts.Where(x => x.UserId == me.Id && x.ClosedAt == null)).FirstOrDefaultAsync() });
        s.MapPost("/open", (ShiftReq r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(r.Amount < 0, "Tiền đầu ca không được âm.");
            AppError.If(await ops.Db.Shifts.AnyAsync(x => x.UserId == ops.Me.Id && x.ClosedAt == null), "Bạn đang có ca mở.");
            ops.Db.Shifts.Add(new CashShift { Code = await ops.Number("CA"), UserId = ops.Me.Id!.Value, OpenedAt = Clock.UtcNow, Opening = r.Amount });
        }));
        s.MapPost("/close", (ShiftReq r, Ops ops) => ops.Run(async () =>
        {
            var x = await ops.Db.Shifts.FirstOrDefaultAsync(x => x.UserId == ops.Me.Id && x.ClosedAt == null) ?? throw new AppError("Bạn không có ca nào đang mở.");
            AppError.If(r.Amount < 0, "Tiền đếm được không được âm.");
            x.Expected = x.Opening + await ops.Db.Payments.Where(p => p.ShiftId == x.Id && p.VoidedAt == null).SumAsync(p => p.Amount);
            AppError.If(r.Amount != x.Expected && string.IsNullOrWhiteSpace(r.Note), $"Lệch {(r.Amount - x.Expected!.Value).Vnd()} so với sổ. Ghi lý do chênh lệch.");
            (x.Counted, x.ClosedAt, x.Note) = (r.Amount, Clock.UtcNow, r.Note.Cut(300));
            ops.Log("Đóng ca", $"{x.Code}: sổ {x.Expected.Value.Vnd()}, đếm {r.Amount.Vnd()}");
        }));

        // ---------- Đối tác, công nợ ----------
        api.MapGet("/partners", async (ResortDb db, PartnerKind? kind) => await db.Partners.Where(p => kind == null || p.Kind == kind).OrderBy(p => p.Kind).ThenBy(p => p.Name).Select(p => new
        {
            p.Id, p.Kind, p.Code, p.Name, p.TaxCode, p.Address, p.Phone, p.Email, p.CreditLimit, p.TermDays, p.IsActive,
            Debt = db.Payments.IgnoreQueryFilters().Where(x => x.PartnerId == p.Id && x.Method == PayMethod.CityLedger && x.VoidedAt == null).Sum(x => x.Amount) - db.PartnerReceipts.IgnoreQueryFilters().Where(x => x.PartnerId == p.Id && x.VoidedAt == null).Sum(x => x.Amount)
        }).ToListAsync());
        api.Editable<Partner>("/partners", "Đối tác", (p, o) => { p.Code = p.Code.Need("mã đối tác", 20).ToUpperInvariant(); p.Name.Need("tên đối tác"); AppError.If(p.CreditLimit < 0 || p.TermDays < 0, "Hạn mức và hạn trả không được âm."); return Task.CompletedTask; }, perm: "partner.edit");
        api.MapGet("/partners/{id:int}/ledger", async (int id, ResortDb db) =>
        {
            var bills = await db.Payments.IgnoreQueryFilters().Where(x => x.PartnerId == id && x.Method == PayMethod.CityLedger && x.VoidedAt == null).Select(x => new { x.Id, x.Date, x.Code, Text = x.Folio!.Code + ", " + x.Folio.Name, Property = x.Folio.Property!.Name, Debit = x.Amount, Credit = 0m }).ToListAsync();
            var paid = await db.PartnerReceipts.IgnoreQueryFilters().Where(x => x.PartnerId == id && x.VoidedAt == null).Select(x => new { x.Id, x.Date, Code = "", Text = "Thu nợ. " + x.Note, Property = x.Property!.Name, Debit = 0m, Credit = x.Amount }).ToListAsync();
            decimal left = 0;
            return bills.Concat(paid).OrderBy(x => x.Date).ThenByDescending(x => x.Debit).Select(x => new { x.Id, x.Date, x.Code, x.Text, x.Property, x.Debit, x.Credit, Balance = left += x.Debit - x.Credit }).ToList();
        }).Needs("partner.ledger");
        api.MapPost("/partners/{id:int}/receipts", (int id, ReceiptReq r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(r.Amount <= 0, "Số tiền phải lớn hơn 0.");
            AppError.If(r.Method is not (PayMethod.Transfer or PayMethod.Card), "Thu nợ qua chuyển khoản hoặc thẻ.");
            var debt = await ops.PartnerDebt(id);
            AppError.If(r.Amount > debt, $"Đối tác chỉ còn nợ {debt.Vnd()}.");
            ops.Db.PartnerReceipts.Add(new PartnerReceipt { PartnerId = id, Date = r.Date ?? await ops.Today(), Amount = r.Amount.Whole(), Method = r.Method, Note = r.Note.Cut(300), UserId = ops.Me.Id, At = Clock.UtcNow });
            ops.Log("Thu nợ đối tác", $"{(await ops.Db.Partners.FindAsync(id))?.Name}: {r.Amount.Vnd()}");
        })).Needs("partner.receipt");
    }
}
