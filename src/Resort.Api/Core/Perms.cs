using Microsoft.EntityFrameworkCore;
using Resort.Api.Data;
using static Resort.Api.Data.Role;

namespace Resort.Api.Core;

/// <summary>Một quyền: khóa "tính năng.thao tác", tên hiển thị, các vai trò được cấp mặc định.</summary>
public record Perm(string Key, string Name, Role[] Roles);
/// <summary>Một tính năng trong menu, cùng các thao tác phân quyền được.</summary>
public record Feature(string Key, string Group, string Name, Perm[] Actions);

/// <summary>
/// Danh mục quyền theo tính năng. Mỗi API ghi khóa quyền nó cần bằng Need(); nhóm hệ thống của mỗi vai trò
/// nhận đúng các quyền có vai trò đó trong cột mặc định, nên khi chưa ai chỉnh thì quyền giống hệt bản trước.
/// Quản trị chuỗi luôn có mọi quyền. Vùng dữ liệu là các cơ sở được giao cho từng người dùng.
/// </summary>
public static class Perms
{
    private static readonly Role[] All = [Manager, FrontDesk, Sales, HkLead, Housekeeper, Technician, Waiter, Cashier, Kitchen, Spa, Storekeeper, Accountant];
    private static readonly Role[] Desk = [Manager, FrontDesk, Sales], Floor = [Manager, Waiter, Cashier, FrontDesk], Till = [Manager, FrontDesk, Cashier, Spa, Accountant], Store = [Manager, Storekeeper];
    private static Perm P(string key, string name, params Role[] roles) => new(key, name, roles);
    private static Feature F(string key, string group, string name, params Perm[] actions) => new(key, group, name, actions.Select(a => a with { Key = $"{key}.{a.Key}" }).ToArray());

    public static readonly Feature[] Features =
    [
        F("today", "Lễ tân", "Hôm nay", P("view", "Xem", All), P("money", "Xem doanh thu", Manager, Accountant, FrontDesk, Sales)),
        F("dashboard", "Lễ tân", "Bảng điều khiển", P("view", "Xem và tự sắp xếp", All), P("share", "Đặt bảng mặc định cho mọi người")),
        F("rack", "Lễ tân", "Sơ đồ phòng", P("view", "Xem", [.. Desk, HkLead, Accountant])),
        F("booking", "Lễ tân", "Đặt phòng", P("view", "Xem", [.. Desk, Accountant]), P("add", "Tạo đơn", Desk), P("edit", "Sửa, xác nhận, đổi phòng, đổi ngày, hủy", Desk),
            P("deposit", "Thu cọc", Manager, FrontDesk, Accountant), P("checkin", "Nhận phòng, trả phòng, không đến", Manager, FrontDesk), P("price", "Sửa giá từng đêm", Manager, Sales), P("waive", "Miễn phí hủy", Manager)),
        F("guest", "Lễ tân", "Khách hàng", P("view", "Xem", [.. Desk, Accountant]), P("edit", "Sửa hồ sơ, trả lời đánh giá", Desk), P("residence", "Danh sách khai báo tạm trú", Manager, FrontDesk)),
        F("request", "Lễ tân", "Khách yêu cầu", P("view", "Xem và xử lý", [.. Desk, HkLead, Housekeeper])),
        F("nightaudit", "Lễ tân", "Chốt ngày", P("view", "Xem việc còn treo", Manager, FrontDesk, Accountant), P("run", "Chốt ngày", Manager, FrontDesk)),

        F("hk", "Buồng và kỹ thuật", "Dọn phòng", P("view", "Xem", Manager, FrontDesk, HkLead, Housekeeper), P("add", "Tạo việc dọn", Manager, FrontDesk, HkLead), P("assign", "Phân việc", Manager, HkLead),
            P("lead", "Kiểm phòng, xem việc của mọi người", Manager, HkLead, FrontDesk), P("status", "Đổi tình trạng phòng, khóa phòng", Manager, FrontDesk, HkLead)),
        F("lost", "Buồng và kỹ thuật", "Đồ thất lạc", P("view", "Xem, ghi đồ nhặt được", Manager, FrontDesk, HkLead, Housekeeper), P("return", "Trả đồ cho khách", Manager, FrontDesk, HkLead)),
        F("ticket", "Buồng và kỹ thuật", "Sửa chữa", P("view", "Xem, báo hỏng", All), P("work", "Nhận, giao và xử lý phiếu", Manager, Technician), P("block", "Khóa phòng để sửa", Manager, Technician, FrontDesk)),

        F("pos", "Nhà hàng", "Bàn và gọi món", P("view", "Xem", Floor), P("order", "Gọi món, chuyển bàn, tách phiếu, tính tiền", Floor), P("pay", "Thu tiền tại quầy", Manager, Cashier, FrontDesk),
            P("discount", "Giảm giá phiếu đến 10%", Manager, Cashier), P("discountHigh", "Giảm giá trên 10%", Manager), P("voidSent", "Hủy món đã gửi bếp", Manager, Cashier)),
        F("kitchen", "Nhà hàng", "Màn hình bếp", P("view", "Xem và chuyển trạng thái món", [.. Floor, Kitchen])),
        F("tablebook", "Nhà hàng", "Đặt bàn, ăn sáng", P("view", "Xem", Floor), P("add", "Nhận đặt bàn", [.. Floor, Sales]), P("edit", "Cập nhật đặt bàn, ghi ăn sáng", Floor)),
        F("menu", "Nhà hàng", "Thực đơn", P("view", "Xem", Manager, Kitchen, Cashier), P("edit", "Sửa món, nhóm món", Manager), P("available", "Báo hết món", Manager, Kitchen, Cashier)),

        F("service", "Dịch vụ", "Lịch dịch vụ", P("view", "Xem", Manager, Spa, FrontDesk), P("book", "Đặt, phục vụ, tính tiền", Manager, Spa, FrontDesk), P("catalog", "Sửa dịch vụ và nguồn lực", Manager, Spa)),
        F("event", "Dịch vụ", "Sự kiện", P("view", "Xem", Manager, Sales, Accountant, Kitchen, FrontDesk), P("edit", "Tạo, sửa, chốt, lập hóa đơn", Manager, Sales), P("pay", "Thu tiền sự kiện", Manager, FrontDesk, Accountant),
            P("cancelFee", "Ghi phí hủy", Manager), P("venue", "Sửa sảnh", Manager)),

        F("rates", "Kinh doanh", "Giá và kênh bán", P("view", "Xem", Manager, Sales), P("edit", "Sửa giá, mùa, gói, mã khuyến mại, kênh", Manager, Sales), P("channelKey", "Cấp khóa API cho kênh", Manager)),
        F("partner", "Kinh doanh", "Đối tác, công nợ", P("view", "Xem", Manager, Sales, Accountant, Storekeeper), P("edit", "Thêm, sửa đối tác", Manager, Sales, Accountant, Storekeeper), P("ledger", "Xem sổ nợ", Manager, Accountant, Sales), P("receipt", "Thu nợ", Manager, Accountant)),

        F("stock", "Kho", "Tồn kho", P("view", "Xem tồn, thẻ kho", [.. Store, Accountant, Kitchen]), P("move", "Chuyển kho, xuất dùng, hủy hàng", Store), P("count", "Kiểm kê", Store), P("item", "Sửa mặt hàng", Store), P("warehouse", "Sửa kho", Manager)),
        F("purchase", "Kho", "Mua hàng", P("view", "Xem", [.. Store, Accountant]), P("add", "Lập đơn mua", Store), P("approve", "Duyệt đơn mua", Manager), P("receive", "Nhận hàng, đóng đơn", Store)),

        F("billing", "Quản lý", "Hóa đơn", P("view", "Xem hóa đơn", [.. Till, Sales]), P("charge", "Ghi chi phí", Manager, FrontDesk), P("pay", "Thu tiền", Manager, FrontDesk, Accountant), P("move", "Chuyển, tách dòng", Manager, FrontDesk),
            P("billTo", "Sửa thông tin xuất hóa đơn", Till), P("voidLine", "Hủy dòng trong ngày", Manager, FrontDesk), P("voidClosed", "Hủy dòng ngày đã chốt và tiền phòng", Manager), P("discount", "Giảm trừ, ghi tiền phòng tay", Manager),
            P("voidPay", "Hủy phiếu thu, chi", Manager), P("payments", "Xem sổ phiếu thu, chi", Manager, Accountant, FrontDesk)),
        F("shift", "Quản lý", "Ca thu ngân", P("view", "Mở, đóng ca của mình", Till), P("all", "Xem ca của mọi người", Manager, Accountant)),
        F("report", "Quản lý", "Báo cáo chuẩn", P("view", "Xem", Manager, Accountant)),
        F("dynreport", "Quản lý", "Báo cáo động", P("view", "Xem, chạy", Manager, Accountant), P("design", "Thiết kế bằng SQL")),
        F("audit", "Quản lý", "Nhật ký thao tác", P("view", "Xem", Manager, Accountant)),
        F("setup", "Quản lý", "Thiết lập", P("view", "Xem", Manager), P("room", "Sửa loại phòng, phòng", Manager), P("outlet", "Sửa điểm bán, bàn", Manager), P("file", "Tải và xóa ảnh trên website", Manager, Sales)),
        F("chain", "Quản trị chuỗi", "Cơ sở và thuế", P("manage", "Thêm, sửa cơ sở, thuế suất, điểm thưởng")),
        F("user", "Quản trị chuỗi", "Tài khoản", P("manage", "Tạo, sửa, khóa tài khoản")),
        F("perm", "Quản trị chuỗi", "Phân quyền", P("manage", "Sửa nhóm quyền, giao quyền")),
    ];

    public static readonly Dictionary<string, (Feature Feature, Perm Perm)> ByKey = Features.SelectMany(f => f.Actions.Select(a => (f, a))).ToDictionary(x => x.a.Key, x => (x.f, x.a));
    public static IEnumerable<string> DefaultFor(Role r) => ByKey.Values.Where(x => x.Perm.Roles.Contains(r)).Select(x => x.Perm.Key);
    public static string NameOf(string key) => ByKey.TryGetValue(key, out var x) ? $"{x.Feature.Name}: {x.Perm.Name.ToLowerInvariant()}" : key;

    public static readonly Dictionary<Role, string> RoleNames = new()
    {
        [Admin] = "Quản trị chuỗi", [Manager] = "Quản lý", [FrontDesk] = "Lễ tân", [Sales] = "Kinh doanh", [HkLead] = "Tổ trưởng buồng", [Housekeeper] = "Buồng phòng", [Technician] = "Kỹ thuật",
        [Waiter] = "Phục vụ", [Cashier] = "Thu ngân nhà hàng", [Kitchen] = "Bếp, bar", [Spa] = "Dịch vụ", [Storekeeper] = "Thủ kho", [Accountant] = "Kế toán",
    };

    /// <summary>Quyền thực tế: hợp quyền các nhóm đang dùng, cộng quyền riêng, trừ quyền bị cấm.</summary>
    public static async Task<HashSet<string>> Of(ResortDb db, User u)
    {
        if (u.Role == Admin) return [.. ByKey.Keys];
        var set = (await db.PermGroups.AsNoTracking().Where(g => g.IsActive && u.GroupIds.Contains(g.Id)).Select(g => g.Grants).ToListAsync()).SelectMany(x => x).ToHashSet();
        set.UnionWith(u.Grants);
        set.ExceptWith(u.Denies);
        set.IntersectWith(ByKey.Keys);
        return set;
    }

    /// <summary>Tạo nhóm hệ thống cho từng vai trò, cấp quyền mới thêm, gán nhóm cho người dùng chưa có nhóm. Chạy lại không tạo trùng.</summary>
    public static async Task Ensure(ResortDb db)
    {
        var groups = await db.PermGroups.Where(g => g.Role != null).ToListAsync();
        foreach (var r in Enum.GetValues<Role>().Where(r => r != Admin))
        {
            var g = groups.FirstOrDefault(x => x.Role == r);
            if (g is null)
            {
                var name = RoleNames[r];
                if (await db.PermGroups.AnyAsync(x => x.Name == name)) name += " (hệ thống)";
                g = db.PermGroups.Add(new PermGroup { Name = name, Role = r, Description = $"Quyền mặc định của vai trò {RoleNames[r].ToLowerInvariant()}" }).Entity;
                groups.Add(g);
            }
            var fresh = ByKey.Keys.Except(g.Seen).ToList();
            if (fresh.Count == 0) continue;
            g.Grants = [.. g.Grants.Union(fresh.Intersect(DefaultFor(r)))];
            g.Seen = [.. g.Seen.Union(fresh)];
        }
        await db.SaveChangesAsync();
        var byRole = groups.ToDictionary(g => g.Role!.Value, g => g.Id);
        if (!await db.Settings.AnyAsync(s => s.Key == "PermsAssigned"))
        {
            foreach (var u in await db.Users.Where(u => u.Role != Admin).ToListAsync()) if (u.GroupIds.Count == 0) u.GroupIds = [byRole[u.Role]];
            db.Settings.Add(new Setting { Key = "PermsAssigned", Value = "1" });
            await db.SaveChangesAsync();
        }
    }
    public static async Task<int?> GroupOf(ResortDb db, Role r) => r == Admin ? null : await db.PermGroups.Where(g => g.Role == r).Select(g => (int?)g.Id).FirstOrDefaultAsync();
}

/// <summary>Khóa quyền một API cần. Gắn ở nhóm và ở từng API thì phải có đủ mọi khóa.</summary>
public sealed record NeedAttribute(string Key);
