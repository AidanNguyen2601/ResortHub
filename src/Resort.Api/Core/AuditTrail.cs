using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Routing;
using Resort.Api.Data;

namespace Resort.Api.Core;

/// <summary>
/// Nhật ký thao tác tự động: mọi yêu cầu ghi (POST, PUT, DELETE) thành công đều có một dòng, kèm phân hệ, loại thao tác,
/// đường dẫn, địa chỉ máy, dữ liệu gửi lên đã che mật khẩu. Nghiệp vụ đã tự ghi nhật ký thì chỉ bổ sung các cột đó.
/// </summary>
public static class AuditTrail
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles };

    public static string Ip(HttpContext http) => (http.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim() ?? http.Connection.RemoteIpAddress?.ToString() ?? "").Cut(60);

    public static string KindOf(HttpContext http)
    {
        var template = (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? http.Request.Path.Value ?? "";
        return http.Request.Method switch { "PUT" or "PATCH" => "Sửa", "DELETE" => "Xóa", _ => template.Contains('{') ? "Thao tác" : "Thêm" };
    }

    /// <summary>Dữ liệu gửi lên: tham số đường dẫn và nội dung, bỏ các dịch vụ, che trường mật khẩu, khóa.</summary>
    public static string Detail(HttpContext http, IList<object?> args)
    {
        var parts = new List<string> { http.Request.Path + http.Request.QueryString };
        foreach (var a in args)
        {
            if (a is null || a is Ops or ResortDb or Me or IConfiguration or HttpContext or IFormFile or CancellationToken || a.GetType().Namespace?.StartsWith("Microsoft") == true) continue;
            if (a is string or int or decimal or bool or DateOnly or Enum or Guid) continue; // đã có trong đường dẫn
            try
            {
                var node = JsonSerializer.SerializeToNode(a, a.GetType(), Json);
                Mask(node);
                parts.Add(node?.ToJsonString() ?? "");
            }
            catch (Exception) { /* dữ liệu không chuyển được thành JSON: bỏ qua */ }
        }
        return string.Join(" ", parts).Cut(1000);
    }
    private static void Mask(JsonNode? n)
    {
        if (n is JsonObject o) foreach (var (k, v) in o.ToList()) { if (k.Contains("password", StringComparison.OrdinalIgnoreCase) || k.Contains("secret", StringComparison.OrdinalIgnoreCase) || k is "current" or "new") o[k] = "***"; else Mask(v); }
        else if (n is JsonArray arr) foreach (var v in arr) Mask(v);
    }

    public static async Task Write(ResortDb db, Me me, HttpContext http, IReadOnlyList<NeedAttribute> needs, IList<object?> args)
    {
        var key = needs.LastOrDefault()?.Key;
        var module = key?.Split('.')[0] ?? (http.Request.Path.Value ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries).Skip(1).FirstOrDefault() ?? "";
        var (kind, ip, path) = (KindOf(http), Ip(http), (http.Request.Path.Value ?? "").Cut(200));
        if (me.Logged.Count > 0)
            foreach (var l in me.Logged) (l.Module, l.Kind, l.Path, l.Ip) = (module.Cut(40), kind, path, ip);
        else
            db.Audit.Add(new AuditLog { UserId = me.Id, At = Clock.UtcNow, Module = module.Cut(40), Kind = kind, Path = path, Ip = ip, Action = (key is null ? $"{kind} {module}" : Perms.NameOf(key)).Cut(300), Detail = Detail(http, args) });
        await db.SaveChangesAsync();
    }

    public static async Task Denied(ResortDb db, Me me, HttpContext http, string key)
    {
        db.ChangeTracker.Clear();
        db.Audit.Add(new AuditLog { UserId = me.Id, At = Clock.UtcNow, Module = key.Split('.')[0], Kind = "Từ chối", Path = (http.Request.Method + " " + http.Request.Path).Cut(200), Ip = Ip(http), Action = $"Bị từ chối: {Perms.NameOf(key)}".Cut(300), Detail = "" });
        await db.SaveChangesAsync();
    }

    /// <summary>Đăng nhập không gắn với cơ sở đang làm: ghi vào cơ sở đầu tiên người dùng được vào.</summary>
    public static async Task Login(ResortDb db, HttpContext http, User? u, string name, bool ok)
    {
        var prop = u is null ? 0 : u.Role == Role.Admin ? db.Properties.OrderBy(p => p.Id).Select(p => p.Id).FirstOrDefault() : u.PropertyIds.FirstOrDefault();
        if (prop == 0) return;
        db.Audit.Add(new AuditLog { PropertyId = prop, UserId = u?.Id, At = Clock.UtcNow, Module = "auth", Kind = ok ? "Đăng nhập" : "Từ chối", Path = "/api/auth/login", Ip = Ip(http), Action = ok ? "Đăng nhập" : "Đăng nhập sai mật khẩu", Detail = name.Cut(100) });
        await db.SaveChangesAsync();
    }
}
