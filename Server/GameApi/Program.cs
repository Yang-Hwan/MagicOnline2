using System.Security.Claims;
using System.Text.Json;
using System.Threading.RateLimiting;
using MagicOnline.GameApi;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;
using Npgsql;
using MagicOnline.MatchSettlement;
using Assets.Scripts.Prack.BackSys.GameData;
using MagicOnline.GameApi.Admin;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<SocialAuth>();
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true);
if (!builder.Environment.IsDevelopment() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PORT")))
    throw new InvalidOperationException("Local server requires ASPNETCORE_ENVIRONMENT=Development. Configure PORT for deployment.");
if (Environment.GetEnvironmentVariable("PORT") is { } port) builder.WebHost.UseUrls("http://0.0.0.0:" + int.Parse(port));
var connectionString = builder.Configuration.GetConnectionString("GameDb") ?? throw new InvalidOperationException("Configure ConnectionStrings:GameDb with dotnet user-secrets or ConnectionStrings__GameDb.");
builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<Database>(); builder.Services.AddSingleton<Accounts>(); builder.Services.AddSingleton<GameData>();
builder.Services.AddSingleton<Attendance>();
builder.Services.AddSingleton<Mailbox>();
builder.Services.AddSingleton<ServiceOperations>();
builder.Services.AddSingleton<OperationMessages>();
builder.Services.AddSingleton<MessageBatches>();
builder.Services.AddHostedService<BatchWorker>();
builder.Services.AddSingleton<IPushGateway,FirebaseGateway>();
builder.Services.AddSingleton<PushDelivery>();
builder.Services.AddHostedService<PushWorker>();
builder.Services.AddSingleton<SupportTickets>();
builder.Services.AddHostedService<MagicOnline.GameApi.Pages.PrivacyExpiry>();
builder.Services.AddSingleton<Friends>();
builder.Services.AddSingleton<Guilds>();
builder.Services.AddSingleton<GuildLeague>();
builder.Services.AddSingleton<PlayerRanking>();
builder.Services.AddHostedService<GuildLeagueMaintenance>();
builder.Services.AddSingleton<ShopPurchases>();
builder.Services.AddSingleton<ShopImages>();
builder.Services.AddSingleton<ShopEquipment>();
builder.Services.AddSingleton<MatchEquipment>();
builder.Services.AddSingleton<MatchPlayerInformation>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<BustSupport>();
builder.Services.AddSingleton<ISettlementStore, PostgresSettlementStore>();
builder.Services.AddSingleton<IServerClock, ServerClock>();
builder.Services.AddSingleton<SettlementService>(); builder.Services.AddSingleton<Matches>();
builder.Services.AddHostedService<MatchMaintenance>();
builder.Services.ConfigureHttpJsonOptions(o => {
    o.SerializerOptions.IncludeFields = true;
    o.SerializerOptions.PropertyNamingPolicy = null;
    o.SerializerOptions.UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow;
});
builder.Services.AddAuthentication("Session").AddScheme<AuthenticationSchemeOptions, SessionAuthentication>("Session", null);
builder.Services.AddAuthorization();
AdminSecurity.Add(builder);
builder.Services.AddRateLimiter(o => {
    o.RejectionStatusCode = 429;
    o.AddPolicy("privacy", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Request.Method + ":" + context.Connection.RemoteIpAddress,
        _ => new FixedWindowRateLimiterOptions {
            PermitLimit = HttpMethods.IsPost(context.Request.Method) ? 8 : 60,
            Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy("admin-login", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
var app = builder.Build();
app.Use(async (context, next) => {
    bool admin = context.Request.Path.StartsWithSegments("/admin") || context.Request.Path.StartsWithSegments("/api/admin");
    if (admin)
    {
        if (!AdminSecurity.Enabled(app.Environment, app.Configuration)) { context.Response.StatusCode = 404; return; }
        bool imageEditor = context.Request.Path.StartsWithSegments("/admin/charts/shop/edit");
        context.Response.Headers.ContentSecurityPolicy = imageEditor
            ? "default-src 'self'; style-src 'self'; script-src 'self'; img-src 'self' blob:; form-action 'self'; frame-ancestors 'none'; base-uri 'self'; object-src 'none'"
            : "default-src 'self'; style-src 'self'; script-src 'none'; img-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'self'";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
    }
    await next();
});
app.Use(async (context, next) => {
    context.Response.Headers.CacheControl = "no-store";
    try { await next(); }
    catch (ApiFault e) when (e.Status == 503 && e.Message == "Maintenance")
    {
        context.Response.StatusCode = e.Status;
        context.Response.Headers.RetryAfter = "30";
        await context.Response.WriteAsJsonAsync(new { Code = e.Message, RetryAfterSeconds = 30 });
    }
    catch (ApiFault e) { context.Response.StatusCode = e.Status; await context.Response.WriteAsJsonAsync(new { Code = e.Message }); }
    catch (BadHttpRequestException e) { context.Response.StatusCode = e.StatusCode; await context.Response.WriteAsJsonAsync(new { Code = "InvalidRequest" }); }
    catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation || e.SqlState == PostgresErrorCodes.CheckViolation || e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
    { context.Response.StatusCode = 409; await context.Response.WriteAsJsonAsync(new { Code = "DataConflict" }); }
    catch (Exception e) when (e is ArgumentException or InvalidOperationException or KeyNotFoundException or UnauthorizedAccessException)
    {
        // Log diagnostic locations, never credentials, cookies, request bodies or exception messages.
        if (e is InvalidOperationException)
            app.Logger.LogError("Request rejected: {Type}; Path={Path}; Scheme={Scheme}; ForwardedHeadersEnabled={ForwardedHeadersEnabled}; HttpsForwarded={HttpsForwarded}; Stack={Stack}",
                e.GetType().Name, context.Request.Path, context.Request.Scheme,
                builder.Configuration["FORWARDEDHEADERS_ENABLED"] ?? Environment.GetEnvironmentVariable("ASPNETCORE_FORWARDEDHEADERS_ENABLED") ?? "unset",
                context.Request.Headers["X-Forwarded-Proto"].ToString().Equals("https", StringComparison.OrdinalIgnoreCase), e.StackTrace);
        context.Response.StatusCode = e is UnauthorizedAccessException ? 403 : e is KeyNotFoundException ? 404 : 409;
        await context.Response.WriteAsJsonAsync(new { Code = "RequestRejected" });
    }
    catch (Exception e)
    {
        if (e is PostgresException pg) app.Logger.LogError("Database request failed: {SqlState}, {Message}", pg.SqlState, pg.MessageText);
        else app.Logger.LogError("Request failed ({Type})", e.GetType().Name);
        context.Response.StatusCode = 500; await context.Response.WriteAsJsonAsync(new { Code = "ServerError" });
    }
});
app.UseStaticFiles();
app.UseRateLimiter(); app.UseAuthentication(); app.UseAuthorization();
app.Use(ServiceOperations.CheckLogin);
ServiceOperations.Map(app);
OperationMessages.Map(app);
PushDelivery.Map(app);
SupportTickets.Map(app);
AdminSecurity.Map(app);
SocialAuth.Map(app);
Friends.Map(app);
Guilds.Map(app);
GuildLeague.Map(app);
ShopCatalog.Map(app);
ShopImages.Map(app);
ShopPurchases.Map(app);
ShopEquipment.Map(app);
MatchEquipment.Map(app);
MatchPlayerInformation.Map(app);
app.MapGet("/health", async (Database db) => {
    await using var cmd = db.Source.CreateCommand("SELECT checksum FROM schema_migrations WHERE name='033_local_cue_catalog_20261208.sql'");
    var cueCatalogRevision=await cmd.ExecuteScalarAsync() as string;
    return Results.Ok(new { Ok = true, Database = "Connected", ApiVersion = 1, MatchProtocolVersion = MatchRulesContract.CurrentVersion, CueCatalogRevision=cueCatalogRevision });
});
app.MapGet("/api/match-protocol", ChristmasSettings.Protocol).RequireAuthorization();
app.MapPost("/api/auth/register", (Credentials input, Accounts accounts) => accounts.Register(input)).RequireRateLimiting("auth");
app.MapPost("/api/auth/guest", (GuestInput input, Accounts accounts, HttpRequest request) =>
    accounts.Guest(input,request.Headers["X-Game-Restore"]=="1")).RequireRateLimiting("auth");
app.MapPost("/api/auth/guest/link", (ClaimsPrincipal user, GuestLink input, Accounts accounts) =>
    accounts.LinkGuest(UserId(user), Guid.Parse(user.FindFirstValue("session")!), input)).RequireAuthorization().RequireRateLimiting("auth");
app.MapPost("/api/me/stages/sync", (ClaimsPrincipal user, StageChanges input, Database db) =>
    StageProgress.Sync(db, UserId(user), input)).RequireAuthorization();
app.MapPost("/api/auth/login", (Credentials input, Accounts accounts) => accounts.Login(input)).RequireRateLimiting("auth");
app.MapPost("/api/auth/refresh", (TokenInput input, Accounts accounts, HttpRequest request) =>
    accounts.Refresh(input.RefreshToken,request.Headers["X-Game-Restore"]=="1")).RequireRateLimiting("auth");
app.MapPost("/api/me/device", (ClaimsPrincipal user, DeviceReport report, Database db) =>
    report.Record(db,UserId(user),Guid.Parse(user.FindFirstValue("session")!))).RequireAuthorization();
app.MapPost("/api/auth/logout", async (ClaimsPrincipal user, Accounts accounts) => { await accounts.Logout(Guid.Parse(user.FindFirstValue("session")!)); return Results.NoContent(); }).RequireAuthorization();
app.MapGet("/api/me", (ClaimsPrincipal user, GameData data) => data.Profile(UserId(user))).RequireAuthorization();
var seriesApi = app.MapGroup("/api/user-series").RequireAuthorization();
seriesApi.MapGet("", (ClaimsPrincipal user, Database db) => UserSeriesStore.List(db,UserId(user)));
seriesApi.MapGet("/{id:guid}", (Guid id, ClaimsPrincipal user, Database db) => UserSeriesStore.Read(db,UserId(user),id));
seriesApi.MapPost("", (Assets.Scripts.Prack.BackSys.GameData.MissionSeries input, ClaimsPrincipal user, Database db) =>
    UserSeriesStore.Save(db,UserId(user),input)).RequireRateLimiting("auth");
seriesApi.MapPost("/order", (Assets.Scripts.Prack.BackSys.GameData.SeriesOrder input, ClaimsPrincipal user, Database db) =>
    UserSeriesStore.Sort(db,UserId(user),input));
seriesApi.MapPost("/{id:guid}/{action}",(Guid id,string action,Assets.Scripts.Prack.BackSys.GameData.SeriesAction input,
    ClaimsPrincipal user,Database db)=>UserSeriesStore.Act(db,UserId(user),id,action,input));
seriesApi.MapPost("/blocks/{author:guid}",(Guid author,Assets.Scripts.Prack.BackSys.GameData.SeriesAction input,
    ClaimsPrincipal user,Database db)=>UserSeriesStore.Block(db,UserId(user),author,input.Value));
app.MapGet("/api/rankings", (ClaimsPrincipal user, PlayerRanking ranking, TimeProvider clock,
    string? period, string? ball, int? limit) =>
    ranking.Board(period ?? "weekly", ball ?? "all", limit ?? 100, UserId(user), clock.GetUtcNow())).RequireAuthorization();
app.MapPost("/api/me/bust-support", async (ClaimsPrincipal user, BustSupport support, GameData data) => { var id = UserId(user); var result = await support.CheckResult(id); return new { result.Granted, result.Remaining, Profile = await data.Profile(id) }; }).RequireAuthorization();
app.MapPatch("/api/me/profile", async (ClaimsPrincipal user, ProfileEdit edit, GameData data) => { await data.EditProfile(UserId(user), edit); return await data.Profile(UserId(user)); }).RequireAuthorization();
app.MapGet("/api/players/{id:guid}", async (Guid id, GameData data) => {
    var p = await data.Profile(id);
    return new { p.InDate, p.NickName, p.AvatarIdx, p.LvVel, p.Coin, p.Ball_4_Win, p.Ball_4_Lose, p.Ball_4_Draw, p.Ball_3_Win, p.Ball_3_Lose, p.Ball_3_Draw };
}).RequireAuthorization();
app.MapGet("/api/charts/{name}", (string name, GameData data) => data.Chart(name)).RequireAuthorization();
app.MapGet("/api/me/attendance", (ClaimsPrincipal user, Attendance attendance) => attendance.Status(UserId(user))).RequireAuthorization();
app.MapPost("/api/me/attendance", (ClaimsPrincipal user, Attendance attendance) => attendance.CheckIn(UserId(user))).RequireAuthorization();
app.MapGet("/api/me/mail", (ClaimsPrincipal user, Mailbox mail) => mail.List(UserId(user))).RequireAuthorization();
app.MapPost("/api/me/mail/claim-all", (ClaimsPrincipal user, Mailbox mail) => mail.Claim(UserId(user),null)).RequireAuthorization();
app.MapPost("/api/me/mail/{id:long}/claim", (long id, ClaimsPrincipal user, Mailbox mail) => mail.Claim(UserId(user),id)).RequireAuthorization();
app.MapGet("/api/me/history", (ClaimsPrincipal user, Matches matches) => matches.History(UserId(user))).RequireAuthorization();
app.MapPost("/api/matches", async (ClaimsPrincipal user, MatchRegistration input, Matches matches) => new { MatchId = await matches.Register(UserId(user), input) }).RequireAuthorization();
app.MapPost("/api/matches/check-availability", async (ClaimsPrincipal user, Matches matches) =>
{
    await matches.CheckAvailability(UserId(user));
    return Results.NoContent();
}).RequireAuthorization();
app.MapPost("/api/matches/prepare", async (ClaimsPrincipal user, MatchRegistration input, Matches matches) => new { MatchId = await matches.Register(UserId(user), input, requireTableEntry: true) }).RequireAuthorization();
app.MapPost("/api/matches/{id}/entered", (string id, ClaimsPrincipal user, SettlementService service) => new { Playing = service.EnterTable(id, UserId(user).ToString()) }).RequireAuthorization();
app.MapPost("/api/matches/{id}/cancel-preparation", (string id, ClaimsPrincipal user, SettlementService service) => new { Cancelled = service.CancelPreparation(id, UserId(user).ToString()) }).RequireAuthorization();
app.MapGet("/api/matches/{id}", (string id, ClaimsPrincipal user, Matches matches) => matches.Status(id, UserId(user))).RequireAuthorization();
app.MapPost("/api/matches/{id}/ready", (string id, ClaimsPrincipal user, MatchReady input, Matches matches) => new { Playing = matches.Ready(id, UserId(user), input) }).RequireAuthorization();
app.MapPost("/api/matches/{id}/heartbeat", (string id, ClaimsPrincipal user, SettlementService service) => { service.Heartbeat(id, UserId(user).ToString()); return Results.NoContent(); }).RequireAuthorization();
app.MapPost("/api/matches/{id}/result", (string id, ResultReport report, ClaimsPrincipal user, SettlementService service) => Results.Ok(service.ConfirmResult(id, UserId(user).ToString(), report))).RequireAuthorization();
app.MapPost("/api/matches/{id}/coins", (string id, CoinCheckpoint report, ClaimsPrincipal user, SettlementService service) => Results.Ok(service.CheckpointCoins(id, UserId(user).ToString(), report))).RequireAuthorization();
app.MapPost("/api/matches/{id}/surrender", (string id, ClaimsPrincipal user, SettlementService service) => Results.Ok(service.Surrender(id, UserId(user).ToString()))).RequireAuthorization();
app.MapPost("/api/matches/{id}/disconnect", (string id, ClaimsPrincipal user, SettlementService service) => Results.Ok(service.EvaluateDisconnect(id, UserId(user).ToString()))).RequireAuthorization();
await app.Services.GetRequiredService<Database>().Migrate();
if (args.Contains("--create-admin"))
{
    Environment.ExitCode = await AdminBootstrap.Run(app.Services.GetRequiredService<AdminAccounts>());
    await app.DisposeAsync();
    return;
}
if (!args.Contains("--migrate-only"))
{
    try {
        await app.Services.GetRequiredService<PlayerRanking>().LogStartup(app.Services.GetRequiredService<GameData>(), app.Logger);
    } catch (Exception ex) {
        app.Logger.LogWarning(ex, "Player ranking startup check failed");
    }
    await app.RunAsync();
}
static Guid UserId(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
