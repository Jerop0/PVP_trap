using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using RuneTrap.Core;

namespace RuneTrap.Api;

// One connected phone.
public class Client(WebSocket socket, Guid account, Hero hero)
{
    readonly Channel<byte[]> outbox = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(120) { SingleReader = true });
    public readonly ConcurrentQueue<byte[]> Inbox = new();
    readonly TaskCompletionSource<PlayerInfo> info = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Guid Account => account;
    public Hero Hero => hero;
    public PlayerInfo Info { get; set; }
    public Task<PlayerInfo> InfoArrived => info.Task;
    public volatile bool Gone;

    public void Send(Msg type, byte[] data)
    {
        if (Gone) return;
        var m = new byte[data.Length + 1];
        m[0] = (byte)type;
        data.CopyTo(m, 1);
        if (!outbox.Writer.TryWrite(m)) Drop();        // far too slow: let it reconnect
    }

    public void Send(Msg type, object json) => Send(type, JsonSerializer.SerializeToUtf8Bytes(json, Json.Options));
    public void Finish() => outbox.Writer.TryComplete();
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
            if (++inSecond > 120 || size == 0) return;     // flooding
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

public class Seat(Client client)
{
    public readonly Guid Account = client.Account;
    public readonly PlayerInfo Info = client.Info;
    public Client Client = client;
    public readonly CommandBuffer Input = new();
    public bool Accepted, Surrendered;
    public float Away;                  // seconds without a connection

    // Reads everything the phone sent since the last tick.
    public void Drain(bool flip)
    {
        while (Client.Inbox.TryDequeue(out byte[]? m))
        {
            if (m[0] == (byte)Msg.Accept) Accepted = true;
            else if (m[0] == (byte)Msg.Surrender) Surrendered = true;
            else if (m[0] == (byte)Msg.Command)
            {
                try { Input.Put(CommandCodec.Read(new BinaryReader(new MemoryStream(m, 1, m.Length - 1)), flip)); }
                catch (Exception e) when (e is IOException or InvalidDataException) { Client.Drop(); }
            }
        }
        if (Client.Gone) { if (Away == 0) Input.Clear(); Away += Duel.Tick; } else Away = 0;
    }
}

public abstract class Room
{
    public const float Grace = 20, CountdownSeconds = 3.5f;
    public readonly Guid Id = Guid.NewGuid();
    public readonly DateTime Started = DateTime.UtcNow;
    public Seat[] Seats = [];
    public abstract string Mode { get; }
    public abstract byte[] StartMessage(int side, bool resumed);
    public abstract Task Run(CancellationToken stop);

    // The same player came back: hand over the new connection and show the fight again.
    public void Resume(Client c)
    {
        int side = Array.FindIndex(Seats, s => s.Account == c.Account);
        if (side < 0) return;
        Client old = Seats[side].Client;
        Seats[side].Client = c;
        if (old != c) old.Drop();
        c.Send(Msg.Start, StartMessage(side, true));
    }

    // Calls step 30 times per second until it returns false. A slow moment is caught up, but never more than 5 steps.
    protected static async Task Loop(Func<bool> step, CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(16));
        var clock = Stopwatch.StartNew();
        double done = 0;
        while (await timer.WaitForNextTickAsync(stop))
        {
            double now = clock.Elapsed.TotalSeconds;
            if (now - done > 5 * Duel.Tick) done = now - 5 * Duel.Tick;
            while (done + Duel.Tick <= now)
            {
                done += Duel.Tick;
                if (!step()) return;
            }
        }
    }
}

// Two players. The server runs the rules; nobody can send a winner.
public class DuelRoom(Seat a, Seat b, string mode, Func<DuelRoom, string, Task> settle) : Room
{
    public readonly Duel Duel = new(Build.Fair(a.Info.Class, a.Info.Loadout), Build.Fair(b.Info.Class, b.Info.Loadout), Arenas.Court, 0, (uint)Random.Shared.Next(1, int.MaxValue));
    public override string Mode => mode;

    public override byte[] StartMessage(int side, bool resumed)
    {
        var s = new MemoryStream();
        var w = new BinaryWriter(s);
        w.Write((byte)0); w.Write((byte)side); w.Write((byte)(mode == "ranked" ? 1 : 0)); w.Write((byte)0); w.Write(resumed);
        w.Write(Seats[1 - side].Info.Write());
        return s.ToArray();
    }

    public override async Task Run(CancellationToken stop)
    {
        Seats = [a, b];
        for (int i = 0; i < 2; i++) Seats[i].Client.Send(Msg.Found, new { name = Seats[1 - i].Info.Name, vocation = (int)Seats[1 - i].Info.Class, seconds = 12 });

        float wait = 12;
        await Loop(() =>
        {
            foreach (Seat s in Seats) s.Drain(false);
            wait -= Duel.Tick;
            return wait > 0 && !Seats.All(s => s.Accepted) && !Seats.Any(s => s.Client.Gone || s.Surrendered);
        }, stop);
        if (!Seats.All(s => s.Accepted))
        {
            foreach (Seat s in Seats) { s.Client.Send(Msg.Notice, new { code = s.Accepted ? "requeue" : "missed", text = s.Accepted ? "The other player was not ready." : "You were not ready in time." }); s.Client.Finish(); }
            return;
        }

        for (int i = 0; i < 2; i++) { Seats[i].Input.Clear(); Seats[i].Client.Send(Msg.Start, StartMessage(i, false)); }
        float countdown = CountdownSeconds;
        string reason = "fight";
        await Loop(() =>
        {
            for (int i = 0; i < 2; i++) Seats[i].Drain(i == 1);
            for (int i = 0; i < 2 && !Duel.Over; i++)
            {
                if (Seats[i].Surrendered) { reason = "surrender"; Duel.Finish(1 - i); }
                else if (Seats[i].Away > Grace) { reason = "left"; Duel.Finish(1 - i); }
            }
            if (countdown > 0) countdown -= Duel.Tick;
            else if (!Duel.Over) Duel.Step(Seats[0].Input.Take(Duel, Duel.Fighters[0]), Seats[1].Input.Take(Duel, Duel.Fighters[1]));
            byte[] snapshot = Codec.Write(Duel, null);
            foreach (Seat s in Seats) s.Client.Send(Msg.Snapshot, snapshot);
            return !Duel.Over;
        }, stop);
        await settle(this, reason);
        foreach (Seat s in Seats) s.Client.Finish();
    }
}

// One player against monsters: season trials, the daily defense and the weekly boss hunt.
public class SoloRoom(Seat seat, string mode, int index, int week, int season, Func<SoloRoom, Task> settle) : Room
{
    public Encounter Encounter = null!;
    public int Kills, Stars, Boss;
    public int Trial => index;
    public int Week => week;
    public int SeasonId => season;
    public float Seconds, LastKill;
    public Seat Player => seat;
    public override string Mode => mode;

    public override byte[] StartMessage(int side, bool resumed)
    {
        var s = new MemoryStream();
        var w = new BinaryWriter(s);
        w.Write((byte)(mode == "trial" ? 1 : mode == "defense" ? 2 : 3)); w.Write((byte)0); w.Write((byte)(mode == "hunt" ? Boss : index)); w.Write((byte)Math.Min(255, Kills)); w.Write(resumed);
        return s.ToArray();
    }

    // Everybody meets the same bosses in the same order for one week.
    public static int BossOf(int season, int week, int kills) => (int)(((uint)(season * 131 + week * 31) * 2654435761u + (uint)kills * 3u) % (uint)(Monsters.Bosses.Length - 1));

    void Begin(float health)
    {
        Boss = BossOf(season, week, Kills);
        Mission m = mode == "trial" ? Season.Trials[index] : mode == "defense" ? Season.Defense : Missions.Hunt(Kills, NetConfig.DuelLevel, Boss);
        uint seed = mode == "hunt" ? (uint)(season * 1000 + week * 100 + Kills + 1) : (uint)Random.Shared.Next(1, int.MaxValue);
        Encounter = new Encounter(m, Build.Fair(seat.Info.Class, seat.Info.Loadout), seed, health);
        seat.Input.Clear();
        seat.Client.Send(Msg.Start, StartMessage(0, false));
    }

    public override async Task Run(CancellationToken stop)
    {
        Seats = [seat];
        Begin(0);
        float countdown = CountdownSeconds, rest = 0;
        await Loop(() =>
        {
            seat.Drain(false);
            if (seat.Surrendered || seat.Away > Grace || Seconds > 900) Encounter.Duel.Finish(1);
            if (countdown > 0) countdown -= Duel.Tick;
            else if (!Encounter.Duel.Over) { Encounter.Step(seat.Input.Take(Encounter.Duel, Encounter.Hero)); Seconds += Duel.Tick; }
            seat.Client.Send(Msg.Snapshot, Codec.Write(Encounter.Duel, Encounter));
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
        seat.Client.Finish();
    }
}

public class Hub(Db db, Seasons seasons, IHostApplicationLifetime life, ILogger<Hub> log)
{
    record Waiting(Client Client, string Mode, int Rating, DateTime Since);
    readonly List<Waiting> queue = [];
    readonly Dictionary<string, Client> rooms = [];
    readonly ConcurrentDictionary<Guid, Room> active = new();
    readonly ConcurrentDictionary<Guid, Client> online = new();
    readonly object gate = new();
    bool pairing;

    public int Online => online.Count;
    public int Searching { get { lock (gate) return queue.Count; } }
    public IEnumerable<object> Matches => active.Values.Distinct().Select(r => new { id = r.Id, mode = r.Mode, startedAt = r.Started, players = r.Seats.Select(s => s.Info.Name) });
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
                foreach (string key in rooms.Where(r => r.Value == c).Select(r => r.Key).ToList()) rooms.Remove(key);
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
        p.Outfit = Look(p.Outfit); p.Wings = Look(p.Wings); p.Aura = Look(p.Aura); p.Spells = Look(p.Spells); p.Title = Look(p.Title);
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
            case "ranked":
            case "casual":
                if (mode == "ranked" && DateTime.UtcNow >= s.EndsAt) throw new ApiError(409, "season_over", "The season just ended. A new one starts in a few minutes.");
                int rating = await db.Value("select rating from pvp_ratings where season_id = $1 and account_id = $2", Scoring.StartRating, s.Id, c.Account);
                await db.Exec("insert into matchmaking_queue(account_id, mode, rating) values ($1, $2, $3) on conflict (account_id) do update set mode = excluded.mode, rating = excluded.rating, joined_at = now()", c.Account, mode, rating);
                lock (gate)
                {
                    queue.RemoveAll(w => w.Client.Account == c.Account);
                    queue.Add(new Waiting(c, mode, rating, DateTime.UtcNow));
                    if (!pairing) { pairing = true; _ = Task.Run(Pair); }
                }
                c.Send(Msg.Queue, new { mode, rating });
                break;
            case "host":
                string code;
                lock (gate)
                {
                    const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
                    do code = string.Concat(Enumerable.Range(0, 5).Select(_ => letters[Random.Shared.Next(letters.Length)])); while (rooms.ContainsKey(code));
                    rooms[code] = c;
                }
                c.Send(Msg.Queue, new { mode = "room", room = code });
                break;
            case "join":
                Client? friend;
                lock (gate) if (!rooms.Remove(argument.Trim().ToUpperInvariant(), out friend)) friend = null;
                if (friend == null || friend.Gone || friend.Account == c.Account) throw new ApiError(404, "no_room", "There is no room with this code.");
                Start(new DuelRoom(new Seat(friend), new Seat(c), "room", SettleDuel), friend.Account, c.Account);
                break;
            case "trial":
                if (!int.TryParse(argument, out int trial) || !Season.TrialOpen(trial, week)) throw new ApiError(409, "closed", "This trial is not open yet.");
                Start(new SoloRoom(new Seat(c), "trial", trial, week, s.Id, SettleSolo), c.Account);
                break;
            case "defense":
            case "hunt":
                Start(new SoloRoom(new Seat(c), mode, 0, week, s.Id, SettleSolo), c.Account);
                break;
            default: throw new ApiError(400, "bad_mode", "Unknown mode.");
        }
    }

    // Pairs players with a similar rating. The longer somebody waits, the wider the search.
    async Task Pair()
    {
        while (!life.ApplicationStopping.IsCancellationRequested)
        {
            lock (gate)
            {
                queue.RemoveAll(w => w.Client.Gone);
                if (queue.Count == 0) { pairing = false; return; }
                for (int i = 0; i < queue.Count; i++)
                {
                    Waiting a = queue[i];
                    Waiting? best = queue.Skip(i + 1).Where(b => b.Mode == a.Mode && b.Client.Account != a.Client.Account && Math.Abs(a.Rating - b.Rating) <= Window(a, b)).MinBy(b => Math.Abs(a.Rating - b.Rating));
                    if (best == null) continue;
                    queue.Remove(a);
                    queue.Remove(best);
                    i--;
                    Start(new DuelRoom(new Seat(a.Client), new Seat(best.Client), a.Mode, SettleDuel), a.Client.Account, best.Client.Account);
                }
            }
            await Task.Delay(400);
        }
    }

    static double Window(Waiting a, Waiting b) => a.Mode == "casual" ? 100000 : 100 + 25 * Math.Max((DateTime.UtcNow - a.Since).TotalSeconds, (DateTime.UtcNow - b.Since).TotalSeconds);

    void Start(Room room, params Guid[] accounts)
    {
        foreach (Guid a in accounts) active[a] = room;
        _ = Task.Run(async () =>
        {
            try { await db.Exec("delete from matchmaking_queue where account_id = any($1)", accounts); await room.Run(life.ApplicationStopping); }
            catch (OperationCanceledException) { }
            catch (Exception e) { log.LogError(e, "Room {Room} ({Mode}) failed", room.Id, room.Mode); foreach (Seat s in room.Seats) s.Client.Drop(); }
            finally { foreach (Guid a in accounts) active.TryRemove(new KeyValuePair<Guid, Room>(a, room)); }
        });
    }

    async Task SettleDuel(DuelRoom r, string reason)
    {
        double score = r.Duel.Winner == 0 ? 1 : r.Duel.Winner == 1 ? 0 : 0.5;
        var result = await MatchBook.Duel(db, (await seasons.Current()).Id, r.Id, r.Mode, r.Seats[0], r.Seats[1], score, reason, r.Started, r.Duel.Fighters[0].Dealt, r.Duel.Fighters[1].Dealt);
        for (int i = 0; i < 2; i++)
            r.Seats[i].Client.Send(Msg.Result, new { mode = r.Mode, won = r.Duel.Winner == i, draw = r.Duel.Winner < 0, reason, rating = result[i].After, change = result[i].Change });
        log.LogInformation("Duel {Match} {Mode} finished: winner {Winner}, {Reason}", r.Id, r.Mode, r.Duel.Winner, reason);
    }

    async Task SettleSolo(SoloRoom r)
    {
        int score = 0, vocation = (int)r.Player.Info.Class;
        bool won = (r.Stars & 1) != 0;
        if (r.Mode == "trial") score = await seasons.TrialDone(r.SeasonId, r.Player.Account, vocation, r.Trial, r.Stars, r.Encounter.Clock, r.Id);
        else if (r.Mode == "defense") await seasons.DefenseDone(r.SeasonId, r.Player.Account, won, DateTime.UtcNow);
        else await seasons.HuntDone(r.SeasonId, r.Player.Account, vocation, r.Week, r.Kills, r.LastKill, r.Id);
        r.Player.Client.Send(Msg.Result, new { mode = r.Mode, won = won || r.Kills > 0, stars = r.Stars, score, kills = r.Kills, seconds = r.Encounter.Clock });
    }
}

public static class MatchBook
{
    // Stores one duel and moves both ratings in a single transaction. The match id is unique, so it can only count once.
    public static Task<(int Before, int After, int Change)[]> Duel(Db db, int season, Guid match, string mode, Seat a, Seat b, double score, string reason, DateTime started, float damageA, float damageB) => db.Tx(async q =>
    {
        bool ranked = mode == "ranked";
        await q.Exec("insert into matches(id, season_id, mode, rules, started_at, finished_at, reason) values ($1, $2, $3, $4, $5, now(), $6)", match, season, mode, (int)NetConfig.Version, started, reason);
        var seats = new[] { a, b };
        var before = new int[2];
        if (ranked)
        {
            // Always lock in the same order, so two results never wait for each other.
            foreach (Seat s in seats.OrderBy(s => s.Account)) await q.Exec("insert into pvp_ratings(season_id, account_id) values ($1, $2) on conflict do nothing", season, s.Account);
            foreach (Seat s in seats.OrderBy(s => s.Account)) before[Array.IndexOf(seats, s)] = await q.Value("select rating from pvp_ratings where season_id = $1 and account_id = $2 for update", 1000, season, s.Account);
        }
        int change = ranked ? Scoring.Elo(before[0], before[1], score) : 0;
        if (ranked)
        {
            // Two friends cannot push one of them up: from the fourth game against each other on a day, nothing changes.
            long today = await q.Value("""
                select count(*) from matches m join match_participants x on x.match_id = m.id and x.account_id = $1 join match_participants y on y.match_id = m.id and y.account_id = $2
                where m.mode = 'ranked' and m.finished_at > now() - interval '1 day'
                """, 0L, a.Account, b.Account);
            if (today >= 3) change = 0;
        }
        var result = new (int, int, int)[2];
        for (int i = 0; i < 2; i++)
        {
            double mine = i == 0 ? score : 1 - score;
            int delta = i == 0 ? change : -change, after = Math.Max(0, before[i] + delta);
            Loadout l = seats[i].Info.Loadout;
            await q.Exec("insert into match_participants values ($1, $2, $3, $4, $5)", match, (short)i, seats[i].Account, (short)seats[i].Info.Class, $"{l.A},{l.B},{l.C},{l.Passive}");
            await q.Exec("insert into match_results values ($1, $2, $3, $4, $5, $6)", match, (short)i, (float)mine, ranked ? before[i] : null, delta, (int)(i == 0 ? damageA : damageB));
            if (ranked)
            {
                await q.Exec("""
                    update pvp_ratings set rating = $3, peak = greatest(peak, $3), wins = wins + $4, losses = losses + $5, draws = draws + $6,
                        streak = case when $4 = 1 then streak + 1 when $5 = 1 then 0 else streak end, best_streak = greatest(best_streak, streak + $4)
                    where season_id = $1 and account_id = $2
                    """, season, seats[i].Account, after, mine == 1 ? 1 : 0, mine == 0 ? 1 : 0, mine == 0.5 ? 1 : 0);
                await q.Exec("insert into season_progress(season_id, account_id, pass_xp) values ($1, $2, $3) on conflict (season_id, account_id) do update set pass_xp = season_progress.pass_xp + excluded.pass_xp", season, seats[i].Account, Season.PassXp(mine == 1, false));
                await Seasons.Recount(q, season, seats[i].Account, (int)seats[i].Info.Class);
            }
            result[i] = (before[i], after, after - before[i]);
        }
        return result;
    });

    public static Task<List<object>> History(Db db, Guid account) => db.All<object>("""
        select m.id, m.mode, m.finished_at, m.reason, r.score, r.rating_change, coalesce(c.name, 'Unknown'), o.vocation
        from match_participants p join matches m on m.id = p.match_id join match_results r on r.match_id = m.id and r.side = p.side
        join match_participants o on o.match_id = m.id and o.side <> p.side left join characters c on c.account_id = o.account_id
        where p.account_id = $1 order by m.finished_at desc limit 50
        """, r => new { id = r.GetGuid(0), mode = r.GetString(1), at = r.GetDateTime(2), reason = r.GetString(3), score = r.GetFloat(4), change = r.GetInt32(5), foe = r.GetString(6), foeVocation = r.GetInt16(7) }, account);
}
