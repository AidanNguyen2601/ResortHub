using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Resort.Api.Core;
using Resort.Api.Data;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Resort.Tests;

/// <summary>Chạy trên PostgreSQL thật. Đặt TEST_PG nếu máy chủ khác mặc định; mỗi lần chạy dùng một CSDL riêng rồi xóa.</summary>
public class App : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Demo@12345";
    private readonly string _cs = (Environment.GetEnvironmentVariable("TEST_PG") ?? "Host=localhost;Username=resort;Password=resort") + $";Database=resort_test_{Guid.NewGuid():N}";
    private readonly Dictionary<string, HttpClient> _clients = [];

    protected override void ConfigureWebHost(IWebHostBuilder b)
    {
        b.UseSetting("ConnectionStrings:Resort", _cs);
        b.UseSetting("Jwt:Key", "test-key-test-key-test-key-test-key-1234");
        b.UseSetting("Seed:AdminPassword", Password);
        b.UseSetting("Seed:DemoPassword", Password);
        b.UseSetting("Seed:DemoDays", "2");
        b.UseSetting("Storage:Path", Path.Combine(Path.GetTempPath(), "resort-test"));
    }
    public async Task<HttpClient> As(string user, int? property = null)
    {
        var key = $"{user}/{property}";
        if (_clients.TryGetValue(key, out var c)) return c;
        c = CreateClient();
        var r = await c.PostAsJsonAsync("/api/auth/login", new { userName = user, password = Password });
        r.EnsureSuccessStatusCode();
        c.DefaultRequestHeaders.Authorization = new("Bearer", (await r.Json()).GetProperty("token").GetString());
        if (property is { } p) c.DefaultRequestHeaders.Add("X-Property", p.ToString());
        return _clients[key] = c;
    }
    /// <summary>Gọi thẳng nghiệp vụ với một người dùng, ở một cơ sở, tại một thời điểm.</summary>
    public async Task<T> Do<T>(string user, int property, Func<Ops, ResortDb, Task<T>> act, DateTimeOffset? at = null)
    {
        using var s = Services.CreateScope();
        var (db, me, ops) = (s.ServiceProvider.GetRequiredService<ResortDb>(), s.ServiceProvider.GetRequiredService<Me>(), s.ServiceProvider.GetRequiredService<Ops>());
        me.User = await db.Users.FirstAsync(u => u.UserName == user);
        me.Grants = await Perms.Of(db, me.User);
        db.Prop = property;
        Clock.Freeze(at);
        try { return await ops.Run(() => act(ops, db)); } finally { Clock.Freeze(null); }
    }
    public Task Do(string user, int property, Func<Ops, ResortDb, Task> act, DateTimeOffset? at = null) => Do(user, property, async (o, d) => { await act(o, d); return 0; }, at);
    public Task InitializeAsync() { _ = Server; return Task.CompletedTask; }
    async Task IAsyncLifetime.DisposeAsync() { using (var s = Services.CreateScope()) await s.ServiceProvider.GetRequiredService<ResortDb>().Database.EnsureDeletedAsync(); await base.DisposeAsync(); }
}

public static class Ext
{
    public static async Task<JsonElement> Json(this HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();
    public static async Task<JsonElement> Get(this HttpClient c, string url) { var r = await c.GetAsync("/api" + url); Assert.True(r.IsSuccessStatusCode, $"{url}: {(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}"); return await r.Json(); }
    public static async Task<JsonElement> Post(this HttpClient c, string url, object? body = null)
    {
        var r = await c.PostAsJsonAsync("/api" + url, body ?? new { });
        var text = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{url}: {(int)r.StatusCode} {text}");
        return text == "" ? default : JsonDocument.Parse(text).RootElement;
    }
    public static async Task Fail(this HttpClient c, string url, object? body, HttpStatusCode code, string? text = null)
    {
        var r = await c.PostAsJsonAsync("/api" + url, body ?? new { });
        var got = await r.Content.ReadAsStringAsync();
        Assert.True(r.StatusCode == code, $"{url}: {(int)r.StatusCode} {got}");
        if (text is not null) Assert.Contains(text, JsonDocument.Parse(got).RootElement.GetProperty("message").GetString());
    }
    public static int Id(this JsonElement e) => e.GetProperty("id").GetInt32();
    public static string Str(this JsonElement e, string p) => e.GetProperty(p).GetString()!;
    public static decimal Num(this JsonElement e, string p) => e.GetProperty(p).GetDecimal();
}
