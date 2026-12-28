using System.Data;
using System.Data.Common;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using Resort.Api.Core;
using Resort.Api.Data;

namespace Resort.Api.Modules;

public record ReportParam(string Name, string Label, string Type = "text", JsonElement? Value = null, List<ReportOption>? Options = null);
public record ReportOption(string Value, string Label);
public record ReportDefReq(string Code, string Name, string? Group, string? Description, string Sql, List<ReportParam>? Params, JsonElement? Chart, JsonElement? Columns, List<int>? GroupIds, bool IsActive = true);
public record RunReq(Dictionary<string, JsonElement>? Values);
public record PreviewReq(string Sql, List<ReportParam>? Params, Dictionary<string, JsonElement>? Values);

/// <summary>
/// Báo cáo động: người có quyền thiết kế viết câu SELECT (cú pháp SQL của PostgreSQL), khai báo tham số; người xem chọn tham số rồi chạy.
/// Câu lệnh chạy trong giao dịch chỉ đọc, giới hạn 15 giây và 5.000 dòng, không cho nhiều câu lệnh, không đọc cột mật khẩu.
/// Luôn có sẵn @property (cơ sở đang làm), @properties (các cơ sở người xem được vào), @user, @today (ngày kinh doanh).
/// </summary>
public static partial class DynReports
{
    public const int MaxRows = 5000;
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly string[] Banned = ["insert", "update", "delete", "merge", "truncate", "drop", "alter", "create", "grant", "revoke", "copy", "vacuum", "reindex", "commit", "rollback", "savepoint", "listen", "notify", "unlisten"];
    private static readonly string[] BannedFns = ["pg_sleep", "pg_read_file", "pg_read_binary_file", "pg_ls_dir", "pg_stat_file", "pg_terminate_backend", "pg_cancel_backend", "pg_reload_conf", "pg_rotate_logfile", "set_config", "lo_import", "lo_export", "lo_get", "dblink", "pg_advisory_lock", "pg_advisory_xact_lock", "txid_current", "pg_switch_wal", "query_to_xml", "query_to_json", "pg_logical"];
    private static readonly string[] Secret = ["passwordhash", "stamp", "secret", "apikey", "keyhash"];

    [GeneratedRegex(@"'(?:[^']|'')*'|""(?:[^""]|"""")*""|--[^\n]*|/\*.*?\*/|\$\$.*?\$\$", RegexOptions.Singleline)]
    private static partial Regex Quoted();
    [GeneratedRegex(@"[a-z_][a-z0-9_]*")]
    private static partial Regex Word();

    /// <summary>Kiểm câu lệnh: chỉ một câu SELECT hoặc WITH, không có từ khóa ghi, hàm hệ thống nguy hiểm, cột bí mật.</summary>
    public static void Check(string sql)
    {
        AppError.If(string.IsNullOrWhiteSpace(sql), "Chưa nhập câu truy vấn.");
        AppError.If(sql.Length > 20_000, "Câu truy vấn quá dài.");
        // Bỏ chuỗi và chú thích; tên cột trong ngoặc kép giữ lại để kiểm cột bí mật.
        var names = string.Join(" ", Quoted().Matches(sql).Select(m => m.Value).Where(v => v.StartsWith('"'))).ToLowerInvariant();
        var bare = Quoted().Replace(sql, m => m.Value.StartsWith('"') ? " " + m.Value.Trim('"') + " " : " ").Trim().TrimEnd(';').ToLowerInvariant();
        AppError.If(bare.Contains(';'), "Mỗi báo cáo chỉ được một câu lệnh.");
        var words = Word().Matches(bare).Select(m => m.Value).ToList();
        AppError.If(words.FirstOrDefault() is not ("select" or "with" or "values"), "Câu truy vấn phải bắt đầu bằng SELECT hoặc WITH.");
        if (words.FirstOrDefault(w => Banned.Contains(w)) is { } bad) throw new AppError($"Báo cáo chỉ được đọc dữ liệu, không dùng \"{bad.ToUpperInvariant()}\".");
        if (BannedFns.FirstOrDefault(f => bare.Contains(f)) is { } fn) throw new AppError($"Không dùng hàm hệ thống {fn}.");
        if (Secret.FirstOrDefault(s => words.Contains(s) || names.Contains(s)) is { } col) throw new AppError($"Không đọc được cột bảo mật \"{col}\".");
        AppError.If(words.Contains("pg_authid") || words.Contains("pg_shadow") || words.Contains("pg_user"), "Không đọc được bảng hệ thống.");
    }

    public static List<ReportParam> ParamsOf(string json) { try { return JsonSerializer.Deserialize<List<ReportParam>>(json, Web) ?? []; } catch (JsonException) { return []; } }

    private static object Value(ReportParam p, JsonElement? given, DateOnly today)
    {
        var v = given is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) } g ? g : p.Value ?? default;
        string? s = v.ValueKind switch { JsonValueKind.String => v.GetString(), JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => v.GetRawText(), _ => null };
        switch (p.Type)
        {
            case "date":
                // Giá trị mặc định có thể là today, today-7, month-start...
                if (s is null || s == "") return DBNull.Value;
                if (Rel(s, today) is { } rel) return rel;
                return DateOnly.TryParse(s[..Math.Min(10, s.Length)], System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : throw new AppError($"{p.Label}: ngày không hợp lệ.");
            case "number":
                if (s is null || s == "") return DBNull.Value;
                return decimal.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : throw new AppError($"{p.Label}: số không hợp lệ.");
            case "bool": return s is "true" or "1";
            default: return s is null ? DBNull.Value : s.Cut(500);
        }
    }
    /// <summary>Ngày tương đối: today, today-7, today+30, month-start, month-end, year-start.</summary>
    public static DateOnly? Rel(string s, DateOnly today)
    {
        s = s.Trim().ToLowerInvariant();
        if (s.StartsWith("today")) return int.TryParse(s[5..] is var x && x == "" ? "0" : x, out var k) ? today.AddDays(k) : today;
        return s switch { "month-start" => new DateOnly(today.Year, today.Month, 1), "month-end" => new DateOnly(today.Year, today.Month, 1).AddMonths(1).AddDays(-1), "year-start" => new DateOnly(today.Year, 1, 1), "last-month-start" => new DateOnly(today.Year, today.Month, 1).AddMonths(-1), "last-month-end" => new DateOnly(today.Year, today.Month, 1).AddDays(-1), _ => null };
    }

    private static string Kind(Type t) => t == typeof(bool) ? "bool" : t == typeof(DateOnly) || t == typeof(DateTime) || t == typeof(DateTimeOffset) ? (t == typeof(DateOnly) ? "date" : "time") : t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(decimal) || t == typeof(double) || t == typeof(float) ? "number" : "text";

    public static async Task<object> Run(Ops ops, string sql, List<ReportParam> ps, Dictionary<string, JsonElement>? values)
    {
        Check(sql);
        var (db, me) = (ops.Db, ops.Me);
        var today = await ops.Today();
        var allowed = await db.Properties.Where(p => me.User.Role == Role.Admin || p.IsActive && me.User.PropertyIds.Contains(p.Id)).Select(p => p.Id).ToArrayAsync();
        var conn = (NpgsqlConnection)db.Database.GetDbConnection();
        var opened = conn.State != ConnectionState.Open;
        if (opened) await conn.OpenAsync();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await using var tx = await conn.BeginTransactionAsync(IsolationLevel.RepeatableRead);
            await using (var set = new NpgsqlCommand("SET TRANSACTION READ ONLY; SET LOCAL statement_timeout = 15000; SET LOCAL lock_timeout = 3000;", conn, tx)) await set.ExecuteNonQueryAsync();
            await using var cmd = new NpgsqlCommand($"SELECT * FROM (\n{sql.Trim().TrimEnd(';')}\n) AS report LIMIT {MaxRows + 1}", conn, tx);
            cmd.Parameters.AddWithValue("property", db.Prop);
            cmd.Parameters.Add(new NpgsqlParameter("properties", NpgsqlDbType.Array | NpgsqlDbType.Integer) { Value = allowed });
            cmd.Parameters.AddWithValue("user", me.Id ?? 0);
            cmd.Parameters.AddWithValue("today", today);
            foreach (var p in ps.Where(p => p.Name is not ("property" or "properties" or "user" or "today")))
            {
                var v = Value(p, values?.GetValueOrDefault(p.Name), today);
                cmd.Parameters.Add(new NpgsqlParameter(p.Name, p.Type switch { "date" => NpgsqlDbType.Date, "number" => NpgsqlDbType.Numeric, "bool" => NpgsqlDbType.Boolean, _ => NpgsqlDbType.Text }) { Value = v });
            }
            await using var reader = await cmd.ExecuteReaderAsync();
            var cols = Enumerable.Range(0, reader.FieldCount).Select(i => new { name = reader.GetName(i), type = Kind(Nullable.GetUnderlyingType(reader.GetFieldType(i)) ?? reader.GetFieldType(i)) }).ToList();
            var keys = cols.Select((c, i) => cols.Take(i).Any(x => x.name == c.name) ? $"{c.name}_{i}" : c.name).ToList();
            var rows = new List<Dictionary<string, object?>>();
            while (await reader.ReadAsync() && rows.Count <= MaxRows)
            {
                var row = new Dictionary<string, object?>();
                for (var i = 0; i < cols.Count; i++)
                {
                    var v = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    row[keys[i]] = v switch { DateTime t => t.ToString("yyyy-MM-ddTHH:mm:ss"), DateTimeOffset t => t.ToOffset(Clock.Offset).ToString("yyyy-MM-ddTHH:mm:ssK"), DateOnly d => d.ToString("yyyy-MM-dd"), TimeSpan t => t.ToString(), Array a => string.Join(", ", a.Cast<object>()), _ => v };
                }
                rows.Add(row);
            }
            await reader.CloseAsync();
            await tx.RollbackAsync();
            var cut = rows.Count > MaxRows;
            return new { columns = cols.Select((c, i) => new { key = keys[i], c.name, c.type }), rows = cut ? rows.Take(MaxRows).ToList() : rows, truncated = cut, ms = watch.ElapsedMilliseconds };
        }
        catch (PostgresException e) when (e.SqlState is not (PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected))
        {
            throw new AppError(e.SqlState == PostgresErrorCodes.QueryCanceled ? "Truy vấn chạy quá 15 giây, hãy thu hẹp điều kiện." : $"Lỗi SQL: {e.MessageText}{(e.Position > 0 ? $" (vị trí {e.Position})" : "")}");
        }
        finally { if (opened) await conn.CloseAsync(); }
    }

    private static object View(ReportDef x) => new { x.Id, x.Code, x.Name, x.Group, x.Description, x.Sql, Params = ParamsOf(x.Params), Chart = JsonSerializer.Deserialize<JsonElement>(x.Chart), Columns = JsonSerializer.Deserialize<JsonElement>(x.Columns), x.GroupIds, x.IsActive, x.UpdatedAt, x.UpdatedBy };
    private static bool May(ReportDef x, Me me) => me.Can("dynreport.design") || x.IsActive && (x.GroupIds.Count == 0 || x.GroupIds.Intersect(me.User.GroupIds).Any());

    public static void Map(RouteGroupBuilder api)
    {
        var g = api.MapGroup("/dyn-reports").Needs("dynreport.view");
        g.MapGet("/", async (ResortDb db, Me me) => (await db.ReportDefs.OrderBy(x => x.Group).ThenBy(x => x.Name).ToListAsync()).Where(x => May(x, me)).Select(x => new { x.Id, x.Code, x.Name, x.Group, x.Description, x.IsActive, x.GroupIds, x.UpdatedAt, x.UpdatedBy, Params = ParamsOf(x.Params), Chart = JsonSerializer.Deserialize<JsonElement>(x.Chart) }));
        g.MapGet("/{id:int}", async (int id, ResortDb db, Me me) =>
        {
            var x = await db.ReportDefs.FindAsync(id) ?? throw AppError.NotFound("Báo cáo");
            AppError.If(!May(x, me), "Bạn không được xem báo cáo này.");
            var v = View(x);
            return me.Can("dynreport.design") ? v : new { x.Id, x.Code, x.Name, x.Group, x.Description, Params = ParamsOf(x.Params), Chart = JsonSerializer.Deserialize<JsonElement>(x.Chart), Columns = JsonSerializer.Deserialize<JsonElement>(x.Columns) };
        });
        g.MapPost("/{id:int}/run", async (int id, RunReq r, Ops ops) =>
        {
            var x = await ops.Db.ReportDefs.FindAsync(id) ?? throw AppError.NotFound("Báo cáo");
            AppError.If(!May(x, ops.Me), "Bạn không được xem báo cáo này.");
            return await Run(ops, x.Sql, ParamsOf(x.Params), r.Values);
        });
        g.MapPost("/preview", (PreviewReq r, Ops ops) => Run(ops, r.Sql ?? "", r.Params ?? [], r.Values)).Needs("dynreport.design");
        // Gợi ý khi viết SQL: các bảng và cột của dữ liệu nghiệp vụ, bỏ cột bảo mật.
        g.MapGet("/schema", (ResortDb db) =>
            db.Model.GetEntityTypes().Where(t => t.GetTableName() is { } n && n is not ("Prefs" or "Sequences" or "__EFMigrationsHistory")).OrderBy(t => t.GetTableName())
                .Select(t => new { table = t.GetTableName(), columns = t.GetProperties().Where(p => !Secret.Contains(p.Name.ToLowerInvariant())).Select(p => new { name = p.GetColumnName(), type = (Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType).Name }) })).Needs("dynreport.design");
        g.MapPost("/", (ReportDefReq r, Ops ops) => ops.Run(async () => { var x = new ReportDef(); ops.Db.ReportDefs.Add(x); Fill(x, r, ops.Me); ops.Log("Thêm báo cáo động", x.Name); await ops.Db.SaveChangesAsync(); return new { x.Id }; })).Needs("dynreport.design");
        g.MapPut("/{id:int}", (int id, ReportDefReq r, Ops ops) => ops.Run(async () => { var x = await ops.Db.ReportDefs.FindAsync(id) ?? throw AppError.NotFound("Báo cáo"); Fill(x, r, ops.Me); ops.Log("Sửa báo cáo động", x.Name); })).Needs("dynreport.design");
        g.MapDelete("/{id:int}", (int id, Ops ops) => ops.Run(async () => { var x = await ops.Db.ReportDefs.FindAsync(id) ?? throw AppError.NotFound("Báo cáo"); ops.Db.ReportDefs.Remove(x); ops.Log("Xóa báo cáo động", x.Name); })).Needs("dynreport.design");
    }

    private static void Fill(ReportDef x, ReportDefReq r, Me me)
    {
        Check(r.Sql);
        var ps = r.Params ?? [];
        AppError.If(ps.Any(p => !Word().IsMatch(p.Name ?? "") || Word().Match(p.Name!).Value != p.Name), "Tên tham số chỉ gồm chữ thường không dấu, số và dấu gạch dưới.");
        AppError.If(ps.GroupBy(p => p.Name).Any(g => g.Count() > 1), "Tên tham số bị trùng.");
        (x.Code, x.Name, x.Group, x.Description, x.Sql) = (r.Code.Need("mã báo cáo", 40).ToUpperInvariant(), r.Name.Need("tên báo cáo"), r.Group.Cut(100), r.Description.Cut(1000), r.Sql.Trim());
        x.Params = JsonSerializer.Serialize(ps.Select(p => p with { Label = p.Label.Cut(100) }), Web).Cut(5000);
        x.Chart = r.Chart is { ValueKind: JsonValueKind.Object } c ? c.GetRawText().Cut(1000) : "{}";
        x.Columns = r.Columns is { ValueKind: JsonValueKind.Array } k ? k.GetRawText().Cut(5000) : "[]";
        (x.GroupIds, x.IsActive, x.UpdatedAt, x.UpdatedBy) = (r.GroupIds ?? [], r.IsActive, Clock.UtcNow, me.Name);
    }
}
