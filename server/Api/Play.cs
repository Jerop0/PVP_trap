using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using RuneTrap.Core;

namespace RuneTrap.Api;

// One connected phone.
public class Client(WebSocket socket, Guid account, Hero hero) : IChannel
{
    readonly Channel<byte[]> outbox = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(120) { SingleReader = true });
    public readonly ConcurrentQueue<byte[]> Inbox = new();
    readonly TaskCompletionSource<PlayerInfo> info = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Guid Account => account;
    public Hero Hero => hero;
    public PlayerInfo Info { get; set; }
    public Task<PlayerInfo> InfoArrived => info.Task;
    public volatile bool Gone;
    volatile bool finished;             // the last message is on its way

    public bool Closed => Gone || finished;
    public bool Read(out byte[] message) => Inbox.TryDequeue(out message!);
    public void Close() => Drop();

    public void Send(Msg type, byte[] data, bool droppable = false)
    {
        if (Closed) return;
        var m = new byte[data.Length + 1];
        m[0] = (byte)type;
        data.CopyTo(m, 1);
        if (!outbox.Writer.TryWrite(m)) Drop();        // far too slow: let it reconnect
    }

    public void Send(Msg type, object json) => Send(type, JsonSerializer.SerializeToUtf8Bytes(json, Json.Options));
    public void Finish() { finished = true; outbox.Writer.TryComplete(); }
    public void Drop() { Gone = true; outbox.Writer.TryComplete(); try { socket.Abort(); } catch (ObjectDisposedException) { } }

    public async Task Run(CancellationToken stop)
    {
        Task write = Write(stop);
        try { await Read(stop); }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or IOException or ObjectDisposedException) { }
        Gone = true;
        info.TrySetCanceled();
        outbox.Writer.TryComplete();
        await write;
    }

    async Task Read(CancellationToken stop)
    {
        var buffer = new byte[1024];
        long second = 0;
        int inSecond = 0;
        while (socket.State == WebSocketState.Open)
        {
            int size = 0;
            WebSocketReceiveResult r;
            do
            {
                if (size == buffer.Length) return;         // no honest message is this long
                r = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, size, buffer.Length - size), stop);
                if (r.MessageType != WebSocketMessageType.Binary) return;
                size += r.Count;
            } while (!r.EndOfMessage);
            long now = Environment.TickCount64 / 1000;
            if (now != second) { second = now; inSecond = 0; }
            if (++inSecond > 120 * Room.Speed || size == 0) return;     // flooding
            byte[] m = buffer.AsSpan(0, size).ToArray();
            if (m[0] == (byte)Msg.Ping) Send(Msg.Pong, m[1..]);
            else if (m[0] == (byte)Msg.Info)
            {
                try { info.TrySetResult(PlayerInfo.Read(new BinaryReader(new MemoryStream(m, 1, m.Length - 1)))); }
                catch (VersionException) { Send(Msg.Notice, new { code = "old_version", text = "Please update the game." }); Finish(); return; }
                catch (Exception e) when (e is IOException or InvalidDataException) { return; }
            }
            else if (Inbox.Count < 200) Inbox.Enqueue(m);
        }
    }

    async Task Write(CancellationToken stop)
    {
        try
        {
            await foreach (byte[] m in outbox.Reader.ReadAllAsync(stop)) await socket.SendAsync(m, WebSocketMessageType.Binary, true, stop);
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived) await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", stop);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException) { Gone = true; }
    }
}

public static class Json { public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web); }

public abstract class Room
{
    public const float Grace = 20, CountdownSeconds = 3.5f;
    public static double Speed = 1;                             // only the tests change this
    public readonly Guid Id = Guid.NewGuid();
    public readonly DateTime Started = DateTime.UtcNow;
    public abstract string Mode { get; }
    public abstract IEnumerable<string> Names { get; }          // real players
    public abstract Task Run(CancellationToken stop);
    public abstract void Resume(Client c);                      // the same player came back: show the fight again
    public abstract void Drop();

    // Calls step 30 times per second until it returns false. A slow moment is caught up, but never more than 5 steps.
    protected static async Task Loop(Func<bool> step, CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(16));
        var clock = Stopwatch.StartNew();
        double done = 0, most = 5 * Duel.Tick * Speed;
        while (await timer.WaitForNextTickAsync(stop))
        {
            double now = clock.Elapsed.TotalSeconds * Speed;
            if (now - done > most) done = now - most;
            while (done + Duel.Tick <= now)
            {
                done += Duel.Tick;
                if (!step()) return;
            }
        }
    }
}

// One battle with one to twenty real players. Bots take the empty places and everybody can see who is one.
// The server runs the rules; nobody can send a winner.
public class BattleRoom : Room
{
    public readonly ModeDef Def;
    public readonly Guid[] Accounts;
    public readonly BattleHost Host;
    public readonly bool Rated, Friends;
    public string Reason = "fight";
    readonly Client[] clients;
    readonly bool[] told;
    readonly Func<BattleRoom, Task> settle;
    readonly Action<Guid, Room> release;

    public BattleRoom(ModeDef mode, IReadOnlyList<Client> people, IReadOnlyList<int> ratings, bool friends, Func<BattleRoom, Task> settle, Action<Guid, Room> release)
    {
        Def = mode;
        Friends = friends;
        this.settle = settle;
        this.release = release;
        // The strongest first, then to the teams in the order 0 1 1 0 0 1 1 0: both sides end up equally strong.
        int[] order = Enumerable.Range(0, people.Count).OrderByDescending(i => friends ? 0 : ratings[i]).ToArray();
        clients = order.Select(i => people[i]).ToArray();
        Accounts = clients.Select(c => c.Account).ToArray();
        told = new bool[clients.Length];
        int[] teams = Enumerable.Range(0, clients.Length).Select(i => mode.TwoSides ? (i + 1) / 2 % 2 : mode.Teams == 1 ? 0 : i).ToArray();
        Rated = !friends && mode.Ladder && clients.Length >= 2 && (!mode.TwoSides || teams.Count(t => t == 0) * 2 == clients.Length);
        int seed = Random.Shared.Next(1, 0xFFFFFF);
        float skill = mode.Ladder && !friends ? Profile.BotSkill((int)ratings.Average()) : 0.5f;
        Host = new BattleHost(mode, Random.Shared.Next(mode.Maps.Length), BattleHost.Fill(mode, clients.Select(c => c.Info).ToList(), skill, seed, teams), (uint)seed);
        for (int i = 0; i < clients.Length; i++) Host.Join(i, clients[i]);
    }

    public override string Mode => Def.Key;
    public override IEnumerable<string> Names => clients.Select(c => c.Info.Name);
    public Client ClientOf(int seat) => clients[seat];
    public bool Told(int seat) => told[seat];
    static bool Gone(BattleHost.Seat s) => s.GaveUp || s.Away > Grace;
    // Whoever has already fallen in a showdown may go home without a penalty.
    bool Fallen(int seat) => Def.Rule == Rule.Showdown && Host.Battle.Place[seat] > 1;
    public bool Left(BattleHost.Seat s) => Gone(s) && !Fallen(s.Index);

    public override void Resume(Client c)
    {
        int i = Array.IndexOf(Accounts, c.Account);
        if (i < 0) return;
        Client old = clients[i];
        clients[i] = c;
        c.Send(Msg.Start, Host.StartMessage(i));
        Host.Seats[i].Link = c;
        if (old != c) old.Drop();
    }

    public override void Drop() { foreach (Client c in clients) c.Drop(); }

    public override async Task Run(CancellationToken stop)
    {
        foreach (BattleHost.Seat s in Host.Seats) Host.SendStart(s);
        await Loop(() =>
        {
            if (Host.Battle.Over) return false;
            CheckLeft();
            Host.Step(null);
            return true;
        }, stop);
        await settle(this);
        foreach (Client c in clients) c.Finish();
    }

    void CheckLeft()
    {
        List<BattleHost.Seat> seats = Host.Seats;
        bool[] left = seats.Select(Gone).ToArray();
        if (left.All(l => l)) { Reason = "left"; Host.Battle.End(-1); }
        else if (Def.TwoSides)
            for (int t = 0; t < 2; t++)
            {
                int[] side = seats.Where(s => Host.Battle.Roster[s.Index].Team == t).Select(s => s.Index).ToArray();
                if (side.Length == 0 || !side.All(i => left[i])) continue;
                Reason = seats[side[0]].GaveUp ? "surrender" : "left";
                Host.Battle.End(1 - t);
            }
        if (Host.Battle.Over) return;
        // Whoever gives up a team battle may go. A bot plays on, and the battle counts as lost.
        foreach (BattleHost.Seat s in seats)
        {
            if (!s.GaveUp || told[s.Index]) continue;
            told[s.Index] = true;
            bool fallen = Fallen(s.Index);
            clients[s.Index].Send(Msg.Result, new { mode = Mode, won = false, left = !fallen, rated = Rated, waiting = fallen && Rated, place = Host.Battle.Place[s.Index], reason = fallen ? "fallen" : "surrender" });
            clients[s.Index].Finish();
            release(Accounts[s.Index], this);
        }
    }
}

// One player against monsters: season trials, the daily defense and the weekly boss hunt.
public class SoloRoom(Client client, string mode, int index, int week, int season, Func<SoloRoom, Task> settle) : Room
{
    readonly InputQueue input = new();
    SoloFeed feed = null!;
    bool surrendered;
    float away;                         // seconds without a connection
    public Encounter Encounter = null!;
    public int Kills, Stars, Boss;
    public int Trial => index;
    public int Week => week;
    public int SeasonId => season;
    public float Seconds, LastKill;
    public Client Client = client;
    public override string Mode => mode;
    public override IEnumerable<string> Names => [Client.Info.Name];
    public override void Drop() => Client.Drop();

    byte[] StartMessage(bool resumed)
    {
        var s = new MemoryStream();
        var w = new BinaryWriter(s);
        w.Write((byte)(mode == "trial" ? 1 : mode == "defense" ? 2 : 3)); w.Write((byte)(mode == "hunt" ? Boss : index)); w.Write((byte)Math.Min(255, Kills)); w.Write(resumed);
        return s.ToArray();
    }

    public override void Resume(Client c)
    {
        Client old = Client;
        c.Send(Msg.Start, StartMessage(true));
        Client = c;
        if (old != c) old.Drop();
    }

    // Everybody meets the same bosses in the same order for one week.
    public static int BossOf(int season, int week, int kills) => (int)(((uint)(season * 131 + week * 31) * 2654435761u + (uint)kills * 3u) % (uint)(Monsters.Bosses.Length - 1));

    void Begin(float health)
    {
        Boss = BossOf(season, week, Kills);
        Mission m = mode == "trial" ? Season.Trials[index] : mode == "defense" ? Season.Defense : Missions.Hunt(Kills, NetConfig.DuelLevel, Boss);
        uint seed = mode == "hunt" ? (uint)(season * 1000 + week * 100 + Kills + 1) : (uint)Random.Shared.Next(1, int.MaxValue);
        Encounter = new Encounter(m, Build.Fair(Client.Info.Class, Client.Info.Loadout), seed, health);
        feed = new SoloFeed(Encounter);
        input.Clear();
        Client.Send(Msg.Start, StartMessage(false));
    }

    void Drain()
    {
        Client c = Client;
        while (c.Read(out byte[] m))
        {
            if (m[0] == (byte)Msg.Surrender) surrendered = true;
            else if (m[0] == (byte)Msg.Command)
            {
                try { Command k = CommandCodec.Read(new BinaryReader(new MemoryStream(m, 1, m.Length - 1)), false, out ushort number); input.Put(number, k); }
                catch (Exception e) when (e is IOException or InvalidDataException) { c.Drop(); }
            }
        }
        if (c.Gone) { if (away == 0) input.Clear(); away += Duel.Tick; } else away = 0;
    }

    public override async Task Run(CancellationToken stop)
    {
        Begin(0);
        float countdown = CountdownSeconds, rest = 0;
        await Loop(() =>
        {
            Drain();
            if (surrendered || away > Grace || Seconds > 900) Encounter.Duel.Finish(1);
            Command c = input.Take(Encounter.Duel, Encounter.Hero);
            if (countdown > 0) countdown -= Duel.Tick;
            else if (!Encounter.Duel.Over) { Encounter.Step(c); Seconds += Duel.Tick; }
            byte[]? snapshot = feed.AfterTick(input.Number, countdown);
            if (snapshot != null) Client.Send(Msg.Snapshot, snapshot);
            if (!Encounter.Duel.Over) return true;
            if (mode != "hunt" || !Encounter.Won) return false;
            rest += Duel.Tick;
            if (rest < 2.5f) return true;
            rest = 0;
            Kills++;
            LastKill = Seconds;
            if (Kills >= 50) return false;
            float health = Encounter.Hero.Hp + Encounter.Hero.MaxHp * 0.5f;
            Begin(health);
            countdown = CountdownSeconds;
            return true;
        }, stop);
        Stars = Encounter.Stars();
        await settle(this);
        Client.Finish();
    }
}

public class Hub(Db db, Seasons seasons, IConfiguration config, IHostApplicationLifetime life, ILogger<Hub> log)
{
    class Waiting(Client client, ModeDef mode, int rating) { public readonly Client Client = client; public readonly ModeDef Mode = mode; public readonly int Rating = rating; public readonly DateTime Since = DateTime.UtcNow; public int Told; }
    class Lobby(string code, ModeDef mode, Client host) { public readonly string Code = code; public ModeDef Mode = mode; public readonly List<Client> People = [host]; }

    readonly List<Waiting> queue = [];
    readonly Dictionary<string, Lobby> lobbies = [];
    readonly ConcurrentDictionary<Guid, Room> active = new();
    readonly ConcurrentDictionary<Guid, Client> online = new();
    readonly object gate = new();
    readonly double fillAfter = config.GetValue("BOT_FILL_SECONDS", 20.0);
    bool pairing;

    public int Online => online.Count;
    public int Searching { get { lock (gate) return queue.Count; } }
    public IEnumerable<object> Matches => active.Values.Distinct().Select(r => new { id = r.Id, mode = r.Mode, startedAt = r.Started, players = r.Names });
    public IEnumerable<object> Players => online.Values.Select(c => new { id = c.Account, name = c.Hero.Name, vocation = c.Hero.Vocation });

    public async Task Serve(WebSocket socket, Guid account, Hero hero, string mode, string argument, CancellationToken stop)
    {
        var c = new Client(socket, account, hero);
        Task run = c.Run(stop);
        if (online.TryGetValue(account, out Client? other)) other.Drop();
        online[account] = c;
        try
        {
            Task first = await Task.WhenAny(c.InfoArrived, Task.Delay(8000, stop));
            if (first != c.InfoArrived || !c.InfoArrived.IsCompletedSuccessfully) { c.Finish(); if (!c.Gone) await Task.WhenAny(run, Task.Delay(1000, stop)); c.Drop(); return; }
            c.Info = await Checked(await c.InfoArrived, c);
            if (active.TryGetValue(account, out Room? room)) room.Resume(c);
            else await Enter(c, mode, argument);
            await run;
        }
        catch (ApiError e)
        {
            c.Send(Msg.Notice, new { code = e.Code, text = e.Message });
            c.Finish();
            await Task.WhenAny(run, Task.Delay(2000, stop));
        }
        finally
        {
            c.Drop();
            online.TryRemove(new KeyValuePair<Guid, Client>(account, c));
            lock (gate)
            {
                queue.RemoveAll(w => w.Client == c);
                Leave(c);
            }
            if (!online.ContainsKey(account)) await db.Exec("delete from matchmaking_queue where account_id = $1", account);
        }
    }

    // Name and vocation come from the database. Looks that cost runes must be owned.
    async Task<PlayerInfo> Checked(PlayerInfo p, Client c)
    {
        if ((int)p.Class != c.Hero.Vocation) throw new ApiError(409, "other_vocation", "This is not the vocation of your account.");
        var owned = (await db.All("select cosmetic_id from entitlements where account_id = $1", r => (int)r.GetInt16(0), c.Account)).ToHashSet();
        int Look(int id) { Cosmetic l = Cosmetics.Get(id); return l.Runes == 0 || owned.Contains(id) ? id : Cosmetics.Default(l.Kind).Id; }
        p.Outfit = Look(p.Outfit); p.Wings = Look(p.Wings); p.Aura = Look(p.Aura); p.Spells = Look(p.Spells); p.Title = Look(p.Title); p.Skin = Look(p.Skin);
        p.Name = c.Hero.Name;
        return p;
    }

    async Task Enter(Client c, string mode, string argument)
    {
        if (await db.Value("select value from game_config where key = 'maintenance'", "false") == "true") throw new ApiError(503, "maintenance", "The servers are being updated. Please come back soon.");
        SeasonInfo s = await seasons.Current();
        int week = s.Week(DateTime.UtcNow);
        switch (mode)
        {
            case "host":
                ModeDef? def = Modes.Get(argument) ?? Modes.All[0];
                lock (gate)
                {
                    const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
                    string code;
                    do code = string.Concat(Enumerable.Range(0, 5).Select(_ => letters[Random.Shared.Next(letters.Length)])); while (lobbies.ContainsKey(code));
                    var l = lobbies[code] = new Lobby(code, def, c);
                    Tell(l);
                    Wake();
                }
                break;
            case "join":
                lock (gate)
                {
                    if (!lobbies.TryGetValue(argument.Trim().ToUpperInvariant(), out Lobby? l) || l.People[0].Account == c.Account) throw new ApiError(404, "no_room", "There is no room with this code.");
                    if (l.People.Count >= l.Mode.Seats) throw new ApiError(409, "full", "This room is full.");
                    l.People.Add(c);
                    Tell(l);
                }
                break;
            case "trial":
                if (!int.TryParse(argument, out int trial) || !Season.TrialOpen(trial, week)) throw new ApiError(409, "closed", "This trial is not open yet.");
                Start(new SoloRoom(c, "trial", trial, week, s.Id, SettleSolo), c.Account);
                break;
            case "defense":
            case "hunt":
                Start(new SoloRoom(c, mode, 0, week, s.Id, SettleSolo), c.Account);
                break;
            default:
                ModeDef? battle = Modes.Get(mode);
                if (battle == null) throw new ApiError(400, "bad_mode", "Unknown mode.");
                if (battle.Ladder && DateTime.UtcNow >= s.EndsAt) throw new ApiError(409, "season_over", "The season just ended. A new one starts in a few minutes.");
                int rating = await db.Value("select rating from pvp_ratings where season_id = $1 and account_id = $2 and mode = $3", Scoring.StartRating, s.Id, c.Account, mode);
                await db.Exec("insert into matchmaking_queue(account_id, mode, rating) values ($1, $2, $3) on conflict (account_id) do update set mode = excluded.mode, rating = excluded.rating, joined_at = now()", c.Account, mode, rating);
                lock (gate)
                {
                    queue.RemoveAll(w => w.Client.Account == c.Account);
                    queue.Add(new Waiting(c, battle, rating));
                    Wake();
                }
                break;
        }
    }

    // ---------------- private rooms (only called inside the lock) ----------------

    static void Tell(Lobby l)
    {
        for (int i = 0; i < l.People.Count; i++)
            l.People[i].Send(Msg.Lobby, new { room = l.Code, mode = l.Mode.Key, seats = l.Mode.Seats, host = i == 0, names = l.People.Select(p => p.Info.Name) });
    }

    void Leave(Client c)
    {
        foreach (Lobby l in lobbies.Values.Where(l => l.People.Contains(c)).ToList())
        {
            if (l.People[0] == c)
            {
                lobbies.Remove(l.Code);
                foreach (Client p in l.People.Skip(1)) { p.Send(Msg.Notice, new { code = "room_closed", text = "The host closed the room." }); p.Finish(); }
            }
            else { l.People.Remove(c); Tell(l); }
        }
    }

    // The host changes the mode (one byte) or starts. A full room starts by itself.
    void Rooms()
    {
        foreach (Lobby l in lobbies.Values.ToList())
        {
            bool go = l.People.Count >= l.Mode.Seats;
            while (l.People[0].Inbox.TryDequeue(out byte[]? m))
            {
                if (m[0] == (byte)Msg.Accept) go = true;
                else if (m[0] == (byte)Msg.Lobby && m.Length > 1 && Modes.Get(m[1]) is { } mode && mode.Seats >= l.People.Count) { l.Mode = mode; Tell(l); }
            }
            foreach (Client p in l.People.Skip(1)) p.Inbox.Clear();
            if (!go || l.People.Any(p => p.Gone)) continue;
            lobbies.Remove(l.Code);
            Start(new BattleRoom(l.Mode, l.People, l.People.Select(_ => Scoring.StartRating).ToArray(), true, SettleBattle, Release), [.. l.People.Select(p => p.Account)]);
        }
    }

    // ---------------- matchmaking ----------------

    void Wake() { if (!pairing) { pairing = true; _ = Task.Run(Pair); } }

    // Puts players with a similar rating together. The longer somebody waits, the wider the search; after a while bots take the empty places.
    async Task Pair()
    {
        while (!life.ApplicationStopping.IsCancellationRequested)
        {
            lock (gate)
            {
                queue.RemoveAll(w => w.Client.Gone);
                Rooms();
                if (queue.Count == 0 && lobbies.Count == 0) { pairing = false; return; }
                foreach (ModeDef mode in Modes.All) Search(mode);
            }
            await Task.Delay(400);
        }
    }

    void Search(ModeDef mode)
    {
        List<Waiting> all = queue.Where(w => w.Mode == mode).OrderBy(w => w.Since).ToList();
        for (int i = 0; i < all.Count; i++)
        {
            Waiting first = all[i];
            double waited = (DateTime.UtcNow - first.Since).TotalSeconds, window = mode.Ladder ? 100 + 25 * waited : 100000;
            List<Waiting> near = all.Where(w => Math.Abs(w.Rating - first.Rating) <= window).OrderBy(w => w == first ? -1 : Math.Abs(w.Rating - first.Rating)).Take(mode.Seats).ToList();
            if (near.Count < mode.Seats && waited < fillAfter)
            {
                if (first.Told != near.Count)
                {
                    first.Told = near.Count;
                    first.Client.Send(Msg.Queue, new { mode = mode.Key, rating = first.Rating, people = near.Count, seats = mode.Seats, seconds = (int)Math.Ceiling(fillAfter - waited) });
                }
                continue;
            }
            foreach (Waiting w in near) { queue.Remove(w); all.Remove(w); }
            i = -1;
            Start(new BattleRoom(mode, near.Select(w => w.Client).ToList(), near.Select(w => w.Rating).ToList(), false, SettleBattle, Release), [.. near.Select(w => w.Client.Account)]);
        }
    }

    void Release(Guid account, Room room) => active.TryRemove(new KeyValuePair<Guid, Room>(account, room));

    void Start(Room room, params Guid[] accounts)
    {
        foreach (Guid a in accounts) active[a] = room;
        _ = Task.Run(async () =>
        {
            try { await db.Exec("delete from matchmaking_queue where account_id = any($1)", accounts); await room.Run(life.ApplicationStopping); }
            catch (OperationCanceledException) { }
            catch (Exception e) { log.LogError(e, "Room {Room} ({Mode}) failed", room.Id, room.Mode); room.Drop(); }
            finally { foreach (Guid a in accounts) Release(a, room); }
        });
    }

    async Task SettleBattle(BattleRoom r)
    {
        Battle b = r.Host.Battle;
        var played = r.Host.Seats.Select(s =>
        {
            Fighter f = b.Duel.Find(s.Index);
            return new Played(r.Accounts[s.Index], s.Info, s.Index, b.Roster[s.Index].Team, r.Left(s), b.Place[s.Index], f.Kills, f.Deaths, f.Assists, f.Traps, Battle.Points(f), (int)f.Dealt);
        }).ToList();
        SeasonInfo season = await seasons.Current();
        Outcome[] result = await MatchBook.Battle(db, season.Id, r.Id, r.Def, b.Map.Name, r.Rated, r.Friends, b.Roster.Count - played.Count, b.Winner, r.Reason, r.Started, played, DateTime.UtcNow);
        for (int i = 0; i < played.Count; i++)
        {
            if (r.Told(i)) continue;                // has already gone home
            Outcome o = result[i];
            r.ClientOf(i).Send(Msg.Result, new { mode = r.Mode, won = o.Score == 1, draw = o.Score == 0.5, reason = r.Reason, left = played[i].Left, rated = r.Rated, friends = r.Friends, rating = o.After, change = o.Change, place = played[i].Place });
        }
        log.LogInformation("Battle {Match} {Mode} finished: winner {Winner}, {Reason}, {People} players, rated {Rated}", r.Id, r.Mode, b.Winner, r.Reason, played.Count, r.Rated);
    }

    async Task SettleSolo(SoloRoom r)
    {
        int score = 0, vocation = (int)r.Client.Info.Class;
        Guid account = r.Client.Account;
        bool won = (r.Stars & 1) != 0;
        if (r.Mode == "trial") score = await seasons.TrialDone(r.SeasonId, account, vocation, r.Trial, r.Stars, r.Encounter.Clock, r.Id);
        else if (r.Mode == "defense") await seasons.DefenseDone(r.SeasonId, account, won, DateTime.UtcNow);
        else await seasons.HuntDone(r.SeasonId, account, vocation, r.Week, r.Kills, r.LastKill, r.Id);
        r.Client.Send(Msg.Result, new { mode = r.Mode, won = won || r.Kills > 0, stars = r.Stars, score, kills = r.Kills, seconds = r.Encounter.Clock });
    }
}
