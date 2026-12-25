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
        Environment.SetEnvironmentVariable("RUNETRAP_BOT_FILL_SECONDS", "1.5");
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
        foreach (string path in new[] { "/v1/me", "/v1/save", "/v1/shop", "/v1/season", "/v1/rankings/duel", "/admin/api/status", "/admin/api/players" }) Assert.Equal(HttpStatusCode.Unauthorized, (await h.GetAsync(path)).StatusCode);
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
        foreach (string path in new[] { "status", "players?search=Hero", "players/" + p.Id, "matches", "seasons", "products", "purchases", "economy", "rules", "logs", "rankings/duel", "rankings/war" }) await Json(await h.GetAsync("/admin/api/" + path));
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

    static JsonElement Text(byte[] m) => JsonSerializer.Deserialize<JsonElement>(m);
    static Guest Begin(byte[] start) { var r = new BinaryReader(new MemoryStream(start)); Assert.Equal(4, r.ReadByte()); return new Guest(r); }

    // Plays like a phone until the result arrives: runs to the nearest enemy and shoots.
    static async Task<(Guest, JsonElement)> Fight(WebSocket s, Guest guest = null, Func<Guest, bool> stop = null)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var buffer = new byte[70000];
        while (true)
        {
            int n = 0;
            WebSocketReceiveResult r;
            do { r = await s.ReceiveAsync(new ArraySegment<byte>(buffer, n, buffer.Length - n), limit.Token); n += r.Count; } while (!r.EndOfMessage);
            Assert.True(r.MessageType == WebSocketMessageType.Binary, "closed in the middle of a battle");
            byte[] m = buffer[1..n];
            if (buffer[0] == (byte)Msg.Start) guest = Begin(m);
            else if (buffer[0] == (byte)Msg.Result) return (guest, Text(m));
            else if (buffer[0] == (byte)Msg.Snapshot && guest != null)
            {
                guest.Snapshot(new BinaryReader(new MemoryStream(m)));
                if (stop != null && stop(guest)) return (guest, default);
                Fighter me = guest.Duel.Fighters[0], foe = guest.Duel.Fighters.Where(f => f.Team != 0 && f.Alive && !f.Hidden).MinBy(f => (f.Pos - me.Pos).Len);
                V2 way = foe == null ? me.Pos * -1f : foe.Pos - me.Pos;
                for (int i = 0; i < 2; i++) await Send(s, Msg.Command, guest.Tick(new Command { Move = way.Len > 5 ? way.Norm : way.Norm.Side, Fire = way.Len < 9 }));
            }
        }
    }

    [Fact]
    public async Task A_rated_duel_is_decided_by_the_server_and_survives_a_reconnect()
    {
        Player a = await Guest(0), b = await Guest(1);
        using WebSocket wa = await Play(a, ClassId.Guardian, "mode=duel");
        JsonElement search = Text(await Wait(wa, Msg.Queue));
        Assert.Equal(1, search.GetProperty("people").GetInt32());
        Assert.Equal(2, search.GetProperty("seats").GetInt32());
        WebSocket wb = await Play(b, ClassId.Hunter, "mode=duel");
        Guest ga = Begin(await Wait(wa, Msg.Start)), gb = Begin(await Wait(wb, Msg.Start));
        Assert.False(ga.Bots.Any(x => x) || gb.Bots.Any(x => x));
        Assert.Equal(ClassId.Hunter, ga.Roster[1].Class);
        await Wait(wb, Msg.Snapshot);

        // A phone that claims to have won is simply ignored.
        await Send(wa, Msg.Result, JsonSerializer.SerializeToUtf8Bytes(new { won = true, rating = 9999 }));
        wb.Abort();
        wb = await Play(b, ClassId.Hunter, "mode=duel");
        Guest back = Begin(await Wait(wb, Msg.Start));
        Assert.Equal(gb.Roster[1].Name, back.Roster[1].Name);           // the same fight as before
        await Wait(wb, Msg.Snapshot);

        await Send(wa, Msg.Surrender, []);
        JsonElement ra = Text(await Wait(wa, Msg.Result)), rb = Text(await Wait(wb, Msg.Result));
        Assert.False(ra.GetProperty("won").GetBoolean());
        Assert.True(rb.GetProperty("won").GetBoolean() && rb.GetProperty("rated").GetBoolean());
        Assert.Equal(984, ra.GetProperty("rating").GetInt32());
        Assert.Equal(1016, rb.GetProperty("rating").GetInt32());
        JsonElement match = (await Json(await b.Http.GetAsync("/v1/matches")))[0];
        Assert.Equal("duel", match.GetProperty("mode").GetString());
        Assert.StartsWith("Hero", match.GetProperty("foe").GetString());
        JsonElement mine = (await Json(await b.Http.GetAsync("/v1/season"))).GetProperty("ratings")[0];
        Assert.Equal(1016, mine.GetProperty("rating").GetInt32());
        wb.Dispose();
    }

    [Fact]
    public async Task Bots_take_the_empty_places_and_are_never_hidden()
    {
        Player p = await Guest(3);
        using WebSocket s = await Play(p, ClassId.Shaman, "mode=team");
        Guest g = Begin(await Wait(s, Msg.Start));
        Assert.Equal(10, g.Roster.Length);
        Assert.False(g.Bots[0]);
        Assert.Equal(9, g.Bots.Count(b => b));          // the phone knows who is a bot
        await Wait(s, Msg.Snapshot);
        await Send(s, Msg.Surrender, []);
        JsonElement r = Text(await Wait(s, Msg.Result));
        Assert.False(r.GetProperty("rated").GetBoolean());
        Assert.False(r.GetProperty("won").GetBoolean());
        Assert.True(r.GetProperty("left").GetBoolean());
        // Whoever gave up can search again at once.
        using WebSocket again = await Play(p, ClassId.Shaman, "mode=raid");
        Assert.Equal("raid", Text(await Wait(again, Msg.Queue)).GetProperty("mode").GetString());
    }

    [Fact]
    public async Task Four_players_finish_a_whole_team_battle_and_two_ladders_stay_separate()
    {
        Player[] all = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => Guest(i)));
        Room.Speed = 14;
        try
        {
            WebSocket[] s = await Task.WhenAll(all.Select((p, i) => Play(p, (ClassId)i, "mode=team")));
            (Guest Guest, JsonElement Result)[] end = await Task.WhenAll(s.Select(w => Fight(w)));
            Assert.All(end, e =>
            {
                Assert.Equal(6, e.Guest.Bots.Count(b => b));
                Assert.True(e.Result.GetProperty("rated").GetBoolean());
                Assert.Equal(BattleInfo.Stage.Over, e.Guest.Battle.State);
                Assert.True(e.Guest.Battle.Score.Max() >= 35 || e.Guest.Battle.Clock <= 0.1f);
                Assert.Equal(e.Result.GetProperty("won").GetBoolean(), e.Guest.Duel.Winner == 0);
                int change = e.Result.GetProperty("change").GetInt32();
                Assert.Equal(e.Result.GetProperty("draw").GetBoolean() ? 0 : e.Result.GetProperty("won").GetBoolean() ? 16 : -16, change);
            });
            Assert.Equal(0, end.Sum(e => e.Result.GetProperty("change").GetInt32()));
            foreach (WebSocket w in s) w.Dispose();
        }
        finally { Room.Speed = 1; }
        JsonElement mine = (await Json(await all[0].Http.GetAsync("/v1/season"))).GetProperty("ratings");
        Assert.Equal("team", mine[0].GetProperty("mode").GetString());
        Assert.Equal(1, mine.GetArrayLength());         // the duel ladder was not touched
        JsonElement match = (await Json(await all[0].Http.GetAsync("/v1/matches")))[0];
        Assert.Equal(6, match.GetProperty("bots").GetInt32());
        Assert.NotEqual("", match.GetProperty("map").GetString());
    }

    [Fact]
    public async Task Whoever_has_fallen_in_a_showdown_may_leave_without_a_penalty()
    {
        Player a = await Guest(2), b = await Guest(0);
        Room.Speed = 14;
        try
        {
            using WebSocket wa = await Play(a, ClassId.Flamecaller, "mode=showdown"), wb = await Play(b, ClassId.Guardian, "mode=showdown");
            Task<(Guest, JsonElement)> other = Fight(wb);
            (Guest g, JsonElement early) = await Fight(wa, null, x => x.Battle.State == BattleInfo.Stage.Play && !x.Duel.Fighters[0].Alive);
            JsonElement r = early;
            if (r.ValueKind == JsonValueKind.Undefined) { await Send(wa, Msg.Surrender, []); r = Text(await Wait(wa, Msg.Result)); }
            Assert.False(r.GetProperty("left").GetBoolean());
            Assert.InRange(r.GetProperty("place").GetInt32(), 1, 8);
            (Guest _, JsonElement end) = await other;
            Assert.False(end.GetProperty("left").GetBoolean());
        }
        finally { Room.Speed = 1; }
        JsonElement match = default;
        for (int i = 0; i < 40; i++) { JsonElement all = await Json(await a.Http.GetAsync("/v1/matches")); if (all.GetArrayLength() > 0) { match = all[0]; break; } await Task.Delay(100); }
        Assert.Equal("showdown", match.GetProperty("mode").GetString());
    }

    [Fact]
    public async Task A_trial_runs_on_the_server_and_only_open_trials_start()
    {
        Player p = await Guest(2);
        using (WebSocket closed = await Play(p, ClassId.Flamecaller, "mode=trial&arg=11"))
            Assert.Equal("closed", Text(await Wait(closed, Msg.Notice)).GetProperty("code").GetString());
        using WebSocket s = await Play(p, ClassId.Flamecaller, "mode=trial&arg=0");
        Assert.Equal(1, (await Wait(s, Msg.Start))[0]);
        var g = new Guest(Build.Fair(ClassId.Flamecaller, Loadout.Starter), Season.Trials[0].Arena);
        g.Snapshot(new BinaryReader(new MemoryStream(await Wait(s, Msg.Snapshot))));
        Assert.NotEqual("", g.Field.Line);
        Assert.True(g.Hold > 1);                // still counting down
        await Send(s, Msg.Surrender, []);
        JsonElement r = Text(await Wait(s, Msg.Result));
        Assert.Equal(0, r.GetProperty("score").GetInt32());
    }

    [Fact]
    public async Task Friends_meet_in_a_private_room_and_the_host_starts()
    {
        Player a = await Guest(0), b = await Guest(3), c = await Guest(1);
        using WebSocket wa = await Play(a, ClassId.Guardian, "mode=host&arg=squad");
        string code = Text(await Wait(wa, Msg.Lobby)).GetProperty("room").GetString();
        using WebSocket wb = await Play(b, ClassId.Shaman, "mode=join&arg=" + code.ToLowerInvariant());
        Assert.False(Text(await Wait(wb, Msg.Lobby)).GetProperty("host").GetBoolean());
        JsonElement lobby = Text(await Wait(wa, Msg.Lobby));
        Assert.Equal(2, lobby.GetProperty("names").GetArrayLength());
        using (WebSocket wrong = await Play(c, ClassId.Hunter, "mode=join&arg=XXXXX")) Assert.Equal("no_room", Text(await Wait(wrong, Msg.Notice)).GetProperty("code").GetString());

        await Send(wb, Msg.Accept, []);                                         // only the host decides
        await Send(wa, Msg.Lobby, [(byte)Modes.Get("war").Id]);
        Assert.Equal("war", Text(await Wait(wb, Msg.Lobby)).GetProperty("mode").GetString());
        await Send(wa, Msg.Accept, []);
        Guest ga = Begin(await Wait(wa, Msg.Start)), gb = Begin(await Wait(wb, Msg.Start));
        Assert.Equal(20, ga.Roster.Length);
        Assert.Equal(18, gb.Bots.Count(x => x));
        await Send(wa, Msg.Surrender, []);
        Assert.False(Text(await Wait(wa, Msg.Result)).GetProperty("rated").GetBoolean());
    }

    [Fact]
    public async Task A_room_closes_with_its_host()
    {
        Player a = await Guest(0), b = await Guest(3);
        WebSocket wa = await Play(a, ClassId.Guardian, "mode=host&arg=team");
        string code = Text(await Wait(wa, Msg.Lobby)).GetProperty("room").GetString();
        using WebSocket wb = await Play(b, ClassId.Shaman, "mode=join&arg=" + code);
        await Wait(wb, Msg.Lobby);
        wa.Abort();
        Assert.Equal("room_closed", Text(await Wait(wb, Msg.Notice)).GetProperty("code").GetString());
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

    static Played Did(Player p, int seat, int team, bool left = false, int place = 0) =>
        new(p.Id, new PlayerInfo { Class = ClassId.Hunter, Loadout = Loadout.Starter }, seat, team, left, place, 3, 2, 1, 1, 400, 500);

    [Fact]
    public async Task Friends_cannot_farm_duels_and_a_match_counts_once()
    {
        Db db = Service<Db>();
        Player a = await Guest(1), b = await Guest(1);
        int season = (await Service<Seasons>().Current()).Id;
        ModeDef duel = Modes.Get("duel");
        Task<Outcome[]> Book(Guid id, bool rated = true) => MatchBook.Battle(db, season, id, duel, "Court", rated, !rated, 0, 0, "fight", DateTime.UtcNow, [Did(a, 0, 0), Did(b, 1, 1)], DateTime.UtcNow);
        Assert.Equal(1016, (await Book(Guid.NewGuid()))[0].After);
        Outcome last = null;
        for (int i = 0; i < 5; i++) last = (await Book(Guid.NewGuid()))[0];
        Assert.Equal(0, last.Change);
        JsonElement mine = (await Json(await a.Http.GetAsync("/v1/season"))).GetProperty("ratings")[0];
        Assert.Equal(6, mine.GetProperty("wins").GetInt32());
        Assert.True((await Json(await a.Http.GetAsync("/v1/rankings/duel"))).GetProperty("me").GetProperty("score").GetInt32() > 1040);      // placements done
        var twice = Guid.NewGuid();
        await Book(twice, false);
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => Book(twice, false));
    }

    [Fact]
    public async Task Team_ratings_use_both_averages_and_leaving_is_a_loss()
    {
        Db db = Service<Db>();
        Player[] p = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Guest(1)));
        int season = (await Service<Seasons>().Current()).Id;
        await db.Exec("insert into pvp_ratings(season_id, account_id, mode, rating) values ($1, $2, 'squad', 1400)", season, p[0].Id);
        Outcome[] r = await MatchBook.Battle(db, season, Guid.NewGuid(), Modes.Get("squad"), "Old Shrine", true, false, 2, 0, "fight", DateTime.UtcNow, [Did(p[0], 0, 0), Did(p[1], 1, 1), Did(p[2], 2, 1), Did(p[3], 3, 0, left: true)], DateTime.UtcNow);
        Assert.Equal(Scoring.Elo(1200, 1000, 1), r[0].Change);          // 1400 and 1000 against 1000 and 1000
        Assert.Equal(Scoring.Elo(1000, 1200, 0), r[1].Change);
        Assert.Equal(r[1].Change, r[2].Change);
        Assert.Equal(Scoring.Elo(1200, 1000, 0), r[3].Change);          // the team won, the one who left did not
        Assert.True(r[3].Change < 0);

        Outcome[] alone = await MatchBook.Battle(db, season, Guid.NewGuid(), Modes.Get("showdown"), "Five Graves", true, false, 5, 2, "fight", DateTime.UtcNow, [Did(p[1], 0, 0, place: 4), Did(p[2], 1, 1, place: 8), Did(p[3], 2, 2, place: 1)], DateTime.UtcNow);
        Assert.Equal(new[] { 0, -16, 16 }, alone.Select(o => o.Change));
        Assert.Equal(1.0, alone[2].Score);
        Assert.Equal(2, (await Json(await p[3].Http.GetAsync("/v1/season"))).GetProperty("ratings").GetArrayLength());
    }

    [Fact]
    public async Task A_raid_helps_everybody_once_a_day()
    {
        Db db = Service<Db>();
        Player p = await Guest(1);
        SeasonInfo season = await Service<Seasons>().Current();
        for (int i = 0; i < 3; i++) await MatchBook.Battle(db, season.Id, Guid.NewGuid(), Modes.Get("raid"), "Ash Circle", false, false, 3, 0, "fight", DateTime.UtcNow, [Did(p, 0, 0)], DateTime.UtcNow);
        JsonElement s = await Json(await p.Http.GetAsync("/v1/season"));
        Assert.Equal(40, s.GetProperty("mine").GetInt64());
        Assert.Equal(0, s.GetProperty("ratings").GetArrayLength());
        Assert.Equal(330, s.GetProperty("passXp").GetInt32());
    }
}
