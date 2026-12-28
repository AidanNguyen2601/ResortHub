using Microsoft.EntityFrameworkCore;
using Resort.Api.Data;

namespace Resort.Api.Core;

public record PayReq(PayMethod Method, decimal Amount, string? Ref = null, int? PartnerId = null, PayKind Kind = PayKind.Payment);
/// <summary>Trả ngay hoặc ghi vào phòng đang ở.</summary>
public record SettleReq(int? StayId = null, PayMethod? Method = null, string? Ref = null, int? PartnerId = null);

public static class Money
{
    public static decimal Charged(this Folio f) => f.Lines.Where(l => l.VoidedAt == null).Sum(l => l.Amount);
    public static decimal Paid(this Folio f) => f.Payments.Where(p => p.VoidedAt == null).Sum(p => p.Amount);
    public static decimal Balance(this Folio f) => f.Charged() - f.Paid();
    /// <summary>Tách giá đã gồm thuế thành giá trước phí, phí phục vụ, thuế; ba phần cộng lại đúng bằng giá.</summary>
    public static (decimal Net, decimal Service, decimal Tax) Split(decimal amount, decimal service, decimal tax)
    {
        var before = (amount / (1 + tax / 100)).Whole();
        var net = (before / (1 + service / 100)).Whole();
        return (net, before - net, amount - before);
    }
}

public partial class Ops
{
    public async Task<Folio> LoadFolio(int id) => await db.Folios.Include(f => f.Lines).Include(f => f.Payments).AsSplitQuery().FirstOrDefaultAsync(f => f.Id == id) ?? throw AppError.NotFound("Hóa đơn");

    public async Task<Folio> NewFolio(FolioKind kind, string name) => db.Folios.Add(new Folio { Code = await Number("HD"), Kind = kind, Name = name, OpenedAt = Clock.UtcNow }).Entity;

    public async Task<FolioLine> Charge(Folio f, LineKind kind, string text, decimal amount, decimal qty = 1, TaxKind tax = TaxKind.Standard, Action<FolioLine>? link = null)
    {
        AppError.If(f.ClosedAt is not null, "Hóa đơn đã đóng.");
        var p = await Property();
        var plain = kind is LineKind.Fee or LineKind.Damage; // phạt, bồi thường không chịu phí phục vụ và thuế
        var line = new FolioLine { Date = p.BusinessDate, At = Clock.UtcNow, Kind = kind, Text = text.Cut(300), Qty = qty, Amount = amount.Whole(), ServicePercent = plain ? 0 : p.ServicePercent, TaxPercent = plain ? 0 : await TaxPercent(tax, p.BusinessDate), UserId = me.Id };
        link?.Invoke(line);
        f.Lines.Add(line);
        return line;
    }

    public async Task<FolioLine> Discount(int folioId, LineKind against, decimal amount, string reason)
    {
        AppError.If(!me.Can("billing.discount"), "Chỉ quản lý được giảm trừ trên hóa đơn.");
        AppError.If(amount <= 0, "Số tiền giảm phải lớn hơn 0.");
        AppError.If(against == LineKind.Discount, "Chọn bộ phận được giảm.");
        var f = await LoadFolio(folioId);
        var sum = f.Lines.Where(l => l.VoidedAt == null && (l.Kind == against || l.Against == against)).Sum(l => l.Amount);
        AppError.If(amount > sum, $"Chỉ giảm được tối đa {sum.Vnd()} cho phần này.");
        reason = reason.Need("lý do giảm");
        var like = f.Lines.First(l => l.VoidedAt == null && l.Kind == against);
        var line = await Charge(f, LineKind.Discount, "Giảm trừ: " + reason, -amount, link: l => (l.Against, l.StayId) = (against, like.StayId));
        (line.ServicePercent, line.TaxPercent) = (like.ServicePercent, like.TaxPercent);
        Log("Giảm trừ hóa đơn", $"{f.Code}: {amount.Vnd()}, {reason}");
        return line;
    }

    public async Task VoidLine(int id, string reason)
    {
        var l = await db.FolioLines.Include(x => x.Folio).FirstOrDefaultAsync(x => x.Id == id && x.Folio!.PropertyId == db.Prop) ?? throw AppError.NotFound("Dòng hóa đơn");
        AppError.If(l.VoidedAt is not null, "Dòng này đã hủy.");
        AppError.If(l.Folio!.ClosedAt is not null, "Hóa đơn đã đóng.");
        AppError.If(l.Date != await Today() && !me.Can("billing.voidClosed"), "Dòng của ngày đã chốt chỉ quản lý hủy được.");
        AppError.If(l.Night is not null && !me.Can("billing.voidClosed"), "Tiền phòng chỉ quản lý hủy được.");
        (l.VoidedAt, l.VoidReason, l.VoidedBy) = (Clock.UtcNow, reason.Need("lý do hủy"), me.Name);
        Log("Hủy dòng hóa đơn", $"{l.Folio.Code}: {l.Text}, {l.Amount.Vnd()}. {reason}");
    }

    /// <summary>Tách hóa đơn: chuyển các dòng sang hóa đơn khác của cùng đơn, hoặc hóa đơn mới.</summary>
    public async Task<Folio> MoveLines(int fromId, int[] lineIds, int? toId, string? name)
    {
        var from = await LoadFolio(fromId);
        AppError.If(from.ReservationId is null, "Chỉ tách được hóa đơn của đơn đặt phòng.");
        var lines = from.Lines.Where(l => lineIds.Contains(l.Id) && l.VoidedAt == null).ToList();
        AppError.If(lines.Count == 0, "Chọn dòng cần chuyển.");
        Folio to;
        if (toId is { } t) { to = await LoadFolio(t); AppError.If(to.ReservationId != from.ReservationId, "Hai hóa đơn không cùng đơn đặt phòng."); }
        else { to = await NewFolio(FolioKind.Reservation, name.Need("tên hóa đơn mới")); to.ReservationId = from.ReservationId; }
        AppError.If(from.ClosedAt is not null || to.ClosedAt is not null, "Hóa đơn đã đóng.");
        foreach (var l in lines) l.Folio = to;
        Log("Chuyển dòng hóa đơn", $"{lines.Count} dòng từ {from.Code} sang {to.Code}");
        return to;
    }

    public async Task<decimal> PartnerDebt(int partnerId) =>
        await db.Payments.IgnoreQueryFilters().Where(p => p.PartnerId == partnerId && p.Method == PayMethod.CityLedger && p.VoidedAt == null).SumAsync(p => p.Amount)
        - await db.PartnerReceipts.IgnoreQueryFilters().Where(r => r.PartnerId == partnerId && r.VoidedAt == null).SumAsync(r => r.Amount);

    /// <summary>Ghi một khoản thu hoặc hoàn. Tiền mặt phải có ca đang mở.</summary>
    public async Task<Payment> Pay(Folio f, PayReq r)
    {
        AppError.If(f.ClosedAt is not null, "Hóa đơn đã đóng.");
        var amount = r.Amount.Whole();
        AppError.If(amount <= 0, "Số tiền phải lớn hơn 0.");
        var refund = r.Kind == PayKind.Refund;
        if (refund)
        {
            AppError.If(r.Method is PayMethod.CityLedger or PayMethod.Points, "Chọn cách hoàn bằng tiền mặt, chuyển khoản, thẻ hoặc ví.");
            AppError.If(amount > -f.Balance() , $"Chỉ hoàn được phần khách trả dư: {Math.Max(0, -f.Balance()).Vnd()}.");
        }
        var p = new Payment { Code = await Number(refund ? "PC" : "PT"), Date = await Today(), At = Clock.UtcNow, Kind = r.Kind, Method = r.Method, Amount = refund ? -amount : amount, Ref = r.Ref.Cut(100), UserId = me.Id };
        switch (r.Method)
        {
            case PayMethod.Cash:
                p.ShiftId = (await db.Shifts.FirstOrDefaultAsync(s => s.UserId == me.Id && s.ClosedAt == null))?.Id ?? throw new AppError("Bạn chưa mở ca. Mở ca trước khi thu, chi tiền mặt.");
                break;
            case PayMethod.CityLedger:
                var partner = await db.Partners.FindAsync(r.PartnerId ?? 0) ?? throw new AppError("Chọn công ty hoặc đại lý ghi nợ.");
                AppError.If(partner.Kind == PartnerKind.Supplier || !partner.IsActive, "Đối tác này không được ghi nợ.");
                AppError.If(amount > f.Balance(), "Số ghi nợ lớn hơn số còn phải thu.");
                var debt = await PartnerDebt(partner.Id);
                AppError.If(debt + amount > partner.CreditLimit, $"Vượt hạn mức công nợ của {partner.Name}: đang nợ {debt.Vnd()}, hạn mức {partner.CreditLimit.Vnd()}.");
                p.PartnerId = partner.Id;
                break;
            case PayMethod.Points:
                var guest = await db.Reservations.Where(x => x.Id == f.ReservationId).Select(x => x.Guest).FirstOrDefaultAsync() ?? throw new AppError("Chỉ dùng điểm cho hóa đơn lưu trú.");
                var value = await Setting("PointValue", 1000);
                var need = (int)Math.Ceiling(amount / value);
                AppError.If(amount > f.Balance(), "Số tiền trả bằng điểm lớn hơn số còn phải thu.");
                AppError.If(guest.Points < need, $"Khách chỉ có {guest.Points} điểm, đổi được {(guest.Points * value).Vnd()}.");
                guest.Points -= need;
                p.Ref = $"{need} điểm";
                break;
        }
        f.Payments.Add(p);
        return p;
    }

    public async Task VoidPayment(int id, string reason)
    {
        AppError.If(!me.Can("billing.voidPay"), "Chỉ quản lý được hủy phiếu thu, chi.");
        var p = await db.Payments.Include(x => x.Folio).FirstOrDefaultAsync(x => x.Id == id && x.Folio!.PropertyId == db.Prop) ?? throw AppError.NotFound("Phiếu");
        AppError.If(p.VoidedAt is not null, "Phiếu này đã hủy.");
        AppError.If(p.Folio!.ClosedAt is not null, "Hóa đơn đã đóng.");
        AppError.If(p.ShiftId is { } s && await db.Shifts.AnyAsync(x => x.Id == s && x.ClosedAt != null), "Ca thu tiền đã đóng. Lập phiếu hoàn tiền thay vì hủy.");
        if (p.Method == PayMethod.Points && await db.Reservations.Where(x => x.Id == p.Folio.ReservationId).Select(x => x.Guest).FirstOrDefaultAsync() is { } g) g.Points += (int)Math.Ceiling(p.Amount / await Setting("PointValue", 1000));
        (p.VoidedAt, p.VoidReason, p.VoidedBy) = (Clock.UtcNow, reason.Need("lý do hủy"), me.Name);
        Log("Hủy phiếu thu chi", $"{p.Code}: {p.Amount.Vnd()}. {reason}");
    }

    /// <summary>Đưa các dòng vào phòng đang ở, hoặc lập hóa đơn riêng và thu tiền ngay.</summary>
    public async Task<Folio> Settle(SettleReq r, FolioKind kind, string name, Func<Folio, int?, Task> addLines)
    {
        if (r.StayId is { } stayId)
        {
            var stay = await db.Stays.Include(s => s.Reservation).FirstOrDefaultAsync(s => s.Id == stayId) ?? throw AppError.NotFound("Phòng");
            AppError.If(stay.Status != StayStatus.InHouse, "Khách không còn ở, không ghi vào phòng được.");
            var folio = await MainFolio(stay.ReservationId);
            await addLines(folio, stay.Id);
            return folio;
        }
        AppError.If(r.Method is null, "Chọn hình thức thanh toán.");
        var f = await NewFolio(kind, name);
        await addLines(f, null);
        if (f.Balance() > 0) await Pay(f, new(r.Method!.Value, f.Balance(), r.Ref, r.PartnerId));
        f.ClosedAt = Clock.UtcNow;
        return f;
    }

    /// <summary>Hóa đơn nhận chi phí của đơn đặt phòng: hóa đơn mở đầu tiên.</summary>
    public async Task<Folio> MainFolio(int reservationId)
    {
        var id = await db.Folios.Where(f => f.ReservationId == reservationId && f.ClosedAt == null).OrderBy(f => f.Id).Select(f => (int?)f.Id).FirstOrDefaultAsync();
        if (id is { } i) return await LoadFolio(i);
        var fresh = await NewFolio(FolioKind.Reservation, "Hóa đơn bổ sung");
        fresh.ReservationId = reservationId;
        return fresh;
    }
}
