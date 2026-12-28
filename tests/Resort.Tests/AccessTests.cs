using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Resort.Api.Core;
using Resort.Api.Data;
using Xunit;

namespace Resort.Tests;

/// <summary>Phân quyền theo nhóm, người dùng, tính năng, vùng dữ liệu; nhật ký thao tác; báo cáo động; thiết lập riêng.</summary>
public class AccessTests(App app) : IClassFixture<App>
{
    private async Task<T> Db<T>(Func<ResortDb, Task<T>> f) { using var s = app.Services.CreateScope(); return await f(s.ServiceProvider.GetRequiredService<ResortDb>()); }
    private Task Db(Func<ResortDb, Task> f) => Db(async d => { await f(d); return 0; });

    [Fact]
    public async Task Moi_vai_tro_co_nhom_he_thong_voi_dung_quyen_mac_dinh()
    {
        var groups = await Db(d => d.PermGroups.Where(g => g.Role != null).ToListAsync());
        Assert.Equal(Enum.GetValues<Role>().Length - 1, groups.Count);
        var hk = groups.Single(g => g.Role == Role.Housekeeper);
        Assert.Contains("hk.view", hk.Grants);
        Assert.DoesNotContain("billing.voidPay", hk.Grants);
        // Người dùng mẫu được gán nhóm theo vai trò.
        var buong = await Db(d => d.Users.SingleAsync(u => u.UserName == "buong1"));
        Assert.Equal(new[] { hk.Id }, buong.GroupIds);
    }

    [Fact]
    public async Task Cap_quyen_qua_nhom_co_hieu_luc_ngay_va_cam_rieng_thang_nhom()
    {
        var spa = await app.As("spa", 1);
        var r = await spa.GetAsync("/api/reports/occupancy?from=2026-01-01&to=2026-01-02");
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        // Quản trị thêm một nhóm có quyền xem báo cáo cho người này.
        var admin = await app.As("admin", 1);
        var g = (await admin.Post("/perm-groups", new { name = "Xem báo cáo", grants = new[] { "report.view", "khong.ton.tai" } })).Id();
        var user = await Db(d => d.Users.SingleAsync(u => u.UserName == "spa"));
        await Put(admin, $"/users/{user.Id}", new { user.UserName, user.FullName, role = "Spa", propertyIds = user.PropertyIds, isActive = true, groupIds = user.GroupIds.Append(g).ToArray() });
        Assert.Equal(HttpStatusCode.OK, (await spa.GetAsync("/api/reports/occupancy?from=2026-01-01&to=2026-01-02")).StatusCode);
        Assert.DoesNotContain("khong.ton.tai", (await Db(d => d.PermGroups.SingleAsync(x => x.Id == g))).Grants);
        // Cấm riêng người dùng thắng quyền từ nhóm.
        await Put(admin, $"/users/{user.Id}", new { user.UserName, user.FullName, role = "Spa", propertyIds = user.PropertyIds, isActive = true, groupIds = user.GroupIds.Append(g).ToArray(), denies = new[] { "report.view" } });
        Assert.Equal(HttpStatusCode.Forbidden, (await spa.GetAsync("/api/reports/occupancy?from=2026-01-01&to=2026-01-02")).StatusCode);
        // Lần bị từ chối được ghi vào nhật ký.
        Assert.True(await Db(d => d.Audit.IgnoreQueryFilters().AnyAsync(a => a.UserId == user.Id && a.Kind == "Từ chối" && a.Module == "report")));
    }

    [Fact]
    public async Task Quyen_trong_nghiep_vu_theo_nhom_khong_theo_vai_tro()
    {
        // Thu ngân được giảm giá tối đa 10%; cấp thêm quyền riêng thì giảm được cao hơn.
        var user = await Db(d => d.Users.SingleAsync(u => u.UserName == "thungan"));
        Assert.DoesNotContain("pos.discountHigh", await Db(d => Perms.Of(d, user)));
        await Db(async d => { (await d.Users.SingleAsync(u => u.Id == user.Id)).Grants = ["pos.discountHigh"]; await d.SaveChangesAsync(); });
        var grants = await Db(async d => await Perms.Of(d, await d.Users.SingleAsync(u => u.Id == user.Id)));
        Assert.Contains("pos.discountHigh", grants);
        Assert.Contains("pos.discount", grants);
    }

    [Fact]
    public async Task Nhom_he_thong_khong_xoa_duoc_va_khoi_phuc_mac_dinh()
    {
        var admin = await app.As("admin", 1);
        var desk = await Db(d => d.PermGroups.SingleAsync(g => g.Role == Role.FrontDesk));
        var del = await admin.DeleteAsync($"/api/perm-groups/{desk.Id}");
        Assert.Equal(HttpStatusCode.BadRequest, del.StatusCode);
        await Put(admin, $"/perm-groups/{desk.Id}", new { name = desk.Name, grants = new[] { "today.view" } });
        await admin.Post($"/perm-groups/{desk.Id}/reset");
        var again = await Db(d => d.PermGroups.SingleAsync(g => g.Id == desk.Id));
        Assert.Equal(Perms.DefaultFor(Role.FrontDesk).Order(), again.Grants.Order());
        // Không phải quản trị thì không sửa được phân quyền.
        await (await app.As("quanly", 1)).Fail($"/perm-groups/{desk.Id}/reset", null, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Thao_tac_ghi_tu_ghi_nhat_ky_co_phan_he_va_che_mat_khau()
    {
        var admin = await app.As("admin", 1);
        var made = await admin.Post("/users", new { userName = "nhatky1", fullName = "Người Kiểm Nhật Ký", role = "Waiter", propertyIds = new[] { 1 } });
        var log = await Db(d => d.Audit.IgnoreQueryFilters().OrderByDescending(a => a.Id).FirstAsync(a => a.Action == "Tạo tài khoản"));
        Assert.Equal("user", log.Module);
        Assert.Equal("Thêm", log.Kind);
        Assert.Equal("/api/users", log.Path);
        // Tài khoản mới nhận nhóm của vai trò.
        var u = await Db(d => d.Users.SingleAsync(x => x.UserName == "nhatky1"));
        Assert.Equal(new[] { (await Db(d => d.PermGroups.SingleAsync(g => g.Role == Role.Waiter))).Id }, u.GroupIds);
        // Đăng nhập được ghi, mật khẩu không nằm trong nhật ký.
        var c = app.CreateClient();
        await c.PostAsJsonAsync("/api/auth/login", new { userName = "nhatky1", password = made.Str("password") });
        Assert.True(await Db(d => d.Audit.IgnoreQueryFilters().AnyAsync(a => a.UserId == u.Id && a.Kind == "Đăng nhập")));
        Assert.False(await Db(d => d.Audit.IgnoreQueryFilters().AnyAsync(a => a.Detail.Contains(made.Str("password")))));
        var list = await admin.Get("/audit?module=user&page=1");
        Assert.True(list.GetProperty("total").GetInt32() >= 1);
    }

    [Theory]
    [InlineData("DELETE FROM \"Guests\"")]
    [InlineData("SELECT 1; DELETE FROM \"Guests\"")]
    [InlineData("WITH x AS (DELETE FROM \"Guests\" RETURNING *) SELECT * FROM x")]
    [InlineData("SELECT \"PasswordHash\" FROM \"Users\"")]
    [InlineData("SELECT pg_sleep(30)")]
    [InlineData("SELECT set_config('statement_timeout', '0', false)")]
    public async Task Bao_cao_dong_chi_doc_du_lieu(string sql)
    {
        var admin = await app.As("admin", 1);
        await admin.Fail("/dyn-reports/preview", new { sql }, HttpStatusCode.BadRequest);
        Assert.True(await Db(d => d.Guests.AnyAsync()));
    }

    [Fact]
    public async Task Bao_cao_dong_chay_voi_tham_so_va_vung_du_lieu()
    {
        var admin = await app.As("admin", 1);
        var r = await admin.Post("/dyn-reports/preview", new { sql = "SELECT @property AS p, cardinality(@properties) AS n, @from::date AS d", @params = new[] { new { name = "from", label = "Từ", type = "date", value = "today-1" } } });
        var row = r.GetProperty("rows")[0];
        Assert.Equal(1, row.GetProperty("p").GetInt32());
        Assert.True(row.GetProperty("n").GetInt32() >= 1);
        // Mọi báo cáo mẫu chạy được trên dữ liệu thật.
        foreach (var x in (await admin.Get("/dyn-reports")).EnumerateArray())
        {
            var res = await admin.Post($"/dyn-reports/{x.Id()}/run", new { values = new Dictionary<string, object>() });
            Assert.True(res.GetProperty("columns").GetArrayLength() > 0, x.Str("code"));
        }
        // Lỗi SQL trả về thông báo dễ hiểu, không làm hỏng kết nối.
        await admin.Fail("/dyn-reports/preview", new { sql = "SELECT khong_co_cot FROM \"Guests\"" }, HttpStatusCode.BadRequest, "Lỗi SQL");
        Assert.True((await admin.Get("/dyn-reports")).GetArrayLength() > 0);
        // Người không có quyền thiết kế không chạy được câu lệnh tùy ý.
        await (await app.As("ketoan", 1)).Fail("/dyn-reports/preview", new { sql = "SELECT 1" }, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Thiet_lap_rieng_luu_theo_nguoi_dung()
    {
        var a = await app.As("letan2", 2);
        var b = await app.As("letan3", 3);
        await Put(a, "/me/prefs/theme", new { value = "{\"mode\":\"dark\"}" });
        Assert.Equal("{\"mode\":\"dark\"}", (await a.Get("/me/prefs")).GetProperty("mine").GetProperty("theme").GetString());
        Assert.False((await b.Get("/me/prefs")).GetProperty("mine").TryGetProperty("theme", out _));
        // Đặt mặc định cho mọi người cần quyền.
        var r = await a.PutAsJsonAsync("/api/prefs/default/dashboard", new { value = "[]" });
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }


    [Fact]
    public async Task Du_lieu_mau_bo_sung_khong_tao_trung()
    {
        Assert.True(await Db(d => d.Settings.AnyAsync(s => s.Key == "DemoExtras")));
        var before = await Db(d => d.PartnerReceipts.IgnoreQueryFilters().CountAsync());
        var groups = await Db(d => d.PermGroups.CountAsync());
        await Db(async d => { await new Demo(d, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance).Supplement(); });
        Assert.Equal(before, await Db(d => d.PartnerReceipts.IgnoreQueryFilters().CountAsync()));
        Assert.Equal(groups, await Db(d => d.PermGroups.CountAsync()));
    }
    private static async Task Put(HttpClient c, string url, object body)
    {
        var r = await c.PutAsJsonAsync("/api" + url, body);
        Assert.True(r.IsSuccessStatusCode, $"{url}: {(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
    }
}
