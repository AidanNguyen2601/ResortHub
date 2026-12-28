using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Resort.Api.Data;

namespace Resort.Api.Core;

/// <summary>
/// Cửa duy nhất ghi nghiệp vụ. Mọi thao tác của một cơ sở chạy lần lượt dưới một khóa, trong một giao dịch:
/// lỗi giữa chừng thì không ghi gì.
/// </summary>
public partial class Ops(ResortDb db, Me me)
{
    public ResortDb Db => db;
    public Me Me => me;
    private Property? _property;
    private List<TaxRate>? _tax;

    public async Task<T> Run<T>(Func<Task<T>> action)
    {
        if (db.Database.CurrentTransaction is not null) { var inner = await action(); await db.SaveChangesAsync(); return inner; }
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(88, {db.Prop})");
        _property = null; // đọc lại ngày kinh doanh sau khi giữ khóa
        var result = await action();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return result;
    }
    public Task Run(Func<Task> action) => Run(async () => { await action(); return 0; });

    public async Task<Property> Property()
    {
        if (_property is not null) return _property;
        _property = await db.Properties.FirstOrDefaultAsync(p => p.Id == db.Prop) ?? throw AppError.NotFound("Cơ sở");
        await db.Entry(_property).ReloadAsync();
        return _property;
    }
    public async Task<DateOnly> Today() => (await Property()).BusinessDate;

    public void Log(string action, string detail) => me.Logged.Add(db.Audit.Add(new AuditLog { UserId = me.Id, At = Clock.UtcNow, Action = action, Detail = detail.Cut(1000) }).Entity);

    /// <summary>Số liền mạch theo cơ sở và năm. Chỉ gọi bên trong Run.</summary>
    public async Task<string> Number(string prefix)
    {
        var key = $"{prefix}-{(await Property()).Code}{Clock.Today:yy}";
        var s = db.Sequences.Local.FirstOrDefault(x => x.Key == key) ?? await db.Sequences.FindAsync(key) ?? db.Sequences.Add(new Sequence { Key = key }).Entity;
        return $"{key}-{++s.Value:00000}";
    }
    /// <summary>Mã đọc được qua điện thoại, không có ký tự dễ nhầm.</summary>
    public static string Code(int length = 6) => RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", length);

    public async Task<decimal> TaxPercent(TaxKind kind, DateOnly on)
    {
        _tax ??= await db.TaxRates.AsNoTracking().ToListAsync();
        return _tax.Where(t => t.Kind == kind && t.From <= on).OrderByDescending(t => t.From).FirstOrDefault()?.Percent ?? 10;
    }
    private Dictionary<string, string>? _settings;
    public async Task<decimal> Setting(string key, decimal otherwise)
    {
        _settings ??= await db.Settings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value);
        return _settings.TryGetValue(key, out var v) && decimal.TryParse(v, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : otherwise;
    }
}
