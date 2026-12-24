using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Npgsql;
using RuneTrap.Api;
using RuneTrap.Core;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables("RUNETRAP_");       // RUNETRAP_DATABASE and friends, see deploy/.env.example
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(o => { o.TimestampFormat = "O"; o.UseUtcTimestamp = true; });

string database = builder.Configuration["DATABASE"] ?? throw new InvalidOperationException("Set RUNETRAP_DATABASE to a PostgreSQL connection string.");
builder.Services.AddSingleton(NpgsqlDataSource.Create(database));
builder.Services.AddSingleton<Db>();
builder.Services.AddSingleton<Accounts>();
builder.Services.AddSingleton<Seasons>();
builder.Services.AddSingleton<Shop>();
builder.Services.AddSingleton<Hub>();
builder.Services.AddSingleton<Admin>();
builder.Services.AddSingleton<IGoogleLogin, GoogleLogin>();
builder.Services.AddHttpClient<IPlayStore, PlayStore>();
builder.Services.AddHostedService<SeasonClock>();
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Only the reverse proxy in the private Docker network can reach this process.
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
    o.ForwardLimit = 1;
});
int limit = builder.Configuration.GetValue("RATE_LIMIT", 120), loginLimit = builder.Configuration.GetValue("LOGIN_LIMIT", 12);
builder.Services.AddRateLimiter(o =>
{
    static string From(HttpContext c) => c.Connection.RemoteIpAddress?.ToString() ?? "?";
    o.RejectionStatusCode = 429;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(c => RateLimitPartition.GetFixedWindowLimiter(From(c), _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("login", c => RateLimitPartition.GetFixedWindowLimiter(From(c), _ => new FixedWindowRateLimiterOptions { PermitLimit = loginLimit, Window = TimeSpan.FromMinutes(1) }));
});
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 256 * 1024);

var app = builder.Build();
var db = app.Services.GetRequiredService<Db>();
int applied = await db.Migrate(Path.Combine(AppContext.BaseDirectory, "Migrations"));
app.Logger.LogInformation("Database ready, {Count} new migrations", applied);
if (args.Contains("--migrate-only")) return;
await Catalogue.Fill(db);
await app.Services.GetRequiredService<Admin>().Prepare();
await app.Services.GetRequiredService<Seasons>().Current();

app.UseForwardedHeaders();
app.Use(async (context, next) =>
{
    try { await next(context); }
    catch (ApiError e) when (!context.Response.HasStarted)
    {
        context.Response.StatusCode = e.Status;
        await context.Response.WriteAsJsonAsync(new { error = e.Code, message = e.Message });
    }
});
app.Use((context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'";
    return next(context);
});
app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(10), KeepAliveTimeout = TimeSpan.FromSeconds(10) });

app.MapGet("/health", async (Db d) => { await d.Value("select 1", 0); return Results.Ok(new { ok = true, rules = NetConfig.Version }); });

app.MapGet("/v1/config", async (Db d) => new
{
    rules = (int)NetConfig.Version,
    maintenance = await d.Value("select value from game_config where key = 'maintenance'", "false") == "true",
    announcement = await d.Value("select value from game_config where key = 'announcement'", ""),
    balance = await Catalogue.Balance(d)
});

var auth = app.MapGroup("/v1/auth").RequireRateLimiting("login");
auth.MapPost("/guest", (GuestBody b, Accounts a) => a.Guest(b.Id, b.Secret));
auth.MapPost("/register", (UserBody b, Accounts a) => a.Register(b.User, b.Password));
auth.MapPost("/login", (UserBody b, Accounts a) => a.Login(b.User, b.Password));
auth.MapPost("/google", (GoogleBody b, Accounts a) => a.Google(b.IdToken));

// Everything below needs a valid session.
var my = app.MapGroup("/v1").AddEndpointFilter(async (c, next) =>
{
    HttpContext h = c.HttpContext;
    Guid? id = await h.RequestServices.GetRequiredService<Accounts>().Check(h.Request.Headers.Authorization);
    if (id == null) return Results.Json(new { error = "signed_out", message = "Please sign in again." }, statusCode: 401);
    h.Items["account"] = id.Value;
    return await next(c);
});
static Guid Me(HttpContext h) => (Guid)h.Items["account"]!;

my.MapGet("/me", async (HttpContext h, Accounts a, Db d) => new
{
    accountId = Me(h), hero = await a.Character(Me(h)), purchaseTag = Shop.Tag(Me(h)), runes = await d.Value("select runes from currencies where account_id = $1", 0, Me(h)),
    links = await d.All("select provider from account_identities where account_id = $1", r => r.GetString(0), Me(h))
});
my.MapPost("/logout", async (HttpContext h, Accounts a) => { await a.Logout(h.Request.Headers.Authorization!); return Results.Ok(new { ok = true }); });
my.MapPost("/link/google", async (HttpContext h, GoogleBody b, Accounts a) => { await a.LinkGoogle(Me(h), b.IdToken); return new { ok = true }; });
my.MapPost("/link/password", async (HttpContext h, UserBody b, Accounts a) => { await a.LinkPassword(Me(h), b.User, b.Password); return new { ok = true }; });
my.MapDelete("/account", async (HttpContext h, Accounts a) => { await a.Delete(Me(h)); return new { ok = true }; });
my.MapPost("/hero", (HttpContext h, HeroBody b, Accounts a) => a.CreateCharacter(Me(h), b.Name, b.Vocation));
my.MapGet("/save", (HttpContext h, Accounts a) => a.LoadSave(Me(h)));
my.MapPut("/save", async (HttpContext h, SaveBody b, Accounts a) => new { revision = await a.StoreSave(Me(h), b.Revision, b.Data) });

my.MapGet("/season", (HttpContext h, Seasons s) => s.Status(Me(h), DateTime.UtcNow));
my.MapGet("/rankings/{category}", (HttpContext h, string category, int? vocation, Seasons s) => s.Rankings(Me(h), category, vocation ?? -1));
my.MapGet("/hall", (Seasons s) => s.HallOfFame());
my.MapGet("/matches", (HttpContext h, Db d) => MatchBook.History(d, Me(h)));
my.MapPost("/pass/buy", async (HttpContext h, Seasons s) => { await s.BuyPass(Me(h)); return new { ok = true }; });
my.MapPost("/pass/claim", async (HttpContext h, ClaimBody b, Seasons s) => { await s.ClaimPass(Me(h), b.Tier, b.Premium); return new { ok = true }; });
my.MapGet("/rewards", (HttpContext h, Db d) => Rewards.Waiting(d, Me(h)));
my.MapPost("/rewards/confirm", async (HttpContext h, IdsBody b, Db d) => { await Rewards.Confirm(d, Me(h), b.Ids ?? []); return new { ok = true }; });

my.MapGet("/shop", (HttpContext h, Shop s) => s.Catalog(Me(h)));
my.MapPost("/shop/look", async (HttpContext h, LookBody b, Shop s) => new { runes = await s.BuyLook(Me(h), b.Id) });
my.MapPost("/purchases/google", (HttpContext h, PurchaseBody b, Shop s) => s.Redeem(Me(h), b.Sku, b.Token));
my.MapGet("/purchases", (HttpContext h, Shop s) => s.History(Me(h)));

app.Map("/v1/play", async (HttpContext h, Accounts a, Hub hub) =>
{
    if (!h.WebSockets.IsWebSocketRequest) { h.Response.StatusCode = 400; return; }
    Guid? id = await a.Check(h.Request.Headers.Authorization);
    if (id == null) { h.Response.StatusCode = 401; return; }
    Hero? hero = await a.Character(id.Value);
    if (hero == null) { h.Response.StatusCode = 409; return; }
    using var socket = await h.WebSockets.AcceptWebSocketAsync();
    await hub.Serve(socket, id.Value, hero, h.Request.Query["mode"].ToString(), h.Request.Query["arg"].ToString(), h.RequestAborted);
});

app.Services.GetRequiredService<Admin>().Map(app);
app.Run();

record GuestBody(string? Id, string? Secret);
record UserBody(string? User, string? Password);
record GoogleBody(string? IdToken);
record HeroBody(string? Name, int Vocation);
record SaveBody(long Revision, Dictionary<string, int>? Data);
record ClaimBody(int Tier, bool Premium);
record IdsBody(long[]? Ids);
record LookBody(int Id);
record PurchaseBody(string? Sku, string? Token);

public partial class Program;

static class Catalogue
{
    // Copies names and prices from the game rules into the catalogue tables, so SQL and the dashboard can use them.
    public static async Task Fill(Db db)
    {
        await db.Tx(async q =>
        {
            foreach (Cosmetic c in Cosmetics.All)
                await q.Exec("insert into cosmetics values ($1, $2, $3, $4, $5) on conflict (id) do update set kind = excluded.kind, name = excluded.name, gold = excluded.gold, runes = excluded.runes", (short)c.Id, c.Kind.ToString(), c.Name, c.Gold, c.Runes);
            for (int i = 0; i < Achievement.All.Length; i++)
                await q.Exec("insert into achievements values ($1, $2, $3, $4) on conflict (id) do update set name = excluded.name, stat = excluded.stat, need = excluded.need", (short)i, Achievement.All[i].Name, (short)Achievement.All[i].Stat, Achievement.All[i].Need);
            async Task Add(string id, string name, string kind) => await q.Exec("insert into missions(id, name, kind) values ($1, $2, $3) on conflict (id) do update set name = excluded.name", id, name, kind);
            for (int i = 0; i < Missions.All.Length; i++) await Add("campaign." + i, Missions.All[i].Name, "campaign");
            for (int i = 0; i < Season.Trials.Length; i++) await Add("trial." + i, Season.Trials[i].Name, "trial");
            await Add("defense", Season.Defense.Name, "defense");
            await Add("hunt", "Weekly boss hunt", "hunt");
            return 0;
        });
        RuneTrap.Core.Balance.Apply(await Balance(db));
    }

    public static async Task<Dictionary<string, float>> Balance(Db db) =>
        (await db.All("select key, value from game_config where key like 'balance.%'", r => (Key: r.GetString(0)[8..], Value: r.GetString(1))))
        .ToDictionary(p => p.Key, p => float.Parse(p.Value, System.Globalization.CultureInfo.InvariantCulture));
}
