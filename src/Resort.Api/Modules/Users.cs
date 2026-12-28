using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

public record LoginReq(string UserName, string Password);
public record ChangePasswordReq(string Current, string New);
public record UserReq(string UserName, string FullName, Role Role, List<int>? PropertyIds, string? Phone = null, bool IsActive = true, List<int>? GroupIds = null, List<string>? Grants = null, List<string>? Denies = null);
/// <summary>Tài khoản vừa cấp; mật khẩu chỉ hiển thị một lần.</summary>
public record Credential(string UserName, string FullName, string Password);

public static class Users
{
    public static string Token(IConfiguration cfg, TimeSpan life, params Claim[] claims) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = "resort", Audience = "resort", Subject = new ClaimsIdentity(claims), Expires = DateTime.UtcNow.Add(life),
        SigningCredentials = new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg["Jwt:Key"]!)), SecurityAlgorithms.HmacSha256)
    });
    private static string TokenOf(User u, IConfiguration cfg) => Token(cfg, TimeSpan.FromHours(12), new("uid", u.Id.ToString()), new("role", u.Role.ToString()), new("stamp", u.Stamp.ToString()));
    private static object Profile(User u) => new { u.Id, u.UserName, u.FullName, u.Role, u.MustChangePassword };

    public static void Map(RouteGroupBuilder api)
    {
        api.MapPost("/auth/login", async (LoginReq r, ResortDb db, IConfiguration cfg, HttpContext http) =>
        {
            var name = (r.UserName ?? "").Trim().ToLowerInvariant();
            var u = await db.Users.FirstOrDefaultAsync(x => x.UserName == name);
            if (u is { LockedUntil: { } until } && until > DateTimeOffset.UtcNow) throw new AppError("Tài khoản tạm khóa do nhập sai nhiều lần. Thử lại sau 15 phút.", 429);
            if (u is null || !u.IsActive || !Passwords.Check(u, r.Password ?? ""))
            {
                if (u is not null && ++u.FailedLogins >= 5) (u.LockedUntil, u.FailedLogins) = (DateTimeOffset.UtcNow.AddMinutes(15), 0);
                await db.SaveChangesAsync();
                await AuditTrail.Login(db, http, u, name, false);
                throw new AppError("Sai tên đăng nhập hoặc mật khẩu.", 401);
            }
            (u.FailedLogins, u.LockedUntil) = (0, null);
            await AuditTrail.Login(db, http, u, name, true);
            await db.SaveChangesAsync();
            return new { token = TokenOf(u, cfg), user = Profile(u) };
        }).AllowAnonymous().RequireRateLimiting("public");
        api.MapGet("/auth/me", async (Me me, ResortDb db) => new
        {
            user = Profile(me.User), propertyId = db.Prop, today = Clock.Today, grants = me.User.Role == Role.Admin ? new List<string> { "*" } : me.Grants.Order().ToList(),
            properties = await db.Properties.Where(p => me.User.Role == Role.Admin || p.IsActive && me.User.PropertyIds.Contains(p.Id)).OrderBy(p => p.Id).Select(p => new { p.Id, p.Code, p.Name, p.Kind, p.City, p.BusinessDate, p.CheckIn, p.CheckOut, p.Address, p.Phone, p.LegalName, p.TaxCode, p.PurchaseLimit }).ToListAsync(),
            shift = await db.Shifts.Where(s => s.UserId == me.Id && s.ClosedAt == null).Select(s => new { s.Id, s.Code }).FirstOrDefaultAsync()
        });
        api.MapPost("/auth/change-password", async (ChangePasswordReq r, Me me, ResortDb db, IConfiguration cfg) =>
        {
            AppError.If(!Passwords.Check(me.User, r.Current ?? ""), "Mật khẩu hiện tại không đúng.");
            AppError.If(r.Current == r.New, "Mật khẩu mới phải khác mật khẩu cũ.");
            Passwords.Set(me.User, r.New ?? "");
            me.User.MustChangePassword = false;
            await db.SaveChangesAsync();
            return new { token = TokenOf(me.User, cfg) };
        });
        // Danh sách rút gọn để giao việc.
        api.MapGet("/staff", async (ResortDb db, Role[]? role) => await db.Users.Where(u => u.IsActive && u.PropertyIds.Contains(db.Prop) && (role == null || role.Length == 0 || role.Contains(u.Role))).OrderBy(u => u.FullName).Select(u => new { u.Id, u.FullName, u.Role }).ToListAsync());

        var g = api.MapGroup("/users").Needs("user.manage");
        g.MapGet("/", async (ResortDb db) => await db.Users.OrderBy(u => u.UserName).Select(u => new { u.Id, u.UserName, u.FullName, u.Phone, u.Role, u.PropertyIds, u.IsActive, u.GroupIds, u.Grants, u.Denies }).ToListAsync());
        g.MapPost("/", async (UserReq r, Ops ops) =>
        {
            var password = Passwords.Generate();
            var u = new User { UserName = r.UserName.Need("tên đăng nhập", 50).ToLowerInvariant(), FullName = r.FullName.Need("họ tên", 100), Phone = r.Phone.Cut(20), Role = r.Role, PropertyIds = r.PropertyIds ?? [], MustChangePassword = true };
            Passwords.Set(u, password);
            await ops.Run(async () =>
            {
                await Access.SetGroups(ops.Db, u, r, null);
                ops.Db.Users.Add(u); ops.Log("Tạo tài khoản", $"{u.UserName} ({u.Role})");
            });
            return new Credential(u.UserName, u.FullName, password);
        });
        g.MapPut("/{id:int}", (int id, UserReq r, Me me, Ops ops) => ops.Run(async () =>
        {
            var u = await ops.Db.Users.FindAsync(id) ?? throw AppError.NotFound("Người dùng");
            AppError.If(u.Id == me.Id && (!r.IsActive || r.Role != u.Role), "Không thể tự khóa hoặc tự đổi vai trò của mình.");
            ops.Log("Sửa tài khoản", $"{u.UserName}: {u.Role} → {r.Role}, {(r.IsActive ? "hoạt động" : "khóa")}");
            await Access.SetGroups(ops.Db, u, r, u.Role);
            (u.FullName, u.Phone, u.Role, u.PropertyIds, u.IsActive) = (r.FullName.Need("họ tên", 100), r.Phone.Cut(20), r.Role, r.PropertyIds ?? [], r.IsActive);
        }));
        g.MapPost("/{id:int}/reset-password", (int id, Ops ops) => ops.Run(async () =>
        {
            var u = await ops.Db.Users.FindAsync(id) ?? throw AppError.NotFound("Người dùng");
            var password = Passwords.Generate();
            Passwords.Set(u, password);
            u.MustChangePassword = true;
            ops.Log("Cấp lại mật khẩu", u.UserName);
            return new Credential(u.UserName, u.FullName, password);
        }));
    }
}
