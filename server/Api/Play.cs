using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using RuneTrap.Core;

namespace RuneTrap.Api;

// One connected phone.
public class Client(WebSocket socket, Guid account, Player player) : IChannel
{
    readonly Channel<byte[]> outbox = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(120) { SingleReader = true });
    public readonly ConcurrentQueue<byte[]> Inbox = new();
    readonly TaskCompletionSource<PlayerInfo> info = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Guid Account => account;
    public Player Player => player;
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

// One match on the server. Only real players: an empty place stays empty until somebody comes. Nobody can send a winner,
// the server runs the rules itself.
public class Room
{
    public const float Grace = 20;                              // seconds to come back after a lost connection
    public static double Speed = 1;                             // only the tests change this

    class Someone { public required Guid Account; public required Client Client; public required MatchHost.Seat Seat; public float Joined; public bool Gone; public Played? Done; }

    public readonly Guid Id = Guid.NewGuid();
    public readonly DateTime Started = DateTime.UtcNow;
    public readonly ModeDef Def;
    public readonly MatchHost Host;
    public readonly bool Friends, Rated;
    public string Reason = "fight";
    readonly List<Someone> people = [];
    readonly Queue<Client> coming = new();
    readonly object gate = new();
    readonly Func<Room, IReadOnlyList<Played>, Task<Outcome[]>> settle;
    readonly Action<Guid, Room> release;
    readonly Action<Client> refuse;                             // too late for this match: search again

    public Room(ModeDef mode, IReadOnlyList<Client> clients, IReadOnlyList<int> ratings, bool friends, Func<Room, IReadOnlyList<Played>, Task<Outcome[]>> settle, Action<Guid, Room> release, Action<Client> refuse)
    {
        Def = mode; Friends = friends; this.settle = settle; this.release = release; this.refuse = refuse;
        Host = new MatchHost(mode, mode.Maps[Random.Shared.Next(mode.Maps.Length)], Random.Shared.Next(1, 0xFFFFFF));
        // The strongest first, then to the teams in the order 0 1 1 0 0 1 1 0: both sides end up equally strong.
        int[] order = Enumerable.Range(0, clients.Count).OrderByDescending(i => friends ? 0 : ratings[i]).ToArray();
        for (int i = 0; i < order.Length; i++) Add(clients[order[i]], mode.TwoSides ? (i + 1) / 2 % 2 : 0);
        Rated = !friends && mode.Ladder && clients.Count >= 2 && (!mode.TwoSides || clients.Count % 2 == 0);
    }

    Someone Add(Client c, int team)
    {
        var s = new Someone { Account = c.Account, Client = c, Seat = Host.Join(c.Info, team, c), Joined = Host.Match.Played };
        lock (gate) people.Add(s);
        return s;
    }

    public string Mode => Def.Key;
    public string[] Names { get { lock (gate) return people.Where(p => !p.Gone).Select(p => p.Client.Info.Name).ToArray(); } }
    // Places for somebody who comes later. Read by the matchmaking, decided by the match itself.
    public volatile int Free;
    public void Offer(Client c) { lock (gate) coming.Enqueue(c); Interlocked.Decrement(ref Free); }

    // The same player came back: show the match again.
    public void Resume(Client c)
    {
        Someone? s; lock (gate) s = people.LastOrDefault(p => p.Account == c.Account && !p.Gone);
        if (s == null) { c.Finish(); return; }
        Client old = s.Client;
        s.Client = c;
        c.Send(Msg.Start, Host.StartMessage(s.Seat.Index));
        s.Seat.Link = c;
        if (old != c) old.Drop();
    }

    public void Drop() { lock (gate) foreach (Someone s in people) s.Client.Drop(); }

    // Runs the match 30 times per second until it is over. A slow moment is caught up, but never more than 5 steps.
    public async Task Run(CancellationToken stop)
    {
        foreach (Someone s in people) Host.SendStart(s.Seat);
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(16));
        var clock = Stopwatch.StartNew();
        double done = 0, most = 5 * Fight.Tick * Speed;
        while (!Host.Match.Over && await timer.WaitForNextTickAsync(stop))
        {
            double now = clock.Elapsed.TotalSeconds * Speed;
            if (now - done > most) done = now - most;
            while (done + Fight.Tick <= now && !Host.Match.Over) { done += Fight.Tick; Welcome(); Host.Step(); Farewell(); }
        }
        Free = 0;
        await End();
    }

    void Welcome()
    {
        lock (gate)
            while (coming.TryDequeue(out Client? c))
            {
                if (c.Gone) { release(c.Account, this); continue; }
                int team = Host.Match.Open ? Host.Match.FreeTeam() : -1;
                if (team < 0) { release(c.Account, this); refuse(c); continue; }
                Someone s = Add(c, team);
                Host.SendStart(s.Seat); Host.SendRoster(s.Seat);
            }
        Free = Friends || !Host.Match.Open ? 0 : Math.Max(0, Def.Seats - Host.Match.Present);
    }

    // Whoever gives up or stays away too long: the place is free again and the match counts as lost for them.
    void Farewell()
    {
        foreach (Someone s in people)
        {
            if (s.Gone || Host.Match.Over || !(s.Seat.GaveUp || s.Seat.Away > Grace)) continue;
            s.Gone = true;
            s.Done = Of(s, true);
            Host.Leave(s.Seat);
            if (s.Seat.GaveUp) { Tally t = s.Done.T; s.Client.Send(Msg.Result, Answer(new Outcome(0, 0, 0, 0, 0, 0, false), s.Done)); s.Client.Finish(); }
            release(s.Account, this);
            if (people.All(p => p.Gone)) { Reason = "left"; Host.Match.End(-1); }
        }
    }

    Played Of(Someone s, bool left)
    {
        Match m = Host.Match;
        Soldier me = m.Fight.Soldiers[s.Seat.Index];
        int place = Def.TwoSides ? 0 : 1 + m.Fight.Soldiers.Count(o => !o.Gone && o != me && o.Kills > me.Kills);
        return new Played(s.Account, s.Client.Info, s.Seat.Index, me.Team, left, s.Joined > Def.Seconds * (Def.Rounds ? 1 : 0.3f), place, Tally.Of(me, m.Played - s.Joined));
    }

    async Task End()
    {
        // Somebody who came back to life in the place of a leaver is a different entry, so everybody is stored exactly once.
        var all = new List<Played>(); var who = new List<Someone>();
        foreach (Someone s in people.AsEnumerable().Reverse()) { if (who.Any(w => w.Account == s.Account)) continue; who.Add(s); all.Add(s.Done ?? Of(s, false)); }
        lock (gate) while (coming.TryDequeue(out Client? c)) { release(c.Account, this); if (!c.Gone) refuse(c); }
        Outcome[] result = await settle(this, all);
        for (int i = 0; i < who.Count; i++)
        {
            if (who[i].Gone) continue;                  // has already gone home
            who[i].Client.Send(Msg.Result, Answer(result[i], all[i]));
            who[i].Client.Finish();
        }
    }

    object Answer(Outcome o, Played p) => new
    {
        mode = Def.Key, map = Host.Match.Map.Id, score = o.Score, left = p.Left, reason = Reason, friends = Friends, rated = Rated, rating = o.After, change = o.Change, rankPoints = o.RankPoints, @double = o.Double, place = o.Today,
        kills = p.T.Kills, deaths = p.T.Deaths, assists = p.T.Assists, headshots = p.T.Headshots, knife = p.T.Knife, nade = p.T.Nade, sniper = p.T.Sniper, pistol = p.T.Pistol, damage = p.T.Damage, captures = p.T.Captures, bombs = p.T.Bombs, streak = p.T.Streak, points = p.T.Points, seconds = p.T.Seconds
    };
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
    // A full match is best. After this many seconds half of it is enough, after twice as long two players are.
    readonly double patience = config.GetValue("SEARCH_SECONDS", 12.0);
    bool pairing;

    public int Online => online.Count;
    public int Searching { get { lock (gate) return queue.Count; } }
    public IEnumerable<object> Matches => active.Values.Distinct().Select(r => new { id = r.Id, mode = r.Mode, map = r.Host.Match.Map.Name, startedAt = r.Started, players = r.Names });
    public IEnumerable<object> Players => online.Values.Select(c => new { id = c.Account, name = c.Player.Name, man = c.Player.Man });

    public async Task Serve(WebSocket socket, Guid account, Player player, string mode, string argument, CancellationToken stop)
    {
        var c = new Client(socket, account, player);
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
            lock (gate) { queue.RemoveAll(w => w.Client == c); Leave(c); }
            if (!online.ContainsKey(account)) await db.Exec("delete from matchmaking_queue where account_id = $1", account);
        }
    }

    // The name comes from the database. Looks that cost runes must be owned.
    async Task<PlayerInfo> Checked(PlayerInfo p, Client c)
    {
        var owned = (await db.All("select cosmetic_id from entitlements where account_id = $1", r => (int)r.GetInt16(0), c.Account)).ToHashSet();
        int Look(int id) { Cosmetic l = Cosmetics.Get(id); return l.Runes == 0 || owned.Contains(id) ? id : Cosmetics.Default(l.Kind).Id; }
        p.Outfit = Look(p.Outfit); p.Title = Look(p.Title); p.Dance = Look(p.Dance); for (int i = 0; i < p.Skins.Length; i++) p.Skins[i] = Look(p.Skins[i]);
        p.Name = c.Player.Name;
        return p;
    }

    async Task Enter(Client c, string mode, string argument)
    {
        if (await db.Value("select value from game_config where key = 'maintenance'", "false") == "true") throw new ApiError(503, "maintenance", "The servers are being updated. Please come back soon.");
        SeasonInfo s = await seasons.Current();
        switch (mode)
        {
            case "host":
                lock (gate)
                {
                    const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
                    string code;
                    do code = string.Concat(Enumerable.Range(0, 5).Select(_ => letters[Random.Shared.Next(letters.Length)])); while (lobbies.ContainsKey(code));
                    Tell(lobbies[code] = new Lobby(code, Modes.Get(argument) ?? Modes.All[0], c));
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
            default:
                ModeDef? def = Modes.Get(mode);
                if (def == null) throw new ApiError(400, "bad_mode", "Unknown mode.");
                if (def.Ladder && DateTime.UtcNow >= s.EndsAt) throw new ApiError(409, "season_over", "The season just ended. A new one starts in a few minutes.");
                int rating = await db.Value("select rating from pvp_ratings where season_id = $1 and account_id = $2 and mode = $3", Scoring.StartRating, s.Id, c.Account, mode);
                await db.Exec("insert into matchmaking_queue(account_id, mode, rating) values ($1, $2, $3) on conflict (account_id) do update set mode = excluded.mode, rating = excluded.rating, joined_at = now()", c.Account, mode, rating);
                Search(c, def, rating);
                break;
        }
    }

    void Search(Client c, ModeDef mode, int rating) { lock (gate) { queue.RemoveAll(w => w.Client.Account == c.Account); queue.Add(new Waiting(c, mode, rating)); Wake(); } }

    // ---------------- private rooms (only called inside the lock) ----------------

    static void Tell(Lobby l)
    {
        for (int i = 0; i < l.People.Count; i++)
            l.People[i].Send(Msg.Lobby, new { code = l.Code, mode = l.Mode.Key, seats = l.Mode.Seats, host = i == 0, names = l.People.Select(p => p.Info.Name) });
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
                if (m[0] == (byte)Msg.Accept) go |= l.People.Count >= 2;
                else if (m[0] == (byte)Msg.Lobby && m.Length > 1 && Modes.Get(m[1]) is { } mode && mode.Seats >= l.People.Count) { l.Mode = mode; Tell(l); }
            }
            foreach (Client p in l.People.Skip(1)) p.Inbox.Clear();
            if (!go || l.People.Any(p => p.Gone)) continue;
            lobbies.Remove(l.Code);
            Start(l.Mode, l.People, l.People.Select(_ => Scoring.StartRating).ToArray(), true);
        }
    }

    // ---------------- matchmaking ----------------

    void Wake() { if (!pairing) { pairing = true; _ = Task.Run(Pair); } }

    // First into matches that still have a free place, then new matches with players of a similar rating. The longer somebody waits,
    // the wider the search and the smaller a match may be. Everybody in it is a real player.
    async Task Pair()
    {
        while (!life.ApplicationStopping.IsCancellationRequested)
        {
            lock (gate)
            {
                queue.RemoveAll(w => w.Client.Gone);
                Rooms();
                if (queue.Count == 0 && lobbies.Count == 0) { pairing = false; return; }
                foreach (ModeDef mode in Modes.All) { Fill(mode); Gather(mode); }
            }
            await Task.Delay(400);
        }
    }

    void Fill(ModeDef mode)
    {
        foreach (Room r in active.Values.Distinct().Where(r => r.Def == mode && r.Free > 0).OrderBy(r => r.Free).ToList())
            while (r.Free > 0 && queue.Find(w => w.Mode == mode) is { } w) { queue.Remove(w); active[w.Client.Account] = r; r.Offer(w.Client); Forget(w.Client.Account); }
    }

    void Gather(ModeDef mode)
    {
        List<Waiting> all = queue.Where(w => w.Mode == mode).OrderBy(w => w.Since).ToList();
        for (int i = 0; i < all.Count; i++)
        {
            Waiting first = all[i];
            double waited = (DateTime.UtcNow - first.Since).TotalSeconds, window = 150 + 40 * waited;
            int need = waited < patience ? mode.Seats : waited < 2 * patience ? Math.Max(2, mode.Seats / 2) : 2;
            List<Waiting> near = all.Where(w => Math.Abs(w.Rating - first.Rating) <= window).OrderBy(w => w == first ? -1 : Math.Abs(w.Rating - first.Rating)).Take(mode.Seats).ToList();
            // Two equal teams. The last one waits for the next match, or comes in as soon as this one has started.
            if (mode.TwoSides && near.Count % 2 == 1 && near.Count > 1) near.RemoveAt(near.Count - 1);
            if (near.Count < need)
            {
                int told = near.Count * 100 + need;
                if (first.Told != told) { first.Told = told; first.Client.Send(Msg.Queue, new { mode = mode.Key, rating = first.Rating, found = near.Count, need, seats = mode.Seats, waited = (int)waited }); }
                continue;
            }
            foreach (Waiting w in near) { queue.Remove(w); all.Remove(w); }
            i = -1;
            Start(mode, near.Select(w => w.Client).ToList(), near.Select(w => w.Rating).ToList(), false);
        }
    }

    void Release(Guid account, Room room) => active.TryRemove(new KeyValuePair<Guid, Room>(account, room));
    void Forget(params Guid[] accounts) => _ = db.Exec("delete from matchmaking_queue where account_id = any($1)", accounts);

    void Start(ModeDef mode, IReadOnlyList<Client> clients, IReadOnlyList<int> ratings, bool friends)
    {
        var room = new Room(mode, clients, ratings, friends, Settle, Release, c => Search(c, mode, Scoring.StartRating));
        Guid[] accounts = clients.Select(c => c.Account).ToArray();
        foreach (Guid a in accounts) active[a] = room;
        Forget(accounts);
        _ = Task.Run(async () =>
        {
            try { await room.Run(life.ApplicationStopping); }
            catch (OperationCanceledException) { }
            catch (Exception e) { log.LogError(e, "Match {Match} ({Mode}) failed", room.Id, room.Mode); room.Drop(); }
            finally { foreach (KeyValuePair<Guid, Room> a in active.Where(a => a.Value == room).ToList()) active.TryRemove(a); }
        });
    }

    async Task<Outcome[]> Settle(Room r, IReadOnlyList<Played> played)
    {
        SeasonInfo season = await seasons.Current();
        Match m = r.Host.Match;
        Outcome[] result = await MatchBook.Store(db, season.Id, r.Id, r.Def, m.Map.Name, r.Rated, r.Friends, m.Winner, r.Reason, r.Started, played, DateTime.UtcNow);
        log.LogInformation("Match {Match} {Mode} on {Map} finished: winner {Winner}, {Players} players, {Seconds} s, rated {Rated}", r.Id, r.Mode, m.Map.Name, m.Winner, played.Count, (int)m.Played, r.Rated);
        return result;
    }
}
