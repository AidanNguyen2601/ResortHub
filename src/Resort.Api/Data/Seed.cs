using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;

namespace Resort.Api.Data;

public static class Seed
{
    public static async Task RunAsync(IServiceProvider sp, IConfiguration cfg, ILogger log)
    {
        var db = sp.GetRequiredService<ResortDb>();
        await db.Database.MigrateAsync();
        if (await db.Users.AnyAsync())
        {
            await Starter.Run(db);
            if (cfg["Seed:DemoPassword"] is { Length: >= 8 })
                try { await new Demo(db, log).Supplement(); } catch (Exception ex) { log.LogError(ex, "Chưa bổ sung được dữ liệu mẫu."); } finally { Clock.Freeze(null); db.ChangeTracker.Clear(); db.Prop = 0; }
            return;
        }
        var password = cfg["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(password)) { password = Passwords.Generate(); log.LogWarning("Mật khẩu admin được sinh tự động: {Password}", password); }
        AddUser(db, "admin", "Quản trị chuỗi", Role.Admin, password, []);
        db.TaxRates.AddRange(
            new TaxRate { Kind = TaxKind.Standard, From = new(2025, 7, 1), Percent = 8, Note = "Nghị quyết 204/2025/QH15, đến hết 31/12/2026" },
            new TaxRate { Kind = TaxKind.Standard, From = new(2027, 1, 1), Percent = 10, Note = "Hết thời gian giảm thuế. Sửa nếu có văn bản gia hạn" },
            new TaxRate { Kind = TaxKind.Alcohol, From = new(2025, 7, 1), Percent = 10, Note = "Rượu bia không thuộc diện giảm" });
        db.Settings.AddRange(new Setting { Key = "PointPer", Value = "100000" }, new Setting { Key = "PointValue", Value = "1000" });
        await db.SaveChangesAsync();
        if (cfg["Seed:DemoPassword"] is { Length: >= 8 } demo)
        {
            try { await new Demo(db, log).Run(demo, int.TryParse(cfg["Seed:DemoDays"], out var n) ? n : 21); }
            catch (Exception ex) { log.LogError(ex, "Chưa tạo đủ dữ liệu mẫu; hệ thống vẫn chạy bình thường."); }
            finally { Clock.Freeze(null); }
        }
        if (!await db.Properties.AnyAsync())
        {
            var p = db.Properties.Add(new Property { Code = "CS1", Name = "Cơ sở của bạn", BusinessDate = Clock.Today }).Entity;
            await db.SaveChangesAsync();
            db.Prop = p.Id;
            await Basics(db);
            await db.SaveChangesAsync();
        }
        db.ChangeTracker.Clear();
        await Starter.Run(db);
        if (cfg["Seed:DemoPassword"] is { Length: >= 8 }) { try { await DemoAccess.Run(db); db.Settings.Add(new Setting { Key = "DemoExtras", Value = "1" }); await db.SaveChangesAsync(); } catch (Exception ex) { log.LogError(ex, "Chưa tạo được phân quyền mẫu."); } }
        db.Prop = 0;
    }

    /// <summary>Những thứ một cơ sở cần có để bán phòng đầu tiên. Chạy lại không tạo trùng.</summary>
    public static async Task Basics(ResortDb db)
    {
        if (!await db.Channels.AnyAsync(c => c.Kind == ChannelKind.Direct)) db.Channels.Add(new Channel { Name = "Đặt trực tiếp", Kind = ChannelKind.Direct });
        if (!await db.Channels.AnyAsync(c => c.Kind == ChannelKind.Website)) db.Channels.Add(new Channel { Name = "Website", Kind = ChannelKind.Website });
        if (!await db.RatePlans.AnyAsync()) db.RatePlans.AddRange(
            new RatePlan { Code = "RO", Name = "Chỉ phòng, không hoàn", NameEn = "Room only, non-refundable", Percent = -8, Refundable = false, SortOrder = 1 },
            new RatePlan { Code = "BB", Name = "Phòng kèm bữa sáng", NameEn = "Bed and breakfast", Meal = MealPlan.Breakfast, PerAdult = 150_000, PerChild = 75_000, FreeCancelDays = 3, SortOrder = 2 });
        if (!await db.Warehouses.AnyAsync()) db.Warehouses.AddRange(new Warehouse { Code = "CHINH", Name = "Kho chính" }, new Warehouse { Code = "BEP", Name = "Kho bếp" }, new Warehouse { Code = "BAR", Name = "Kho bar" }, new Warehouse { Code = "MINI", Name = "Kho minibar", IsMinibar = true });
    }

    public static User AddUser(ResortDb db, string name, string full, Role role, string password, List<int> properties)
    {
        var u = new User { UserName = name, FullName = full, Role = role, PropertyIds = properties };
        Passwords.Set(u, password);
        return db.Users.Add(u).Entity;
    }
}
