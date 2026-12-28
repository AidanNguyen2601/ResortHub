using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

public record PermGroupReq(string Name, string? Description, List<string>? Grants, bool IsActive = true);
public record PrefReq(string Value);

/// <summary>Phân quyền theo nhóm quyền, người dùng, tính năng; vùng dữ liệu theo cơ sở. Thiết lập riêng của người dùng.</summary>
public static class Access
{
    private static List<string> Valid(IEnumerable<string>? keys) => (keys ?? []).Where(Perms.ByKey.ContainsKey).Distinct().Order().ToList();

    /// <summary>Gán nhóm cho tài khoản. Không gửi nhóm: tài khoản mới nhận nhóm của vai trò; đổi vai trò thì đổi theo nếu đang dùng đúng nhóm của vai trò cũ.</summary>
    public static async Task SetGroups(ResortDb db, User u, UserReq r, Role? old)
    {
        if (r.GroupIds is not null)
        {
            var ids = r.GroupIds.Distinct().ToList();
            AppError.If(await db.PermGroups.CountAsync(g => ids.Contains(g.Id)) != ids.Count, "Nhóm quyền không tồn tại.");
            u.GroupIds = ids;
        }
        else if (old is null) u.GroupIds = await Perms.GroupOf(db, r.Role) is { } g ? [g] : [];
        else if (old != r.Role && await Perms.GroupOf(db, old.Value) is { } was && u.GroupIds.SequenceEqual([was])) u.GroupIds = await Perms.GroupOf(db, r.Role) is { } now ? [now] : [];
        if (r.Grants is not null) u.Grants = Valid(r.Grants);
        if (r.Denies is not null) u.Denies = Valid(r.Denies);
    }

    public static void Map(RouteGroupBuilder api)
    {
        // Danh mục quyền: ai đăng nhập cũng xem được để giao diện biết tên quyền.
        api.MapGet("/perms/catalog", () => new
        {
            features = Perms.Features.Select(f => new { f.Key, f.Group, f.Name, actions = f.Actions.Select(a => new { a.Key, a.Name, roles = a.Roles }) }),
            roles = Perms.RoleNames.Select(x => new { key = x.Key, name = x.Value })
        });

        var g = api.MapGroup("/perm-groups").Needs("perm.manage");
        g.MapGet("/", async (ResortDb db) =>
        {
            var users = await db.Users.Select(u => new { u.Id, u.GroupIds }).ToListAsync();
            return (await db.PermGroups.OrderBy(x => x.Role == null).ThenBy(x => x.Role).ThenBy(x => x.Name).ToListAsync())
                .Select(x => new { x.Id, x.Name, x.Description, x.Role, x.Grants, x.IsActive, members = users.Count(u => u.GroupIds.Contains(x.Id)) });
        });
        g.MapPost("/", (PermGroupReq r, Ops ops) => ops.Run(async () =>
        {
            var x = ops.Db.PermGroups.Add(new PermGroup { Name = r.Name.Need("tên nhóm", 100), Description = r.Description.Cut(500), Grants = Valid(r.Grants), IsActive = r.IsActive }).Entity;
            ops.Log("Thêm nhóm quyền", $"{x.Name}: {x.Grants.Count} quyền");
            await ops.Db.SaveChangesAsync();
            return new { x.Id };
        }));
        g.MapPut("/{id:int}", (int id, PermGroupReq r, Ops ops) => ops.Run(async () =>
        {
            var x = await ops.Db.PermGroups.FindAsync(id) ?? throw AppError.NotFound("Nhóm quyền");
            var next = Valid(r.Grants);
            var (add, drop) = (next.Except(x.Grants).ToList(), x.Grants.Except(next).ToList());
            (x.Name, x.Description, x.Grants, x.IsActive) = (r.Name.Need("tên nhóm", 100), r.Description.Cut(500), next, r.IsActive);
            ops.Log("Sửa nhóm quyền", $"{x.Name}. Thêm: {string.Join(", ", add)}. Bỏ: {string.Join(", ", drop)}");
        }));
        g.MapPost("/{id:int}/reset", (int id, Ops ops) => ops.Run(async () =>
        {
            var x = await ops.Db.PermGroups.FindAsync(id) ?? throw AppError.NotFound("Nhóm quyền");
            AppError.If(x.Role is null, "Chỉ nhóm hệ thống có quyền mặc định để khôi phục.");
            x.Grants = [.. Perms.DefaultFor(x.Role!.Value).Order()];
            ops.Log("Khôi phục nhóm quyền", x.Name);
        }));
        g.MapPost("/{id:int}/copy", (int id, Ops ops) => ops.Run(async () =>
        {
            var x = await ops.Db.PermGroups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == id) ?? throw AppError.NotFound("Nhóm quyền");
            var name = $"{x.Name} (bản sao)";
            for (var n = 2; await ops.Db.PermGroups.AnyAsync(g => g.Name == name); n++) name = $"{x.Name} (bản sao {n})";
            var c = ops.Db.PermGroups.Add(new PermGroup { Name = name, Description = x.Description, Grants = x.Grants }).Entity;
            ops.Log("Sao chép nhóm quyền", $"{x.Name} → {name}");
            await ops.Db.SaveChangesAsync();
            return new { c.Id };
        }));
        g.MapDelete("/{id:int}", (int id, Ops ops) => ops.Run(async () =>
        {
            var x = await ops.Db.PermGroups.FindAsync(id) ?? throw AppError.NotFound("Nhóm quyền");
            AppError.If(x.Role is not null, "Nhóm hệ thống không xóa được, có thể tắt hoặc bỏ bớt quyền.");
            AppError.If(await ops.Db.Users.AnyAsync(u => u.GroupIds.Contains(id)), "Nhóm còn người dùng. Chuyển họ sang nhóm khác trước khi xóa.");
            ops.Db.PermGroups.Remove(x);
            ops.Log("Xóa nhóm quyền", x.Name);
        }));

        // Kiểm tra quyền thực tế của từng người: nhóm, quyền riêng, quyền bị cấm, vùng dữ liệu.
        api.MapGet("/perms/users", async (ResortDb db) =>
        {
            var props = await db.Properties.ToDictionaryAsync(p => p.Id, p => p.Name);
            var groups = await db.PermGroups.ToDictionaryAsync(x => x.Id, x => x.Name);
            var list = new List<object>();
            foreach (var u in await db.Users.OrderBy(u => u.UserName).ToListAsync())
                list.Add(new
                {
                    u.Id, u.UserName, u.FullName, u.Role, u.IsActive, u.GroupIds, u.Grants, u.Denies,
                    groups = u.Role == Role.Admin ? new List<string> { "Mọi quyền" } : u.GroupIds.Select(i => groups.GetValueOrDefault(i, "?")).ToList(),
                    scope = u.Role == Role.Admin ? new List<string> { "Mọi cơ sở" } : u.PropertyIds.Select(i => props.GetValueOrDefault(i, "?")).ToList(),
                    effective = (await Perms.Of(db, u)).Order().ToList()
                });
            return list;
        }).Needs("perm.manage");

        // ---------- Thiết lập riêng ----------
        api.MapGet("/me/prefs", async (ResortDb db, Me me) => new
        {
            mine = await db.Prefs.Where(p => p.UserId == me.Id).ToDictionaryAsync(p => p.Key, p => p.Value),
            defaults = await db.Prefs.Where(p => p.UserId == 0).ToDictionaryAsync(p => p.Key, p => p.Value)
        });
        api.MapPut("/me/prefs/{key}", async (string key, PrefReq r, ResortDb db, Me me) => await Save(db, me.Id!.Value, key, r.Value));
        api.MapDelete("/me/prefs/{key}", async (string key, ResortDb db, Me me) => { await db.Prefs.Where(p => p.UserId == me.Id && p.Key == key).ExecuteDeleteAsync(); });
        // Mặc định cho mọi người: bảng điều khiển cần quyền đặt bảng chung, giao diện và cột bảng cần quản trị chuỗi.
        api.MapPut("/prefs/default/{key}", async (string key, PrefReq r, ResortDb db, Me me) =>
        {
            me.Must(key.StartsWith("dashboard") ? "dashboard.share" : "chain.manage");
            await Save(db, 0, key, r.Value);
        });
        api.MapDelete("/prefs/default/{key}", async (string key, ResortDb db, Me me) =>
        {
            me.Must(key.StartsWith("dashboard") ? "dashboard.share" : "chain.manage");
            await db.Prefs.Where(p => p.UserId == 0 && p.Key == key).ExecuteDeleteAsync();
        });
    }

    private static async Task Save(ResortDb db, int user, string key, string? value)
    {
        key = key.Need("khóa", 120);
        AppError.If((value ?? "").Length > 200_000, "Thiết lập quá lớn.");
        var p = await db.Prefs.FindAsync(user, key);
        if (p is null)
        {
            AppError.If(await db.Prefs.CountAsync(x => x.UserId == user) >= 500, "Đã lưu quá nhiều thiết lập.");
            p = db.Prefs.Add(new UserPref { UserId = user, Key = key }).Entity;
        }
        (p.Value, p.At) = (value ?? "", Clock.UtcNow);
        await db.SaveChangesAsync();
    }
}
