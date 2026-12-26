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
        Environment.SetEnvironmentVariable("RUNETRAP_PLAYER_LIMIT", "100000");
        Environment.SetEnvironmentVariable("RUNETRAP_ADMIN_LIMIT", "100000");
        Environment.SetEnvironmentVariable("RUNETRAP_SEARCH_SECONDS", "1.2");
        b.ConfigureTestServices(s => { s.AddSingleton<IGoogleLogin, FakeGoogle>(); s.AddSingleton<IPlayStore>(Play); });
    }
}

public class ApiTests(Server server) : IClassFixture<Server>
{
    class Player { public HttpClient Http; public string Token; public Guid Id; public string GuestId, Secret, Name; }
    static int names;

    async Task<Player> Guest(bool named = true)
    {
        HttpClient h = server.CreateClient();
        JsonElement j = await Json(await h.PostAsJsonAsync("/v1/auth/guest", new { }));
        var p = new Player { Http = h, Token = j.GetProperty("token").GetString(), Id = j.GetProperty("accountId").GetGuid(), GuestId = j.GetProperty("guestId").GetString(), Secret = j.GetProperty("guestSecret").GetString() };
        h.DefaultRequestHeaders.Authorization = new("Bearer", p.Token);
        if (named) (await h.PostAsJsonAsync("/v1/player", new { name = p.Name = "Man" + Interlocked.Increment(ref names) + "x" + Random.Shared.Next(1000000) })).EnsureSuccessStatusCode();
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
        foreach (string path in new[] { "/v1/me", "/v1/save", "/v1/shop", "/v1/season", "/v1/rankings/day/all", "/v1/events", "/admin/api/status", "/admin/api/players" }) Assert.Equal(HttpStatusCode.Unauthorized, (await h.GetAsync(path)).StatusCode);
        Assert.True((await h.GetAsync("/health")).IsSuccessStatusCode);
        Assert.True((await h.GetAsync("/admin/index.html")).IsSuccessStatusCode);
    }

    [Fact]
    public async Task A_guest_comes_back_and_can_link_google_to_recover_the_account()
    {
        Player p = await Guest();
        HttpClient h = server.CreateClient();
        Assert.Equal(p.Id, (await Json(await h.PostAsJsonAsync("/v1/auth/guest", new { id = p.GuestId, secret = p.Secret }))).GetProperty("accountId").GetGuid());
        Assert.Equal(HttpStatusCode.Unauthorized, (await h.PostAsJsonAsync("/v1/auth/guest", new { id = p.GuestId, secret = "wrong" })).StatusCode);
        string sub = "good-" + Guid.NewGuid();
        await Json(await p.Http.PostAsJsonAsync("/v1/link/google", new { idToken = sub }));
        Assert.Equal(p.Id, (await Json(await h.PostAsJsonAsync("/v1/auth/google", new { idToken = sub }))).GetProperty("accountId").GetGuid());
        Assert.Equal(HttpStatusCode.Unauthorized, (await h.PostAsJsonAsync("/v1/auth/google", new { idToken = "forged" })).StatusCode);
        Player other = await Guest(false);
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
    public async Task Names_belong_to_one_player_and_can_be_changed()
    {
        Player a = await Guest(), b = await Guest(false);
        Assert.Equal(HttpStatusCode.Conflict, (await b.Http.PostAsJsonAsync("/v1/player", new { name = a.Name.ToUpperInvariant() })).StatusCode);
        foreach (string bad in new[] { "ab", "  x ", "seventeen letters", "<b>x</b>", "" }) Assert.Equal(HttpStatusCode.BadRequest, (await b.Http.PostAsJsonAsync("/v1/player", new { name = bad })).StatusCode);
        string first = "Sahra " + Random.Shared.Next(100000), next = "\u0635\u0642\u0631 " + Random.Shared.Next(100000);       // Arabic letters are welcome
        Assert.Equal(first, (await Json(await b.Http.PostAsJsonAsync("/v1/player", new { name = first }))).GetProperty("name").GetString());
        await Json(await b.Http.PostAsJsonAsync("/v1/player", new { name = next }));
        Assert.Equal(next, (await Json(await b.Http.GetAsync("/v1/me"))).GetProperty("player").GetProperty("name").GetString());
        Assert.Equal(1L, await Service<Db>().Value("select count(*) from characters where account_id = $1", 0L, b.Id));
    }

    static Dictionary<string, int> Save(Action<Profile> more = null)
    {
        var p = new Profile { Level = 30, Gold = 9000 }; more?.Invoke(p);
        var d = new Dictionary<string, int>(); p.Save((k, v) => d[k] = v); return d;
    }

    [Fact]
    public async Task Saves_check_the_revision_and_fill_the_tables()
    {
        Player p = await Guest();
        var data = Save(x => { x.BuyMan(0); x.UseMan(0); x.BuyWeapon(3); x.Finish(Modes.Get("team"), 1, new Tally { Kills = 12, Headshots = 4, Seconds = 200 }, false, 5); });
        Assert.Equal(1, (await Json(await p.Http.PutAsJsonAsync("/v1/save", new { revision = 0, data }))).GetProperty("revision").GetInt64());
        Assert.Equal(HttpStatusCode.Conflict, (await p.Http.PutAsJsonAsync("/v1/save", new { revision = 0, data })).StatusCode);
        JsonElement back = (await Json(await p.Http.GetAsync("/v1/save"))).GetProperty("data");
        var q = new Profile(); q.Load((k, d) => back.TryGetProperty(k, out JsonElement v) ? v.GetInt32() : d);
        Assert.True(q.OwnsWeapon(3) && q.OwnsMan(0)); Assert.Equal(12, q.Stats[(int)Stat.Kills]);
        Db db = Service<Db>();
        Assert.Equal((short)0, await db.Value("select man from characters where account_id = $1", (short)-1, p.Id));
        Assert.Equal(12L, await db.Value("select s.value from character_stats s join characters c on c.id = s.character_id where c.account_id = $1 and s.stat = 2", 0L, p.Id));
        await Json(await p.Http.PutAsJsonAsync("/v1/save", new { revision = 1, data = Save() }));      // tables are replaced cleanly
        Assert.Equal(HttpStatusCode.BadRequest, (await p.Http.PutAsJsonAsync("/v1/save", new { revision = 2, data = Enumerable.Range(0, 1600).ToDictionary(i => "k" + i, i => i) })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await (await Guest(false)).Http.GetAsync("/v1/save")).StatusCode);
    }

    [Fact]
    public async Task A_purchase_is_verified_and_granted_once()
    {
        Player p = await Guest(), thief = await Guest();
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
        await Json(await p.Http.PostAsJsonAsync("/v1/shop/look", new { id = 125 }));
        Assert.Equal(HttpStatusCode.Conflict, (await p.Http.PostAsJsonAsync("/v1/shop/look", new { id = 125 })).StatusCode);
        server.Play.Void.Add(new VoidedPurchase(token, "1"));
        await Service<Shop>().Reconcile();
        await Service<Shop>().Reconcile();
        Assert.Equal(550 - 200 - 550, (await Json(await p.Http.GetAsync("/v1/shop"))).GetProperty("runes").GetInt32());
        Assert.Equal(HttpStatusCode.PaymentRequired, (await p.Http.PostAsJsonAsync("/v1/shop/look", new { id = 106 })).StatusCode);
    }

    [Fact]
    public async Task Admin_changes_need_a_role_and_a_reason_and_are_logged()
    {
        HttpClient h = server.CreateClient();
        Player p = await Guest();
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
        foreach (string path in new[] { "status", "players?search=Man", "players/" + p.Id, "matches", "seasons", "products", "purchases", "economy", "rules", "logs", "rankings/day/all", "rankings/month/war", "rankings/season/duel", "events" }) await Json(await h.GetAsync("/admin/api/" + path));
        await Json(await h.PostAsJsonAsync("/admin/api/admins", new { user = "watcher", password = "another-long-password", role = "viewer", reason = "test role" }));
        await Login("watcher", "another-long-password");
        await Json(await h.GetAsync("/admin/api/status"));
        Assert.Equal(HttpStatusCode.Forbidden, (await h.PostAsJsonAsync("/admin/api/config/maintenance", new { value = "true", reason = "not allowed" })).StatusCode);
    }

    // ---------------- matches ----------------

    // A phone of the tests: the real client code on a real connection.
    class Phone(WebSocket socket)
    {
        public readonly WebSocket Socket = socket; public Guest G; public JsonElement Result, Notice, Lobby; public readonly List<JsonElement> Queue = []; public bool Closed; public Crew Crew; public bool Idle;
        readonly object gate = new(); readonly CancellationTokenSource stop = new(); public Task Reading, Ticking; public int Rosters;
        public Phone Go() { Reading = Task.Run(Read); Ticking = Task.Run(Tick); return this; }
        async Task Read()
        {
            var buffer = new byte[90000];
            try
            {
                while (true)
                {
                    int n = 0; WebSocketReceiveResult r; do { r = await Socket.ReceiveAsync(new ArraySegment<byte>(buffer, n, buffer.Length - n), stop.Token); n += r.Count; } while (!r.EndOfMessage);
                    if (r.MessageType != WebSocketMessageType.Binary) break; byte[] m = buffer[1..n]; var b = new BinaryReader(new MemoryStream(m));
                    lock (gate) switch ((Msg)buffer[0]) { case Msg.Start: G = new Guest(b); Crew = new Crew(G.Fight.Map, G.Me); break; case Msg.Snapshot: G?.Snapshot(b); break; case Msg.Roster: G?.People(b); Rosters++; break; case Msg.Queue: Queue.Add(Text(m)); break; case Msg.Lobby: Lobby = Text(m); break; case Msg.Notice: Notice = Text(m); break; case Msg.Result: Result = Text(m); break; }
                }
            }
            catch (Exception e) when (e is OperationCanceledException or WebSocketException or IOException or ObjectDisposedException) { }
            Closed = true;
        }
        async Task Tick()
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(1000.0 / 30 / Room.Speed));
            try { while (await timer.WaitForNextTickAsync(stop.Token) && !Closed) { byte[] m = null; lock (gate) if (G != null && Result.ValueKind == JsonValueKind.Undefined) m = G.Tick(Idle ? default : Crew.Think(G.Fight, G.Self, G.Info)); if (m != null) await Send(Msg.Command, m); } }
            catch (Exception e) when (e is OperationCanceledException or WebSocketException or IOException or ObjectDisposedException or InvalidOperationException) { }
        }
        readonly SemaphoreSlim one = new(1); public async Task Send(Msg type, byte[] data) { await one.WaitAsync(); try { await Socket.SendAsync(new[] { (byte)type }.Concat(data).ToArray(), WebSocketMessageType.Binary, true, default); } finally { one.Release(); } }
        public T Look<T>(Func<Phone, T> f) { lock (gate) return f(this); }
        public async Task Until(Func<Phone, bool> f, string what, int seconds = 25) { for (int i = 0; i < seconds * 50; i++) { if (Look(f)) return; await Task.Delay(20); } Assert.Fail("waited in vain for " + what); }
        public void Cut() { stop.Cancel(); Socket.Abort(); }
    }
    static JsonElement Text(byte[] m) => JsonSerializer.Deserialize<JsonElement>(m);

    async Task<Phone> Open(Player p, string query, bool idle = false, int man = 4)
    {
        WebSocketClient w = server.Server.CreateWebSocketClient(); w.ConfigureRequest = r => r.Headers.Authorization = "Bearer " + p.Token;
        var f = new Phone(await w.ConnectAsync(new Uri(server.Server.BaseAddress, "/v1/play?" + query), default)) { Idle = idle }; await f.Send(Msg.Info, PlayerInfo.Plain("somebody else", man).Write()); return f.Go();
    }

    [Fact]
    public async Task Nobody_is_put_into_a_match_alone_and_there_are_no_bots()
    {
        Player a = await Guest(), b = await Guest(); Phone pa = await Open(a, "mode=team", true); await pa.Until(p => p.Queue.Count > 0, "the search"); Assert.Equal(1, pa.Look(p => p.Queue[0].GetProperty("found").GetInt32()));
        await Task.Delay(4000); Assert.Null(pa.Look(p => p.G));          // long after the patience of the search: still waiting
        Phone pb = await Open(b, "mode=team", true); await pa.Until(p => p.G != null, "a start"); await pb.Until(p => p.G != null, "a start");
        Assert.Equal(2, pa.Look(p => p.G.Roster.Count)); Assert.Equal(new[] { a.Name, b.Name }.Order(), pa.Look(p => p.G.Roster.Select(r => r.Name).ToArray()).Order());       // the names come from the server
        Assert.NotEqual(pa.G.Self.Team, pb.G.Self.Team); await pa.Send(Msg.Surrender, []); await pb.Send(Msg.Surrender, []); await Free(a, b);
    }
    // Waits until the server has let go of these players.
    async Task Free(params Player[] p) { Hub hub = Service<Hub>(); for (int i = 0; i < 1500; i++) { if (!hub.Matches.Any(m => p.Any(x => ((string[])m.GetType().GetProperty("players").GetValue(m)).Contains(x.Name)))) return; await Task.Delay(20); } }

    [Fact]
    public async Task A_duel_is_decided_by_the_server_and_survives_a_lost_connection()
    {
        Player a = await Guest(), b = await Guest(); Phone pa = await Open(a, "mode=duel", true), pb = await Open(b, "mode=duel", true); await pa.Until(p => p.G != null, "a start"); await pb.Until(p => p.G != null, "a start");
        await pa.Send(Msg.Result, JsonSerializer.SerializeToUtf8Bytes(new { score = 1, rating = 9999 }));      // a phone that claims to have won is simply ignored
        pb.Cut(); await Task.Delay(300); Phone back = await Open(b, "mode=duel", true); await back.Until(p => p.G != null && p.G.Info.State != MatchInfo.Stage.Over, "the same match"); Assert.Equal(pb.G.Me, back.G.Me); Assert.Equal(a.Name, back.G.Roster[1 - back.G.Me].Name);
        await pa.Send(Msg.Surrender, []); await pa.Until(p => p.Result.ValueKind == JsonValueKind.Object, "the result"); await back.Until(p => p.Result.ValueKind == JsonValueKind.Object, "the result");
        Assert.True(pa.Result.GetProperty("left").GetBoolean()); Assert.Equal(0, pa.Result.GetProperty("rankPoints").GetInt32()); Assert.Equal(1, back.Result.GetProperty("score").GetDouble()); Assert.True(back.Result.GetProperty("rated").GetBoolean());
        Assert.Equal(1016, back.Result.GetProperty("rating").GetInt32()); Assert.Equal(984, (await Json(await a.Http.GetAsync("/v1/season"))).GetProperty("ratings")[0].GetProperty("rating").GetInt32());
        JsonElement match = (await Json(await b.Http.GetAsync("/v1/matches")))[0]; Assert.Equal("duel", match.GetProperty("mode").GetString()); Assert.True(match.GetProperty("rated").GetBoolean());
    }

    [Fact]
    public async Task A_whole_team_match_with_a_late_player_ends_in_the_rankings()
    {
        Room.Speed = 5; ModeDef team = Modes.Get("team"); float goal = team.Goal; team.Goal = 14;        // a short match
        try
        {
            Player[] p = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Guest())); Phone[] f = await Task.WhenAll(p.Take(4).Select(x => Open(x, "mode=team"))); foreach (Phone x in f) await x.Until(q => q.G != null, "a start");
            Assert.Equal(4, f[0].Look(q => q.G.Roster.Count)); Assert.Equal(2, f[0].Look(q => q.G.Fight.Soldiers.Count(s => s.Team == 0)));
            Phone late = await Open(p[4], "mode=team"); await late.Until(q => q.G != null, "a place in the running match"); await f[0].Until(q => q.G.Roster.Count == 5, "the late player"); Assert.Equal(5, late.Look(q => q.G.Roster.Count));
            Phone[] all = [.. f, late]; foreach (Phone x in all) await x.Until(q => q.Result.ValueKind == JsonValueKind.Object, "the result", 100);
            Assert.All(all, x => { Assert.True(x.Closed || x.Result.GetProperty("seconds").GetDouble() > 0); Assert.False(x.Result.GetProperty("left").GetBoolean()); Assert.True(x.Result.GetProperty("rankPoints").GetInt32() > 0); Assert.InRange(x.Result.GetProperty("place").GetInt32(), 1, 200); });
            int kills = all.Sum(x => x.Result.GetProperty("kills").GetInt32()); Assert.True(kills > 5);
            foreach (string period in new[] { "day", "week", "month" }) foreach (string mode in new[] { "all", "team" })
            {
                JsonElement t = await Json(await p[4].Http.GetAsync($"/v1/rankings/{period}/{mode}")); string[] names = t.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("name").GetString()).ToArray(); Assert.All(p, x => Assert.Contains(x.Name, names));
                JsonElement me = t.GetProperty("me"); Assert.Equal(p[4].Name, me.GetProperty("name").GetString()); Assert.Equal(late.Result.GetProperty("rankPoints").GetInt32(), me.GetProperty("points").GetInt32()); int[] points = t.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("points").GetInt32()).ToArray(); Assert.Equal(points.OrderDescending(), points);
            }
            Assert.Equal(JsonValueKind.Null, (await Json(await p[0].Http.GetAsync("/v1/rankings/day/duel"))).GetProperty("me").ValueKind); Assert.Equal(HttpStatusCode.BadRequest, (await p[0].Http.GetAsync("/v1/rankings/day/raid")).StatusCode); Assert.Equal(HttpStatusCode.BadRequest, (await p[0].Http.GetAsync("/v1/rankings/season/all")).StatusCode);
        }
        finally { Room.Speed = 1; team.Goal = goal; }
    }

    [Fact]
    public async Task Friends_meet_in_a_private_room_and_it_counts_for_no_ranking()
    {
        Player a = await Guest(), b = await Guest(), c = await Guest(); Phone pa = await Open(a, "mode=host&arg=squad", true); await pa.Until(p => p.Lobby.ValueKind == JsonValueKind.Object, "the room"); string code = pa.Lobby.GetProperty("code").GetString();
        Phone pb = await Open(b, "mode=join&arg=" + code.ToLowerInvariant(), true); await pb.Until(p => p.Lobby.ValueKind == JsonValueKind.Object, "the room"); Assert.False(pb.Lobby.GetProperty("host").GetBoolean()); await pa.Until(p => p.Lobby.GetProperty("names").GetArrayLength() == 2, "the friend");
        Phone wrong = await Open(c, "mode=join&arg=XXXXX", true); await wrong.Until(p => p.Notice.ValueKind == JsonValueKind.Object, "a notice"); Assert.Equal("no_room", wrong.Notice.GetProperty("code").GetString());
        await pb.Send(Msg.Accept, []); await pa.Send(Msg.Lobby, [(byte)Modes.Get("war").Id]); await pb.Until(p => p.Lobby.GetProperty("mode").GetString() == "war", "the new mode"); Assert.Null(pb.G);         // only the host decides
        await pa.Send(Msg.Accept, []); await pa.Until(p => p.G != null, "a start"); await pb.Until(p => p.G != null, "a start"); Assert.Equal("war", pa.G.Info.Mode.Key); Assert.Equal(2, pa.G.Roster.Count);
        await pa.Send(Msg.Surrender, []); await pb.Until(p => p.Result.ValueKind == JsonValueKind.Object, "the result"); Assert.True(pb.Result.GetProperty("friends").GetBoolean()); Assert.False(pb.Result.GetProperty("rated").GetBoolean()); Assert.Equal(0, pb.Result.GetProperty("rankPoints").GetInt32());
        Assert.Equal(JsonValueKind.Null, (await Json(await b.Http.GetAsync("/v1/rankings/day/all"))).GetProperty("me").ValueKind);
    }

    [Fact]
    public async Task A_room_closes_with_its_host()
    {
        Player a = await Guest(), b = await Guest(); Phone pa = await Open(a, "mode=host&arg=team", true); await pa.Until(p => p.Lobby.ValueKind == JsonValueKind.Object, "the room"); Phone pb = await Open(b, "mode=join&arg=" + pa.Lobby.GetProperty("code").GetString(), true); await pb.Until(p => p.Lobby.ValueKind == JsonValueKind.Object, "the room");
        pa.Cut(); await pb.Until(p => p.Notice.ValueKind == JsonValueKind.Object, "a notice"); Assert.Equal("room_closed", pb.Notice.GetProperty("code").GetString());
    }

    // ---------------- rankings and seasons ----------------

    static Played Did(Player p, int seat, int team, bool left = false, bool late = false, int place = 0, int points = 1000, int kills = 6) => new(p.Id, PlayerInfo.Plain(p.Name), seat, team, left, late, place, new Tally { Kills = kills, Deaths = 3, Assists = 2, Headshots = 2, Damage = 700, Points = points, Seconds = 240 });
    async Task<Outcome[]> Book(DateTime now, string mode, int winner, bool rated, bool friends, params Played[] played) => await MatchBook.Store(Service<Db>(), (await Service<Seasons>().Current()).Id, Guid.NewGuid(), Modes.Get(mode), "Sandstone", rated, friends, winner, "fight", now.AddMinutes(-5), played, now);
    async Task<int> Points(Player p, string period, string mode, DateTime now) { JsonElement t = JsonSerializer.SerializeToElement(await Service<Seasons>().Rankings(p.Id, period, mode, now)); return t.GetProperty("me").ValueKind == JsonValueKind.Null ? -1 : t.GetProperty("me").GetProperty("points").GetInt32(); }

    [Fact]
    public async Task Days_weeks_and_months_add_up_and_events_count_double()
    {
        Player[] p = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Guest())); var tuesday = new DateTime(2031, 4, 1, 12, 0, 0, DateTimeKind.Utc); Assert.Equal(DayOfWeek.Tuesday, tuesday.DayOfWeek);
        Played[] Four() => [Did(p[0], 0, 0), Did(p[1], 1, 1), Did(p[2], 2, 0), Did(p[3], 3, 1)];
        Assert.Equal(300, (await Book(tuesday, "team", 0, false, false, Four()))[0].RankPoints);                       // Team Tuesday: (100 + 50) x 2
        Outcome[] bomb = await Book(tuesday.AddHours(1), "bomb", 0, false, false, Four()); Assert.Equal(150, bomb[0].RankPoints); Assert.Equal(110, bomb[1].RankPoints); Assert.False(bomb[0].Double);
        await Book(tuesday.AddDays(1), "team", 0, false, false, Four()); await Book(tuesday.AddDays(8), "team", 0, false, false, Four());        // the day after, and the week after
        Assert.Equal(450, await Points(p[0], "day", "all", tuesday)); Assert.Equal(300, await Points(p[0], "day", "team", tuesday)); Assert.Equal(150, await Points(p[0], "day", "bomb", tuesday)); Assert.Equal(600, await Points(p[0], "week", "all", tuesday)); Assert.Equal(750, await Points(p[0], "month", "all", tuesday)); Assert.Equal(-1, await Points(p[0], "day", "all", tuesday.AddDays(3)));
        // Private rooms and leaving give nothing.
        Assert.Equal(0, (await Book(tuesday, "team", 0, false, true, Four()))[0].RankPoints); Assert.Equal(0, (await Book(tuesday, "team", 0, false, false, Did(p[0], 0, 0, left: true), Did(p[1], 1, 1), Did(p[2], 2, 0)))[0].RankPoints); Assert.Equal(450, await Points(p[0], "day", "all", tuesday));
        // A banned player disappears from the list.
        await Service<Db>().Exec("update accounts set banned_until = now() + interval '1 day' where id = $1", p[0].Id); Assert.Equal(-1, await Points(p[0], "day", "all", tuesday));
    }

    [Fact]
    public async Task A_finished_day_is_paid_exactly_once()
    {
        Db db = Service<Db>(); Seasons seasons = Service<Seasons>(); var day = new DateTime(2032, 7, 7, 20, 0, 0, DateTimeKind.Utc); Player[] p = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Guest()));
        await Book(day, "showdown", 0, false, false, Did(p[0], 0, 0, points: 3000), Did(p[1], 1, 1, points: 2000), Did(p[2], 2, 2, points: 1000)); await seasons.Close(day.AddHours(1)); Assert.Equal(0L, await db.Value("select count(*) from period_closed where period = 'day' and starts_on = '2032-07-07'", 0L));       // not over yet
        int[] closed = await Task.WhenAll(seasons.Close(day.AddDays(1)), seasons.Close(day.AddDays(1)), seasons.Close(day.AddDays(1))); Assert.True(closed.Sum() >= 1); Assert.Equal(1L, await db.Value("select count(*) from period_closed where period = 'day' and starts_on = '2032-07-07'", 0L)); await seasons.Close(day.AddDays(1));
        string[] gold = new string[3]; for (int i = 0; i < 3; i++) gold[i] = await db.Value("select string_agg(rewards::text, '') from reward_claims where account_id = $1 and key = 'period.day.20320707'", "", p[i].Id); Assert.Contains("600", gold[0]); Assert.Contains("400", gold[1]); Assert.Contains("400", gold[2]);
        // The phone picks it up, saves it and confirms it.
        JsonElement waiting = await Json(await p[0].Http.GetAsync("/v1/rewards")); Assert.Equal(1, waiting.GetArrayLength()); Assert.Equal("Gold", waiting[0].GetProperty("rewards")[0].GetProperty("kind").GetString()); await Json(await p[0].Http.PostAsJsonAsync("/v1/rewards/confirm", new { ids = new[] { waiting[0].GetProperty("id").GetInt64() } })); Assert.Equal(0, (await Json(await p[0].Http.GetAsync("/v1/rewards"))).GetArrayLength());
        // A month also pays runes, straight into the account.
        await seasons.Close(day.AddMonths(1)); Assert.Equal(80 + 300, await db.Value("select runes from currencies where account_id = $1", 0, p[0].Id)); Assert.True((await Json(await p[0].Http.GetAsync("/v1/hall"))).GetProperty("periods").GetArrayLength() >= 3);
    }

    [Fact]
    public async Task Two_friends_cannot_farm_and_a_match_counts_once()
    {
        Player a = await Guest(), b = await Guest(); var now = new DateTime(2033, 2, 1, 10, 0, 0, DateTimeKind.Utc); Outcome[] r = null; for (int i = 0; i < 5; i++) r = await Book(now.AddMinutes(i * 9), i % 2 == 0 ? "duel" : "team", 0, true, false, Did(a, 0, 0), Did(b, 1, 1)); Assert.Equal(0, r[0].Change); Assert.Equal(0, r[0].RankPoints); int points = await Points(a, "month", "all", now); Assert.True(points > 0);
        Assert.Equal(3, await Service<Db>().Value("select matches from period_scores where account_id = $1 and period = 'month' and mode = 'all'", 0, a.Id));
        var twice = Guid.NewGuid(); int season = (await Service<Seasons>().Current()).Id; Task<Outcome[]> Once() => MatchBook.Store(Service<Db>(), season, twice, Modes.Get("duel"), "Killhouse", false, false, 0, "fight", now, [Did(a, 0, 0), Did(b, 1, 1)], now.AddDays(3)); await Once(); await Assert.ThrowsAsync<Npgsql.PostgresException>(Once);
    }

    [Fact]
    public async Task Team_ratings_use_both_averages_leaving_is_a_loss_and_late_players_lose_nothing()
    {
        Db db = Service<Db>(); Player[] p = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Guest())); int season = (await Service<Seasons>().Current()).Id; await db.Exec("insert into pvp_ratings(season_id, account_id, mode, rating) values ($1, $2, 'squad', 1400)", season, p[0].Id);
        Outcome[] r = await Book(DateTime.UtcNow, "squad", 0, true, false, Did(p[0], 0, 0), Did(p[1], 1, 1), Did(p[2], 2, 1), Did(p[3], 3, 0, left: true), Did(p[4], 4, 1, late: true));
        Assert.Equal(Scoring.Elo(1200, 1000, 1), r[0].Change); Assert.Equal(Scoring.Elo(1000, 1200, 0), r[1].Change); Assert.Equal(r[1].Change, r[2].Change); Assert.Equal(Scoring.Elo(1200, 1000, 0), r[3].Change); Assert.Equal(0, r[4].Change);
        Outcome[] solo = await Book(DateTime.UtcNow, "showdown", 7, true, false, Did(p[1], 3, 3, place: 2), Did(p[2], 5, 5, place: 3), Did(p[3], 7, 7, place: 1)); Assert.Equal(new[] { 0, -16, 16 }, solo.Select(o => o.Change)); Assert.Equal(1.0, solo[2].Score); Assert.Equal(2, (await Json(await p[3].Http.GetAsync("/v1/season"))).GetProperty("ratings").GetArrayLength());
    }

    [Fact]
    public async Task A_season_ranks_pays_exactly_once_and_starts_again_halfway()
    {
        Seasons seasons = Service<Seasons>(); Db db = Service<Db>(); SeasonInfo s = await seasons.Current(); Player[] p = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Guest()));
        for (int i = 1; i < 6; i++) await Book(DateTime.UtcNow, "war", 0, true, false, Did(p[0], 0, 0), Did(p[i], 1, 1)); JsonElement board = await Json(await p[0].Http.GetAsync("/v1/rankings/season/war")); Assert.Equal(1, board.GetProperty("me").GetProperty("place").GetInt32()); int rating = board.GetProperty("me").GetProperty("points").GetInt32(); Assert.True(rating > 1060); Assert.Equal(JsonValueKind.Null, (await Json(await p[1].Http.GetAsync("/v1/rankings/season/war"))).GetProperty("me").ValueKind);        // five matches are needed
        // Season pass: the first free step is paid once.
        await Json(await p[0].Http.PostAsJsonAsync("/v1/pass/claim", new { tier = 1, premium = false })); Assert.Equal(HttpStatusCode.Conflict, (await p[0].Http.PostAsJsonAsync("/v1/pass/claim", new { tier = 1, premium = false })).StatusCode); Assert.Equal(HttpStatusCode.Conflict, (await p[0].Http.PostAsJsonAsync("/v1/pass/claim", new { tier = 1, premium = true })).StatusCode); Assert.Equal(HttpStatusCode.PaymentRequired, (await p[0].Http.PostAsync("/v1/pass/buy", null)).StatusCode);
        Assert.Equal(1, (await Task.WhenAll(seasons.Finish(s.Id), seasons.Finish(s.Id), seasons.Finish(s.Id))).Count(x => x)); Assert.Equal(1L, await db.Value("select count(*) from reward_claims where account_id = $1 and key = $2", 0L, p[0].Id, $"season.{s.Id}")); Assert.True(await db.Value("select runes from currencies where account_id = $1", 0, p[0].Id) >= 200);
        SeasonInfo next = await seasons.Current(); Assert.NotEqual(s.Id, next.Id); Assert.Equal(Scoring.SoftReset(rating), await db.Value("select rating from pvp_ratings where season_id = $1 and account_id = $2 and mode = 'war'", 0, next.Id, p[0].Id)); Assert.Equal(0, (await Json(await p[0].Http.GetAsync("/v1/rankings/season/war"))).GetProperty("rows").GetArrayLength());
    }
}
