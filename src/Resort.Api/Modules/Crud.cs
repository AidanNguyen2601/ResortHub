using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

public static class Crud
{
    /// <summary>
    /// Thêm và sửa một danh mục: POST để thêm, PUT /{id} để sửa. Chỉ chép các cột đơn; cột ẩn khỏi JSON và cơ sở giữ nguyên.
    /// check: kiểm dữ liệu gửi lên; after: chép danh sách con (gửi lên, bản ghi thật).
    /// </summary>
    public static void Editable<T>(this RouteGroupBuilder g, string path, string label, Func<T, Ops, Task>? check = null, Action<T, T>? after = null, string[]? keep = null, string perm = "chain.manage") where T : Entity, new()
    {
        async Task<object> Save(int id, T dto, Ops ops) => await ops.Run(async () =>
        {
            var db = ops.Db;
            if (check is not null) await check(dto, ops);
            // Các đối tượng con gửi kèm trong JSON không được ghi.
            var e = id == 0 ? new T() : await Load<T>(db, id) ?? throw AppError.NotFound(label);
            var entry = db.Entry(e);
            foreach (var p in entry.Metadata.GetProperties())
            {
                var clr = p.PropertyInfo;
                if (clr is null || p.IsPrimaryKey() || p.Name == nameof(IOwned.PropertyId) || keep?.Contains(p.Name) == true || clr.IsDefined(typeof(JsonIgnoreAttribute), true)) continue;
                var v = clr.GetValue(dto);
                clr.SetValue(e, v is string s ? s.Trim() : v ?? (clr.PropertyType == typeof(string) ? "" : null));
            }
            after?.Invoke(dto, e);
            if (id == 0) db.Add(e);
            await db.SaveChangesAsync();
            ops.Log((id == 0 ? "Thêm " : "Sửa ") + label.ToLower(), $"{typeof(T).GetProperty("Name")?.GetValue(e) ?? typeof(T).GetProperty("Number")?.GetValue(e) ?? e.Id}");
            return new { e.Id };
        });
        g.MapPost(path, (T dto, Ops ops) => Save(0, dto, ops)).Needs(perm);
        g.MapPut(path + "/{id:int}", (int id, T dto, Ops ops) => Save(id, dto, ops)).Needs(perm);
    }
    private static async Task<T?> Load<T>(ResortDb db, int id) where T : Entity
    {
        IQueryable<T> q = db.Set<T>();
        foreach (var n in db.Model.FindEntityType(typeof(T))!.GetNavigations().Where(n => n.IsCollection && n.Name is "Prices" or "Allots" or "Recipe")) q = q.Include(n.Name);
        return await q.FirstOrDefaultAsync(x => x.Id == id);
    }
    public static void Remove<T>(this RouteGroupBuilder g, string path, string label, string perm = "chain.manage") where T : Entity =>
        g.MapDelete(path + "/{id:int}", (int id, Ops ops) => ops.Run(async () =>
        {
            var e = await ops.Db.Set<T>().FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound(label);
            ops.Db.Remove(e);
            ops.Log("Xóa " + label.ToLower(), $"{typeof(T).GetProperty("Name")?.GetValue(e) ?? id}");
        })).Needs(perm);
}
