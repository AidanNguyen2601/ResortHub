using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

/// <summary>Ảnh của cơ sở, loại phòng, món, dịch vụ (công khai) và ảnh báo hỏng, thất lạc (nội bộ).</summary>
public static class Files
{
    private static readonly string[] Open = ["property", "roomtype", "menu", "service", "outlet", "venue"];
    private static readonly Dictionary<string, string> Types = new() { [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp", [".pdf"] = "application/pdf" };
    public static string Folder(IConfiguration cfg) => cfg["Storage:Path"] is { Length: > 0 } p ? p : Path.Combine(AppContext.BaseDirectory, "files");

    /// <summary>Đối tượng gắn ảnh phải thuộc cơ sở đang làm việc.</summary>
    private static async Task Own(ResortDb db, string owner)
    {
        var parts = owner.Split(':');
        AppError.If(parts.Length != 2 || !int.TryParse(parts[1], out _), "Đối tượng đính kèm không hợp lệ.");
        var id = int.Parse(parts[1]);
        var ok = parts[0] switch
        {
            "property" => id == db.Prop, "roomtype" => await db.RoomTypes.AnyAsync(x => x.Id == id), "menu" => await db.MenuItems.AnyAsync(x => x.Id == id), "service" => await db.Services.AnyAsync(x => x.Id == id), "outlet" => await db.Outlets.AnyAsync(x => x.Id == id), "venue" => await db.Venues.AnyAsync(x => x.Id == id),
            "ticket" => await db.Tickets.AnyAsync(x => x.Id == id), "lost" => await db.LostItems.AnyAsync(x => x.Id == id), "event" => await db.Events.AnyAsync(x => x.Id == id), "purchase" => await db.Purchases.AnyAsync(x => x.Id == id), _ => false
        };
        if (!ok) throw AppError.NotFound("Đối tượng");
    }

    public static void Map(WebApplication app, RouteGroupBuilder api)
    {
        // Ảnh công khai không cần đăng nhập, mã tệp không đoán được.
        app.MapGet("/api/images/{id:guid}", async (Guid id, ResortDb db, IConfiguration cfg, HttpContext http) =>
        {
            var f = await db.Files.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.IsPublic) ?? throw AppError.NotFound("Ảnh");
            http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return Results.File(Path.Combine(Folder(cfg), id.ToString("N")), f.ContentType);
        }).AllowAnonymous();
        api.MapGet("/files", async (string owner, ResortDb db) => { await Own(db, owner); return await db.Files.Where(f => f.Owner == owner).OrderBy(f => f.At).Select(f => new { f.Id, f.Name, f.Size, f.ContentType }).ToListAsync(); });
        api.MapGet("/files/{id:guid}", async (Guid id, ResortDb db, IConfiguration cfg) =>
        {
            var f = await db.Files.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Tệp");
            await Own(db, f.Owner);
            return Results.File(Path.Combine(Folder(cfg), id.ToString("N")), f.ContentType, f.Name);
        });
        api.MapPost("/files", async (string owner, IFormFile file, ResortDb db, Me me, IConfiguration cfg) =>
        {
            await Own(db, owner);
            var open = Open.Contains(owner.Split(':')[0]);
            if (open && !me.Can("setup.file")) throw AppError.Forbidden();
            AppError.If(file.Length is 0 or > 10 * 1024 * 1024, "Tệp tối đa 10 MB.");
            if (!Types.TryGetValue(Path.GetExtension(file.FileName).ToLowerInvariant(), out var type) || open && type == "application/pdf") throw new AppError("Chỉ nhận ảnh JPG, PNG, WebP" + (open ? "." : " hoặc PDF."));
            AppError.If(await db.Files.CountAsync(f => f.Owner == owner) >= 20, "Mỗi mục tối đa 20 tệp.");
            var f = new StoredFile { Id = Guid.NewGuid(), Owner = owner, Name = Path.GetFileName(file.FileName).Cut(200), ContentType = type, Size = file.Length, IsPublic = open, At = Clock.UtcNow, UserId = me.Id };
            Directory.CreateDirectory(Folder(cfg));
            await using (var s = File.Create(Path.Combine(Folder(cfg), f.Id.ToString("N")))) await file.CopyToAsync(s);
            db.Files.Add(f);
            await db.SaveChangesAsync();
            return new { f.Id, f.Name, f.Size };
        }).DisableAntiforgery();
        api.MapDelete("/files/{id:guid}", async (Guid id, ResortDb db, IConfiguration cfg) =>
        {
            var f = await db.Files.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Tệp");
            await Own(db, f.Owner);
            db.Files.Remove(f);
            await db.SaveChangesAsync();
            File.Delete(Path.Combine(Folder(cfg), id.ToString("N")));
        }).Needs("setup.file");
    }
    public static async Task<Dictionary<string, List<Guid>>> Images(ResortDb db, IEnumerable<string> owners)
    {
        var keys = owners.ToList();
        return (await db.Files.Where(f => f.IsPublic && keys.Contains(f.Owner)).OrderBy(f => f.At).Select(f => new { f.Owner, f.Id }).ToListAsync()).GroupBy(f => f.Owner).ToDictionary(g => g.Key, g => g.Select(f => f.Id).ToList());
    }
}
