using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RuneTrap.Api;
using RuneTrap.Core;
using Xunit;

namespace RuneTrap.Tests;

public class FakeGoogle : IGoogleLogin
{
    public bool Enabled => true;
    public Task<string> Subject(string idToken) => Task.FromResult(idToken.StartsWith("good-") ? idToken[5..] : null);
}

public class FakePlay : IPlayStore
{
    public readonly Dictionary<string, PlayPurchase> Known = new();
    public readonly List<string> Consumed = new();
    public readonly List<VoidedPurchase> Void = new();
    public bool Enabled => true;
    public Task<PlayPurchase> Get(string sku, string token) => Task.FromResult(Known.TryGetValue(token, out var p) ? p : new PlayPurchase(PlayState.Unknown, "", null, false));
    public Task<bool> Consume(string sku, string token) { Consumed.Add(token); return Task.FromResult(true); }
    public Task<List<VoidedPurchase>> Voided() => Task.FromResult(Void.ToList());
}

// These tests need a real, empty PostgreSQL. GitHub Actions starts one; RUNETRAP_DATABASE says where it is.
public class Server : WebApplicationFactory<Program>
{
    public readonly FakePlay Play = new();
    protected override void ConfigureWebHost(IWebHostBuilder b)
    {
        Environment.SetEnvironmentVariable("RUNETRAP_ADMIN_USER", "boss");
        Environment.SetEnvironmentVariable("RUNETRAP_ADMIN_PASSWORD", "a-long-test-password");
        Environment.SetEnvironmentVariable("RUNETRAP_RATE_LIMIT", "100000");
        Environment.SetEnvironmentVariable("RUNETRAP_LOGIN_LIMIT", "100000");
        b.ConfigureTestServices(s => { s.AddSingleton<IGoogleLogin, FakeGoogle>(); s.AddSingleton<IPlayStore>(Play); });
    }
}

public class ApiTests(Server server) : IClassFixture<Server>
{
    class Player { public HttpClient Http; public string Token; public Guid Id; public string GuestId, Secret; }
    static int names;

    async Task<Player> Guest(int vocation = -1)
    {
        HttpClient h = server.CreateClient();
        JsonElement j = await Json(await h.PostAsJsonAsync("/v1/auth/guest", new { }));
        var p = new Player { Http = h, Token = j.GetProperty("token").GetString(), Id = j.GetProperty("accountId").GetGuid(), GuestId = j.GetProperty("guestId").GetString(), Secret = j.GetProperty("guestSecret").GetString() };
        h.DefaultRequestHeaders.Authorization = new("Bearer", p.Token);
        if (vocation >= 0) (await h.PostAsJsonAsync("/v1/hero", new { name = "Hero" + Interlocked.Increment(ref names) + "x" + Random.Shared.Next(1000000), vocation })).EnsureSuccessStatusCode();
        return p;
    }

    static async Task<JsonElement> Json(HttpResponseMessage r)
    {
        string text = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {text}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    T Service<T>() => server.Services.GetRequiredService<T>();

    [Fact]
    public async Task Nothing_private_opens_without_a_session()
    {
        HttpClient h = server.CreateClient();
        foreach (string path in new[] { "/v1/me", "/v1/save", "/v1/shop", "/v1/season", "/v1/rankings/pvp", "/admin/api/status", "/admin/api/players" }) Assert.Equal(HttpStatusCode.Unauthorized, (await h.GetAsync(path)).StatusCode);
        Assert.True((await h.GetAsync("/health")).IsSuccessStatusCode);
        Assert.True((await h.GetAsync("/admin/index.html")).IsSuccessStatusCode);
    }

    [Fact]
    public async Task A_guest_comes_back_and_can_link_google_to_recover_the_account()
    {
        Player p = await Guest(1);
        HttpClient h = server.CreateClient();
        Assert.Equal(p.Id, (await Json(await h.PostAsJsonAsync("/v1/auth/guest", new { id = p.GuestId, secret = p.Secret }))).GetProperty("accountId").GetGuid());
        Assert.Equal(HttpStatusCode.Unauthorized, (await h.PostAsJsonAsync("/v1/auth/guest", new { id = p.GuestId, secret = "wrong" })).StatusCode);
        string sub = "good-" + Guid.NewGuid();
        await Json(await p.Http.PostAsJsonAsync("/v1/link/google", new { idToken = sub }));
        Assert.Equal(p.Id, (await Json(await h.PostAsJsonAsync("/v1/auth/google", new { idToken = sub }))).GetProperty("accountId").GetGuid());
        Assert.Equal(HttpStatusCode.Unauthorized, (await h.PostAsJsonAsync("/v1/auth/google", new { idToken = "forged" })).StatusCode);
        Player other = await Guest();
        Assert.Equal(HttpStatusCode.Conflict, (await other.Http.PostAsJsonAsync("/v1/link/google", new { idToken = sub })).StatusCode);
    }

    [Fact]
    public async Task Registration_login_and_logout()
    {
        HttpClient h = server.CreateClient();
        string user = "u" + Guid.NewGuid().ToString("N")[..12];
        await Json(await h.PostAsJsonAsync("/v1/auth/register", new { user, password = "correct horse" }));
        Assert.Equal(HttpStatusCode.Conflict, (await h.PostAsJsonAsync("/v1/auth/register", new { user, password = "correct horse" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await h.PostAsJsonAsync("/v1/auth/login", new { user, password = "wrong" })).StatusCode);
        string token = (await Json(await h.PostAsJsonAsync("/v1/auth/login", new { user, password = "correct horse" }))).GetProperty("token").GetString();
        h.DefaultRequestHeaders.Authorization = new("Bearer", token);
        await Json(await h.GetAsync("/v1/me"));
        await Json(await h.PostAsync("/v1/logout", null));
        Assert.Equal(HttpStatusCode.Unauthorized, (await h.GetAsync("/v1/me")).StatusCode);
    }

    [Fact]
    public async Task The_vocation_is_permanent_in_the_api_and_in_the_database()
    {
        Player p = await Guest(2);
        Assert.Equal(HttpStatusCode.Conflict, (await p.Http.PostAsJsonAsync("/v1/hero", new { name = "Another", vocation = 0 })).StatusCode);
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => Service<Db>().Exec("update characters set vocation = 0 where account_id = $1", p.Id));
    }

    static Dictionary<string, int> Save(ClassId c, Action<Profile> more = null)
    {
        var p = new Profile();
        p.Choose(c);
        more?.Invoke(p);
        var d = new Dictionary<string, int>();
        p.Save((k, v) => d[k] = v);
        return d;
    }

    [Fact]
    public async Task Cloud_saves_check_the_vocation_and_the_revision()
    {
        Player p = await Guest(1);
        Assert.Equal(1, (await Json(await p.Http.PutAsJsonAsync("/v1/save", new { revision = 0, data = Save(ClassId.Hunter, x => x.FinishMission(0, 7)) }))).GetProperty("revision").GetInt64());
        Assert.Equal(HttpStatusCode.Conflict, (await p.Http.PutAsJsonAsync("/v1/save", new { revision = 0, data = Save(ClassId.Hunter) })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await p.Http.PutAsJsonAsync("/v1/save", new { revision = 1, data = Save(ClassId.Shaman) })).StatusCode);
        Assert.Equal(7, (await Json(await p.Http.GetAsync("/v1/save"))).GetProperty("data").GetProperty("rt.star.0").GetInt32());
        Assert.Equal(1L, await Service<Db>().Value("select count(*) from mission_progress m join characters c on c.id = m.character_id where c.account_id = $1 and m.stars = 7", 0L, p.Id));
        await Json(await p.Http.PutAsJsonAsync("/v1/save", new { revision = 1, data = Save(ClassId.Hunter) }));      // tables are replaced cleanly
    }

    [Fact]
    public async Task A_purchase_is_verified_and_granted_once()
    {
        Player p = await Guest(0), thief = await Guest(0);
        string token = "t" + Guid.NewGuid();
        object body = new { sku = "runes_550", token };
        Assert.Equal("rejected", (await Json(await p.Http.PostAsJsonAsync("/v1/purchases/google", new { sku = "runes_550", token = "invented" + Guid.NewGuid() }))).GetProperty("state").GetString());
        server.Play.Known[token] = new PlayPurchase(PlayState.Pending, "", Shop.Tag(p.Id), false);
        Assert.Equal(0, (await Json(await p.Http.PostAsJsonAsync("/v1/purchases/google", body))).GetProperty("runes").GetInt32());
        server.Play.Known[token] = new PlayPurchase(PlayState.Purchased, "GPA.1", Shop.Tag(p.Id), false);
        JsonElement[] all = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ => await Json(await p.Http.PostAsJsonAsync("/v1/purchases/google", body))));
        Assert.All(all, r => Assert.Equal(550, r.GetProperty("runes").GetInt32()));
        Assert.Contains(token, server.Play.Consumed);
        Assert.Equal(HttpStatusCode.Conflict, (await thief.Http.PostAsJsonAsync("/v1/purchases/google", body)).StatusCode);

        // Spend some, then Google refunds: the runes are taken back once, even below zero.
        await Json(await p.Http.PostAsJsonAsync("/v1/shop/look", new { id = 21 }));
        Assert.Equal(HttpStatusCode.Conflict, (await p.Http.PostAsJsonAsync("/v1/shop/look", new { id = 21 })).StatusCode);
        server.Play.Void.Add(new VoidedPurchase(token, "1"));
        await Service<Shop>().Reconcile();
        await Service<Shop>().Reconcile();
        Assert.Equal(550 - 450 - 550, (await Json(await p.Http.GetAsync("/v1/shop"))).GetProperty("runes").GetInt32());
        Assert.Equal(HttpStatusCode.PaymentRequired, (await p.Http.PostAsJsonAsync("/v1/shop/look", new { id = 42 })).StatusCode);
    }

    [Fact]
    public async Task Admin_changes_need_a_role_and_a_reason_and_are_logged()
    {
        HttpClient h = server.CreateClient();
        Player p = await Guest(3);
        Assert.Equal(HttpStatusCode.Unauthorized, (await p.Http.PostAsJsonAsync($"/admin/api/players/{p.Id}/runes", new { value = "100", reason = "please" })).StatusCode);
        async Task Login(string user, string password) => h.DefaultRequestHeaders.Authorization = new("Bearer", (await Json(await h.PostAsJsonAsync("/admin/api/login", new { user, password }))).GetProperty("token").GetString());
        await Login("boss", "a-long-test-password");
        Assert.Equal(HttpStatusCode.BadRequest, (await h.PostAsJsonAsync($"/admin/api/players/{p.Id}/runes", new { value = "100", reason = "" })).StatusCode);
        await Json(await h.PostAsJsonAsync($"/admin/api/players/{p.Id}/runes", new { value = "100", reason = "test gift" }));
        await Json(await h.PostAsJsonAsync($"/admin/api/players/{p.Id}/gift", new { kind = "Gold", amount = 50, reason = "test gift" }));
        Assert.Equal(1, (await Json(await p.Http.GetAsync("/v1/rewards"))).GetArrayLength());
        JsonElement log = (await Json(await h.GetAsync($"/admin/api/logs?search={p.Id}")))[1];
        Assert.Equal("boss", log.GetProperty("admin").GetString());
        Assert.Equal("0", log.GetProperty("before").GetString());
        Assert.Equal("100", log.GetProperty("after").GetString());
        foreach (string path in new[] { "status", "players?search=Hero", "players/" + p.Id, "matches", "seasons", "products", "purchases", "economy", "rules", "logs", "rankings/pvp" }) await Json(await h.GetAsync("/admin/api/" + path));
        await Json(await h.PostAsJsonAsync("/admin/api/admins", new { user = "watcher", password = "another-long-password", role = "viewer", reason = "test role" }));
        await Login("watcher", "another-long-password");
        await Json(await h.GetAsync("/admin/api/status"));
        Assert.Equal(HttpStatusCode.Forbidden, (await h.PostAsJsonAsync("/admin/api/config/maintenance", new { value = "true", reason = "not allowed" })).StatusCode);
    }

    // ---------------- fights ----------------

    async Task<WebSocket> Play(Player p, ClassId c, string query)
    {
        WebSocketClient w = server.Server.CreateWebSocketClient();
        w.ConfigureRequest = r => r.Headers.Authorization = "Bearer " + p.Token;
        WebSocket s = await w.ConnectAsync(new Uri(server.Server.BaseAddress, "/v1/play?" + query), default);
        await Send(s, Msg.Info, new PlayerInfo { Class = c, Outfit = 0, Wings = 20, Aura = 30, Spells = 60, Title = 70, Skin = 80, Loadout = Loadout.Starter, Name = "me" }.Write());
        return s;
    }

    static Task Send(WebSocket s, Msg type, byte[] data) => s.SendAsync(new[] { (byte)type }.Concat(data).ToArray(), WebSocketMessageType.Binary, true, default);

    // Reads until a message of this type arrives.
    static async Task<byte[]> Wait(WebSocket s, Msg type, Func<Task> each = null, int seconds = 60)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        var buffer = new byte[70000];
        while (true)
        {
            int n = 0;
            WebSocketReceiveResult r;
            do { r = await s.ReceiveAsync(new ArraySegment<byte>(buffer, n, buffer.Length - n), limit.Token); n += r.Count; } while (!r.EndOfMessage);
            Assert.True(r.MessageType == WebSocketMessageType.Binary, $"closed while waiting for {type}");
            if (buffer[0] == (byte)type) return buffer[1..n];
            if (each != null && buffer[0] == (byte)Msg.Snapshot) await each();
        }
    }

    [Fact]
    public async Task A_ranked_duel_is_decided_by_the_server_and_survives_a_reconnect()
    {
        Player a = await Guest(0), b = await Guest(1);
        using WebSocket wa = await Play(a, ClassId.Guardian, "mode=ranked");
        await Wait(wa, Msg.Queue);
        WebSocket wb = await Play(b, ClassId.Hunter, "mode=ranked");
        await Wait(wa, Msg.Found); await Wait(wb, Msg.Found);
        await Send(wa, Msg.Accept, []); await Send(wb, Msg.Accept, []);
        byte[] start = await Wait(wa, Msg.Start);
        Assert.Equal(1, start[2]);          // ranked
        await Wait(wb, Msg.Start);
        await Wait(wb, Msg.Snapshot);

        // A phone that claims to have won is simply ignored.
        await Send(wa, Msg.Result, JsonSerializer.SerializeToUtf8Bytes(new { won = true, rating = 9999 }));
        wb.Abort();
        wb = await Play(b, ClassId.Hunter, "mode=ranked");
        byte[] back = await Wait(wb, Msg.Start);
        Assert.Equal(1, back[1]);           // the same side as before
        Assert.Equal(1, back[4]);           // resumed

        await Send(wa, Msg.Surrender, []);
        JsonElement ra = JsonSerializer.Deserialize<JsonElement>(await Wait(wa, Msg.Result)), rb = JsonSerializer.Deserialize<JsonElement>(await Wait(wb, Msg.Result));
        Assert.False(ra.GetProperty("won").GetBoolean());
        Assert.Equal(984, ra.GetProperty("rating").GetInt32());
        Assert.Equal(1016, rb.GetProperty("rating").GetInt32());
        Assert.Equal(1, (await Json(await b.Http.GetAsync("/v1/matches"))).GetArrayLength());
        wb.Dispose();
    }

    [Fact]
    public async Task A_trial_runs_on_the_server_and_only_open_trials_start()
    {
        Player p = await Guest(2);
        using (WebSocket closed = await Play(p, ClassId.Flamecaller, "mode=trial&arg=11"))
            Assert.Equal("closed", JsonSerializer.Deserialize<JsonElement>(await Wait(closed, Msg.Notice)).GetProperty("code").GetString());
        using WebSocket s = await Play(p, ClassId.Flamecaller, "mode=trial&arg=0");
        await Wait(s, Msg.Start);
        byte[] snapshot = await Wait(s, Msg.Snapshot);
        var info = new FieldInfo();
        Codec.Read(new Duel(Build.Fair(ClassId.Flamecaller, Loadout.Starter), null, Season.Trials[0].Arena, Duel.NoRing), new BinaryReader(new MemoryStream(snapshot)), false, info);
        Assert.NotEqual("", info.Line);
        await Send(s, Msg.Surrender, []);
        JsonElement r = JsonSerializer.Deserialize<JsonElement>(await Wait(s, Msg.Result));
        Assert.Equal(0, r.GetProperty("score").GetInt32());
    }

    [Fact]
    public async Task Private_rooms_pair_by_code()
    {
        Player a = await Guest(0), b = await Guest(3);
        using WebSocket wa = await Play(a, ClassId.Guardian, "mode=host");
        string code = JsonSerializer.Deserialize<JsonElement>(await Wait(wa, Msg.Queue)).GetProperty("room").GetString();
        using WebSocket wb = await Play(b, ClassId.Shaman, "mode=join&arg=" + code);
        await Wait(wa, Msg.Found); await Wait(wb, Msg.Found);
    }

    // ---------------- season ----------------

    [Fact]
    public async Task Results_rank_players_and_the_season_pays_exactly_once()
    {
        Seasons seasons = Service<Seasons>();
        Db db = Service<Db>();
        Player best = await Guest(0), second = await Guest(1);
        SeasonInfo s = await seasons.Current();
        for (int i = 0; i < 3; i++)
        {
            await seasons.TrialDone(s.Id, best.Id, 0, i, 7, 30, Guid.NewGuid());
            await seasons.TrialDone(s.Id, second.Id, 1, i, 1, 30, Guid.NewGuid());
        }
        for (int i = 0; i < 5; i++) await seasons.TrialDone(s.Id, second.Id, 1, 0, 1, 500, Guid.NewGuid());     // farming the easy one
        await seasons.HuntDone(s.Id, best.Id, 0, 1, 4, 300, Guid.NewGuid());
        await seasons.DefenseDone(s.Id, best.Id, true, DateTime.UtcNow);
        await seasons.DefenseDone(s.Id, best.Id, true, DateTime.UtcNow);

        JsonElement board = await Json(await best.Http.GetAsync("/v1/rankings/missions"));
        Assert.Equal(1, board.GetProperty("me").GetProperty("rank").GetInt64());
        Assert.Equal(3000, board.GetProperty("me").GetProperty("score").GetInt32());
        Assert.Equal(2100, (await Json(await second.Http.GetAsync("/v1/rankings/missions"))).GetProperty("me").GetProperty("score").GetInt32());
        Assert.Equal(1, (await Json(await second.Http.GetAsync("/v1/rankings/missions?vocation=1"))).GetProperty("me").GetProperty("rank").GetInt64());
        JsonElement status = await Json(await best.Http.GetAsync("/v1/season"));
        Assert.Equal(340, status.GetProperty("mine").GetInt64());

        // Season pass: the first free tier opens at 250 points and is paid once.
        await Json(await best.Http.PostAsJsonAsync("/v1/pass/claim", new { tier = 1, premium = false }));
        Assert.Equal(HttpStatusCode.Conflict, (await best.Http.PostAsJsonAsync("/v1/pass/claim", new { tier = 1, premium = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await best.Http.PostAsJsonAsync("/v1/pass/claim", new { tier = 1, premium = true })).StatusCode);
        Assert.Equal(HttpStatusCode.PaymentRequired, (await best.Http.PostAsync("/v1/pass/buy", null)).StatusCode);

        Assert.True((await Task.WhenAll(seasons.Finish(s.Id), seasons.Finish(s.Id), seasons.Finish(s.Id))).Count(x => x) == 1);
        Assert.Equal(1L, await db.Value("select count(*) from reward_claims where account_id = $1 and key = $2", 0L, best.Id, $"season.{s.Id}"));
        Assert.True(await db.Value("select runes from currencies where account_id = $1", 0, best.Id) > 0);
        SeasonInfo next = await seasons.Current();
        Assert.NotEqual(s.Id, next.Id);
        Assert.Equal(0, next.Contribution);
        Assert.Equal(0, (await Json(await best.Http.GetAsync("/v1/rankings/missions"))).GetProperty("top").GetArrayLength());
        Assert.True((await Json(await best.Http.GetAsync("/v1/hall"))).GetArrayLength() > 0);
        Assert.Equal(1L, await db.Value("select count(*) from characters where account_id = $1", 0L, best.Id));      // nothing permanent is lost
    }

    [Fact]
    public async Task Ratings_reset_softly_and_friends_cannot_farm()
    {
        Db db = Service<Db>();
        Player a = await Guest(0), b = await Guest(1);
        int season = (await Service<Seasons>().Current()).Id;
        Seat Seat(Player p, ClassId c) => new(new Client(null, p.Id, new Hero(Guid.Empty, "x", (int)c)) { Info = new PlayerInfo { Class = c, Loadout = Loadout.Starter } });
        var last = (await MatchBook.Duel(db, season, Guid.NewGuid(), "ranked", Seat(a, ClassId.Guardian), Seat(b, ClassId.Hunter), 1, "fight", DateTime.UtcNow, 1, 1))[0];
        Assert.Equal(1016, last.After);
        for (int i = 0; i < 5; i++) last = (await MatchBook.Duel(db, season, Guid.NewGuid(), "ranked", Seat(a, ClassId.Guardian), Seat(b, ClassId.Hunter), 1, "fight", DateTime.UtcNow, 1, 1))[0];
        Assert.Equal(0, last.Change);
        var id = Guid.NewGuid();
        await MatchBook.Duel(db, season, id, "casual", Seat(a, ClassId.Guardian), Seat(b, ClassId.Hunter), 0, "fight", DateTime.UtcNow, 1, 1);
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => MatchBook.Duel(db, season, id, "casual", Seat(a, ClassId.Guardian), Seat(b, ClassId.Hunter), 0, "fight", DateTime.UtcNow, 1, 1));
    }
}
