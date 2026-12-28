using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

/// <summary>Khách đặt cọc hoặc trả hóa đơn phòng bằng ví PayHub: ghi thành phiếu thu loại ví điện tử.</summary>
public static class PayHubLink
{
    /// <summary>Số khách trả được lúc này: tiền cọc còn thiếu khi giữ chỗ, hoặc phần còn nợ của hóa đơn chính khi đang ở.</summary>
    public static decimal Due(Reservation r) => r.Status switch
    {
        ResStatus.Hold => Math.Max(0, r.DepositDue - r.Folios.Sum(f => f.Paid())),
        ResStatus.InHouse => Math.Max(0, r.Folios.Where(f => f.ClosedAt == null).OrderBy(f => f.Id).FirstOrDefault()?.Balance() ?? 0),
        _ => 0
    };
    public static async Task<object> Start(PayHubGate gate, Reservation r, string back)
    {
        var due = Due(r).Whole();
        AppError.If(due <= 0, "Đơn này không có khoản nào cần trả.");
        var left = r.HoldUntil is { } h ? (int)Math.Ceiling((h - Clock.UtcNow).TotalMinutes) : 60;
        AppError.If(left <= 0, "Đơn đã hết thời gian giữ chỗ.");
        return new { url = await gate.Start("RH" + r.Code, due, $"{(r.Status == ResStatus.Hold ? "Đặt cọc" : "Trả tiền phòng")} {r.Code}", $"/payhub/xong?ve={Uri.EscapeDataString(back)}", Math.Min(60, left)) };
    }
    /// <summary>Ghi nhận một khoản đã trả. Gọi nhiều lần chỉ lập một phiếu; không ghi được thì hoàn lại khách qua PayHub.</summary>
    public static async Task Take(IServiceScopeFactory scopes, PayHubGate gate, PayHubFact f)
    {
        if (!f.Paid || f.Refunded > 0) return;
        using var s = scopes.CreateScope();
        var ops = s.ServiceProvider.GetRequiredService<Ops>();
        var (mark, code) = ("PayHub " + f.Code, PayHubGate.Base(f.OrderRef));
        code = code.StartsWith("RH") ? code[2..] : code;
        var x = await ops.Db.Reservations.IgnoreQueryFilters().AsNoTracking().Where(r => r.Code == code).Select(r => new { r.Id, r.PropertyId }).FirstOrDefaultAsync();
        if (x is null) { await gate.GiveBack(f, "Không khớp đơn đặt phòng nào của ResortHub"); return; }
        ops.Db.Prop = x.PropertyId;
        try
        {
            await ops.Run(async () =>
            {
                var r = await ops.Load(x.Id);
                if (r.Folios.Any(y => y.Payments.Any(p => p.Ref == mark))) return;
                AppError.If(r.Status is ResStatus.Cancelled or ResStatus.NoShow or ResStatus.CheckedOut, "Đơn đặt phòng không còn nhận tiền");
                var hold = r.Status == ResStatus.Hold;
                AppError.If(r.Status == ResStatus.InHouse && f.Amount > Due(r), "Hóa đơn phòng đã được trả");
                await ops.Pay(await ops.MainFolio(r.Id), new PayReq(PayMethod.Wallet, f.Amount, mark, null, r.Status == ResStatus.InHouse ? PayKind.Payment : PayKind.Deposit));
                if (hold) ops.Confirm(r);
            });
        }
        catch (AppError e) { await gate.GiveBack(f, e.Message); }
    }
    public static void Map(WebApplication app)
    {
        // Tin PayHub gửi tới. Trả lỗi thì PayHub tự gửi lại.
        app.MapPost("/payhub/ipn", async (HttpContext c, PayHubGate gate, IServiceScopeFactory scopes) =>
        {
            if (await gate.Hear(c.Request) is not { } x) return Results.Json(new { message = "Chữ ký không đúng." }, statusCode: 401);
            if (x.Event == "paid") await Take(scopes, gate, x.Fact);
            return Results.Ok(new { ok = true });
        }).AllowAnonymous();
        // Khách quay về từ PayHub: hỏi lại PayHub rồi đưa về trang cần xem.
        app.MapGet("/payhub/xong", async (string? ve, string? orderRef, PayHubGate gate, IServiceScopeFactory scopes) =>
        {
            var note = "Chưa nhận được thanh toán. Nếu bạn đã trả, tiền sẽ được ghi nhận trong ít phút.";
            try { if (gate.On && orderRef is { Length: > 3 and < 80 } && await gate.Ask(orderRef) is { Paid: true } f) { await Take(scopes, gate, f); note = "Đã ghi nhận thanh toán. Bạn có thể đóng trang này và quay lại ứng dụng."; } }
            catch (AppError) { /* tin có chữ ký sẽ tới sau */ }
            if (ve is ['/', not ('/' or '\\'), ..] or "/") return Results.Redirect(ve);
            return Results.Content($"<!doctype html><html lang=\"vi\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>PayHub</title><p style=\"font:18px/1.6 sans-serif;max-width:30em;margin:18vh auto;padding:0 20px\">{note}</p></html>", "text/html; charset=utf-8");
        }).AllowAnonymous().RequireRateLimiting("public");
    }
}
