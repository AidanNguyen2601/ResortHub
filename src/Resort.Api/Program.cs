using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.IdentityModel.Tokens;
using Resort.Api.Core;
using Resort.Api.Data;
using Resort.Api.Modules;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("vi-VN"); // số trong thông báo: 1.000.000
var builder = WebApplication.CreateBuilder(args);
var key = builder.Configuration["Jwt:Key"];
if (key is null || key.Length < 32) throw new InvalidOperationException("Cần cấu hình Jwt:Key từ 32 ký tự trở lên.");

builder.Services.AddDbContext<ResortDb>(o => o
    .UseNpgsql(builder.Configuration.GetConnectionString("Resort"), n => n.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
    .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)));
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
builder.Services.AddScoped<Me>();
builder.Services.AddHttpClient("payhub");
builder.Services.AddSingleton<PayHubGate>();
builder.Services.AddScoped<Ops>();
builder.Services.AddHostedService<Housekeeper>();
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    o.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 12 * 1024 * 1024);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.OnRejected = async (c, ct) => await c.HttpContext.Response.WriteAsJsonAsync(new { message = c.HttpContext.Request.Headers["X-Lang"] == "en" ? "Too many requests. Please wait a minute." : "Thao tác quá nhanh, vui lòng đợi một phút." }, ct);
    o.AddPolicy("public", c => RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString() ?? "", _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new() { ValidIssuer = "resort", ValidAudience = "resort", RoleClaimType = "role", IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), ClockSkew = TimeSpan.FromMinutes(1) };
    o.Events = new JwtBearerEvents
    {
        // Đối chiếu ở mỗi yêu cầu: khóa tài khoản, đổi mật khẩu, trả phòng có hiệu lực ngay.
        OnTokenValidated = async ctx =>
        {
            var sp = ctx.HttpContext.RequestServices;
            var (db, me, who) = (sp.GetRequiredService<ResortDb>(), sp.GetRequiredService<Me>(), ctx.Principal!);
            if (who.IsInRole("Guest"))
            {
                var ok = int.TryParse(who.FindFirst("rid")?.Value, out var rid);
                var res = ok ? await db.Reservations.IgnoreQueryFilters().AsNoTracking().Where(r => r.Id == rid).Select(r => new { r.PropertyId, r.Status, r.Secret, r.Departure }).FirstOrDefaultAsync() : null;
                if (res is null || res.Secret.ToString("N") != who.FindFirst("stamp")?.Value || res.Departure.AddDays(30) < Clock.Today) { ctx.Fail("expired"); return; }
                (me.ReservationId, db.Prop) = (rid, res.PropertyId);
                return;
            }
            var user = int.TryParse(who.FindFirst("uid")?.Value, out var id) ? await db.Users.FindAsync(id) : null;
            if (user is null || !user.IsActive || user.Stamp.ToString() != who.FindFirst("stamp")?.Value || user.Role.ToString() != who.FindFirst("role")?.Value) { ctx.Fail("expired"); return; }
            me.User = user;
            me.Grants = await Perms.Of(db, user);
            var asked = int.TryParse(ctx.HttpContext.Request.Headers["X-Property"], out var p) ? p : 0;
            var allowed = await db.Properties.Where(x => user.Role == Role.Admin || x.IsActive && user.PropertyIds.Contains(x.Id)).OrderBy(x => x.Id).Select(x => x.Id).ToListAsync();
            db.Prop = allowed.Contains(asked) ? asked : allowed.FirstOrDefault();
        }
    };
});
builder.Services.AddAuthorization();
builder.Services.AddHealthChecks();
builder.Services.AddResponseCompression(o => o.EnableForHttps = true);

var app = builder.Build();
using (var scope = app.Services.CreateScope()) await Seed.RunAsync(scope.ServiceProvider, app.Configuration, app.Logger);

app.UseResponseCompression();
app.Use((ctx, next) =>
{
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    ctx.Response.Headers.XFrameOptions = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "same-origin";
    return next(ctx);
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.Use(Errors.Handle);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

PublicApi.Map(app.MapGroup("/api/public").AllowAnonymous().RequireRateLimiting("public"));
OtaApi.Map(app.MapGroup("/api/ota").AllowAnonymous());
GuestApi.Map(app.MapGroup("/api/guest").RequireAuthorization(p => p.RequireRole("Guest")));

PayHubLink.Map(app);

var api = app.MapGroup("/api").RequireAuthorization(p => p.RequireRole(Enum.GetNames<Role>()));
api.AddEndpointFilter(async (ctx, next) =>
{
    var http = ctx.HttpContext;
    var (sp, auth) = (http.RequestServices, http.Request.Path.StartsWithSegments("/api/auth"));
    var (me, db) = (sp.GetRequiredService<Me>(), sp.GetRequiredService<ResortDb>());
    if (me.User.MustChangePassword && !auth) throw new AppError("Hãy đổi mật khẩu trước khi sử dụng.", 403);
    if (me.Id is not null && db.Prop == 0 && !auth) throw new AppError("Tài khoản chưa được giao cơ sở nào.", 403);
    // Quyền theo tính năng: phải có đủ mọi khóa gắn ở nhóm và ở API.
    var needs = http.GetEndpoint()?.Metadata.GetOrderedMetadata<NeedAttribute>() ?? [];
    if (needs.FirstOrDefault(n => !me.Can(n.Key)) is { } missing)
    {
        if (me.Id is not null) await AuditTrail.Denied(db, me, http, missing.Key);
        throw new AppError($"Bạn chưa được cấp quyền: {Perms.NameOf(missing.Key)}.", 403);
    }
    var result = await next(ctx);
    if (me.Id is not null && !auth && !http.Request.Path.StartsWithSegments("/api/me") && !HttpMethods.IsGet(http.Request.Method) && http.Response.StatusCode < 400 && result is not IStatusCodeHttpResult { StatusCode: >= 400 }) await AuditTrail.Write(db, me, http, needs, ctx.Arguments);
    return result;
});
Users.Map(api);
Setup.Map(api);
Booking.Map(api);
Billing.Map(api);
Care.Map(api);
Dining.Map(api);
Stock.Map(api);
Leisure.Map(api);
Reports.Map(api);
Files.Map(app, api);
Access.Map(api);
DynReports.Map(api);
app.MapHealthChecks("/health").AllowAnonymous();
app.Map("/api/{**rest}", () => Results.NotFound(new { message = "Không tìm thấy." })).AllowAnonymous();
app.MapFallbackToFile("index.html").AllowAnonymous();
app.Run();

public partial class Program;
