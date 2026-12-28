using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Resort.Api.Data;

namespace Resort.Api.Core;

/// <summary>Lỗi nghiệp vụ, trả thẳng thông báo cho người dùng.</summary>
public class AppError(string message, int status = 400) : Exception(message)
{
    public int Status => status;
    public static AppError NotFound(string what = "Dữ liệu") => new($"{what} không tồn tại.", 404);
    public static AppError Forbidden() => new("Bạn không có quyền thực hiện thao tác này.", 403);
    public static void If(bool bad, string message) { if (bad) throw new AppError(message); }
}

public static class Clock
{
    private static readonly AsyncLocal<DateTimeOffset?> Frozen = new();
    /// <summary>Đặt giờ cho luồng hiện tại; chỉ dùng khi tạo dữ liệu mẫu và khi kiểm thử.</summary>
    public static void Freeze(DateTimeOffset? at) => Frozen.Value = at?.ToUniversalTime();
    public static DateTimeOffset UtcNow => Frozen.Value ?? DateTimeOffset.UtcNow;
    public static readonly TimeSpan Offset = TimeSpan.FromHours(7);
    public static DateTime Now => UtcNow.ToOffset(Offset).DateTime;
    public static DateOnly Today => DateOnly.FromDateTime(Now);
    public static DateTime Local(this DateTimeOffset t) => t.ToOffset(Offset).DateTime;
    public static DateTimeOffset At(this DateOnly d, TimeOnly t) => new(d.ToDateTime(t), Offset);
    public static DateTimeOffset Start(this DateOnly d) => d.At(TimeOnly.MinValue);
}

public static class Passwords
{
    private static readonly PasswordHasher<User> Hasher = new();
    public static string Generate() => RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyzABCDEFGHJKMNPQRSTUVWXYZ23456789", 10);
    public static void Set(User u, string password)
    {
        AppError.If(password.Length < 8, "Mật khẩu cần ít nhất 8 ký tự.");
        u.PasswordHash = Hasher.HashPassword(u, password);
        (u.Stamp, u.FailedLogins, u.LockedUntil) = (Guid.NewGuid(), 0, null);
    }
    public static bool Check(User u, string password) => Hasher.VerifyHashedPassword(u, u.PasswordHash, password) != PasswordVerificationResult.Failed;
    public static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}

/// <summary>Người đang gọi: nhân viên, hoặc khách đã đăng nhập vào một đơn đặt phòng.</summary>
public class Me
{
    public User User { get; set; } = new() { IsActive = false };
    public int? ReservationId { get; set; }
    public int? Id => User.Id == 0 ? null : User.Id;
    public string Name => User.Id == 0 ? (ReservationId is null ? "Hệ thống" : "Khách") : User.FullName;
    public bool Is(params Role[] roles) => User.Id != 0 && (User.Role == Role.Admin || roles.Contains(User.Role));
    /// <summary>Quyền thực tế theo nhóm quyền, nạp ở mỗi yêu cầu.</summary>
    public HashSet<string> Grants { get; set; } = [];
    /// <summary>Có quyền theo khóa trong danh mục Perms; Quản trị chuỗi luôn có.</summary>
    public bool Can(string key) => User.Id != 0 && (User.Role == Role.Admin || Grants.Contains(key));
    public void Must(string key, string? message = null) { if (!Can(key)) throw new AppError(message ?? $"Bạn chưa được cấp quyền: {Perms.NameOf(key)}.", 403); }
    /// <summary>Các dòng nhật ký nghiệp vụ đã ghi trong yêu cầu này; bộ lọc nhật ký bổ sung phân hệ, địa chỉ cho chúng.</summary>
    public List<AuditLog> Logged { get; } = [];
}

/// <summary>Đếm số lần nhập sai theo khóa, giữ trong bộ nhớ.</summary>
public static class Attempts
{
    private static readonly ConcurrentDictionary<string, (int N, DateTimeOffset Until)> Map = new();
    public static void Check(string key) => AppError.If(Map.TryGetValue(key, out var v) && v.N >= 8 && v.Until > DateTimeOffset.UtcNow, "Nhập sai nhiều lần. Thử lại sau 15 phút.");
    public static void Fail(string key)
    {
        if (Map.Count > 10_000) foreach (var k in Map.Where(x => x.Value.Until < DateTimeOffset.UtcNow).Select(x => x.Key)) Map.TryRemove(k, out _);
        Map.AddOrUpdate(key, (1, DateTimeOffset.UtcNow.AddMinutes(15)), (_, v) => (v.Until < DateTimeOffset.UtcNow ? 1 : v.N + 1, DateTimeOffset.UtcNow.AddMinutes(15)));
    }
    public static void Clear(string key) => Map.TryRemove(key, out _);
}

public static class Errors
{
    public static async Task Handle(HttpContext http, RequestDelegate next)
    {
        try { await next(http); }
        catch (Exception ex) when (!http.Response.HasStarted && Map(ex) is { } e)
        {
            http.Response.StatusCode = e.Status;
            await http.Response.WriteAsJsonAsync(new { message = http.Request.Headers["X-Lang"] == "en" ? English.Of(e.Message) : e.Message });
        }
    }
    private static (int Status, string Message)? Map(Exception ex)
    {
        if (ex is AppError a) return (a.Status, a.Message);
        if (ex is BadHttpRequestException b) return (b.StatusCode, b.StatusCode == 413 ? "Tệp quá lớn." : "Dữ liệu gửi lên không hợp lệ.");
        for (Exception? e = ex; e is not null; e = e.InnerException)
            if (e is PostgresException pg)
                switch (pg.SqlState)
                {
                    case PostgresErrorCodes.UniqueViolation: return (409, "Dữ liệu bị trùng với bản ghi đã có.");
                    case PostgresErrorCodes.ExclusionViolation:
                        return (409, pg.ConstraintName switch { "EX_Stay_Room" => "Phòng đã có khách khác trong khoảng ngày này.", "EX_Event_Venue" => "Sảnh đã được giữ trong khoảng giờ này.", _ => "Khung giờ vừa có người đặt, chọn giờ khác." });
                    case PostgresErrorCodes.ForeignKeyViolation: return (409, "Dữ liệu liên quan không tồn tại hoặc đang được sử dụng.");
                    case PostgresErrorCodes.StringDataRightTruncation: return (400, "Nội dung nhập quá dài.");
                    case PostgresErrorCodes.NumericValueOutOfRange: return (400, "Số nhập quá lớn.");
                    case PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected: return (409, "Có người vừa thao tác cùng lúc, vui lòng thử lại.");
                }
        return null;
    }
}

/// <summary>Bản tiếng Anh của các thông báo khách có thể gặp trên website và app.</summary>
public static class English
{
    private static readonly Dictionary<string, string> Map = new()
    {
        ["Ngày đi phải sau ngày đến."] = "Check-out must be after check-in.", ["Ngày đến đã qua."] = "The check-in date has passed.", ["Chọn ít nhất một phòng."] = "Choose at least one room.",
        ["Số điện thoại không hợp lệ."] = "The phone number is not valid.", ["Email không hợp lệ."] = "The email address is not valid.", ["Chưa nhập họ tên."] = "Enter your full name.", ["Mã khuyến mại không dùng được cho đơn này."] = "This promo code cannot be used for this booking.",
        ["Không tìm thấy đơn với mã và số điện thoại này."] = "No booking matches this code and phone number.", ["Nhập sai nhiều lần. Thử lại sau 15 phút."] = "Too many attempts. Try again in 15 minutes.",
        ["Khung giờ vừa có người đặt, chọn giờ khác."] = "That time was just taken. Choose another time.", ["Khung giờ này không còn chỗ."] = "That time is fully booked.", ["Giờ này đã qua."] = "That time has passed.",
        ["Chỉ gọi món khi đang ở."] = "You can order once you have checked in.", ["Đơn này không còn hủy được."] = "This booking can no longer be cancelled.", ["Phiên đăng nhập đã hết hạn."] = "Your session has expired.",
        ["Có người vừa thao tác cùng lúc, vui lòng thử lại."] = "Someone made a change at the same moment. Please try again.", ["Dữ liệu gửi lên không hợp lệ."] = "The submitted data is not valid.",
    };
    public static string Of(string s) => Map.TryGetValue(s, out var e) ? e : s.StartsWith("Hết phòng") || s.Contains("chỉ còn") ? "Not enough rooms left for these dates." : s.StartsWith("Món") ? "One of the dishes is not available." : s;
}

public static class Ext
{
    /// <summary>Cần quyền theo khóa trong danh mục Perms; kiểm ở bộ lọc chung của /api. Admin luôn được phép.</summary>
    public static TBuilder Needs<TBuilder>(this TBuilder b, string key) where TBuilder : IEndpointConventionBuilder
    {
        if (!Perms.ByKey.ContainsKey(key)) throw new InvalidOperationException($"Khóa quyền chưa khai báo: {key}");
        return b.WithMetadata(new NeedAttribute(key));
    }
    public static string Cut(this string? s, int max) => (s ??= "").Trim() is var t && t.Length > max ? t[..max] : t;
    public static string Need(this string? s, string field, int max = 200)
    {
        s = s?.Trim() ?? "";
        AppError.If(s.Length == 0, $"Chưa nhập {field}.");
        AppError.If(s.Length > max, $"{field} quá dài (tối đa {max} ký tự).");
        return s;
    }
    public static string Phone(this string? s, bool required = true)
    {
        var d = new string((s ?? "").Where(char.IsAsciiDigit).ToArray());
        if (d.StartsWith("84") && d.Length is 11) d = "0" + d[2..];
        AppError.If(required ? d.Length is < 8 or > 15 : d.Length is > 0 and (< 8 or > 15), "Số điện thoại không hợp lệ.");
        return d;
    }
    public static string Mail(this string? s) { s = s.Cut(200); AppError.If(s != "" && !System.Net.Mail.MailAddress.TryCreate(s, out _), "Email không hợp lệ."); return s; }
    public static string Vnd(this decimal v) => v.ToString("#,0") + " đ";
    public static decimal Whole(this decimal v) => Math.Round(v, 0, MidpointRounding.AwayFromZero);
    public static decimal Thousand(this decimal v) => Math.Round(v / 1000, 0, MidpointRounding.AwayFromZero) * 1000;
    public static IEnumerable<DateOnly> To(this DateOnly from, DateOnly until) { for (var d = from; d < until; d = d.AddDays(1)) yield return d; }
}
