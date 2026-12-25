using RuneTrap.Core;
using Xunit;
using Xunit.Abstractions;

namespace RuneTrap.Tests;

// Ways over a map, one metre per step. Finds out whether a place can be reached, and leads the players of the tests.
public class Ways
{
    readonly World world; readonly MapDef map; readonly Dictionary<(int, int, int), List<(int, int, int)>> back = []; readonly Dictionary<(int, int, int), V3> at = []; readonly Dictionary<int, Dictionary<(int, int, int), int>> fields = [];
    static (int, int, int) Key(V3 p) => ((int)Math.Round(p.X), (int)Math.Round(p.Z), (int)Math.Round(p.Y * 2));

    // crawl: also through low holes
    public Ways(MapDef map, V3 start, bool crawl = false)
    {
        this.map = map; world = map.World; var open = new Queue<(int, int, int)>(); start.X = (float)Math.Round(start.X); start.Z = (float)Math.Round(start.Z); at[Key(start)] = start; open.Enqueue(Key(start)); float tall = crawl ? 0.56f : 1.8f;
        while (open.Count > 0)
        {
            var k = open.Dequeue(); V3 p = at[k];
            foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                bool ok = true; float y = p.Y, x = p.X, z = p.Z;
                for (int i = 1; i <= 4 && ok; i++)
                {
                    float qx = p.X + dx * i / 4f, qz = p.Z + dz * i / 4f, floor = world.FloorAt(qx, qz, y + 1.26f); if (floor > y + 1.26f) { ok = false; break; }
                    float nx = qx, nz = qz, foot = Math.Max(floor, y - 9); world.PushOut(ref nx, ref nz, foot + 0.42f > foot + tall ? foot + 0.3f : foot + 0.42f, foot + tall, Fight.Radius); if (Math.Abs(nx - qx) + Math.Abs(nz - qz) > 0.02f) { ok = false; break; }
                    if (Math.Abs(qx) > map.HalfX || Math.Abs(qz) > map.HalfZ) ok = false; y = floor; x = qx; z = qz;
                }
                if (!ok) continue; var q = new V3(x, y, z); var n = Key(q); if (!at.ContainsKey(n)) { at[n] = q; open.Enqueue(n); } if (!back.TryGetValue(n, out var l)) back[n] = l = []; l.Add(k);
            }
        }
    }
    public int Places => at.Count;
    (int, int, int)? Near(V3 p, float reach = 1.6f) { (int, int, int)? best = null; float d = reach; foreach (var a in at) { float e = (a.Value - p).Len; if (e < d) { d = e; best = a.Key; } } return best; }
    public bool Reach(V3 p, float reach = 1.6f) => Near(p, reach) != null;

    // How many steps from every place to the goal.
    Dictionary<(int, int, int), int> Field(int id, V3 goal)
    {
        if (fields.TryGetValue(id, out var f)) return f; fields[id] = f = []; var g = Near(goal); if (g == null) return f; f[g.Value] = 0; var open = new Queue<(int, int, int)>(); open.Enqueue(g.Value);
        while (open.Count > 0) { var k = open.Dequeue(); if (back.TryGetValue(k, out var l)) foreach (var b in l) if (!f.ContainsKey(b)) { f[b] = f[k] + 1; open.Enqueue(b); } } return f;
    }
    // The next step to the goal, or null.
    public V3? Step(int id, V3 goal, V3 from)
    {
        var f = Field(id, goal); var k = Key(from); V3? best = null; int least = int.MaxValue;
        for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) for (int y = -1; y <= 1; y++) { var n = (k.Item1 + x, k.Item2 + z, k.Item3 + y); if ((x != 0 && z != 0) || !f.TryGetValue(n, out int d) || d >= least) continue; least = d; best = at[n]; } return best;
    }
}

// Players for the tests only. The game itself has none: everybody in a match is a real person.
public class Crew(MapDef map, int seed)
{
    static readonly Dictionary<int, Ways> all = []; readonly Random rng = new(seed); readonly Dictionary<int, (int goal, float until, V3 was, float side)> mind = [];
    public Ways Ways => all.TryGetValue(map.Id, out var w) ? w : all[map.Id] = new Ways(map, map.Spawns[0][0]);

    public Command Think(Fight f, Soldier s, MatchInfo? info, float miss = 0.02f)
    {
        var goals = new List<V3>(); if (info != null) foreach (Post p in info.Posts) goals.Add(p.Pos); int posts = goals.Count; foreach (V3 q in map.Sites) goals.Add(q); int sites = goals.Count; foreach (V3 q in map.Spawns[2]) goals.Add(q); goals.Add(new V3(0, 0, 0));
        if (!mind.TryGetValue(s.Index, out var m)) m = (rng.Next(goals.Count), 0, s.Pos, 1);
        bool attack = info != null && info.Mode.Rule == Rule.Bomb && s.Team == info.Attackers;
        if (f.Time > m.until) { bool stuck = (s.Pos - m.was).Len < 1; m = (info != null && info.Mode.Rule == Rule.Control && !stuck ? rng.Next(posts) : info != null && info.Mode.Rule == Rule.Bomb && !stuck ? posts + (attack ? info.Round % map.Sites.Length : rng.Next(map.Sites.Length)) : sites + rng.Next(goals.Count - sites), f.Time + 7 + (float)rng.NextDouble() * 5, s.Pos, rng.Next(2) * 2 - 1); }
        mind[s.Index] = m;
        Soldier? foe = null; float near = 45; V3 eye = s.Pos + new V3(0, Body.Eye(s.Low), 0);
        if ((int)(f.Time * 30) % 3 == s.Index % 3 || s.Input.Fire) foreach (Soldier o in f.Soldiers) { if (!o.Alive || !f.Foes(s, o) || o.Cloak > 0) continue; float d = (o.Pos - s.Pos).Len; if (d < near && map.World.Clear(eye, o.Pos + new V3(0, Body.Height(o.Low) * 0.7f, 0))) { near = d; foe = o; } }
        var c = new Command { Yaw = s.Yaw };
        if (foe != null)
        {
            var (y, p) = Lab.At(f, s, foe.Pos + new V3(0, Body.Height(foe.Low) * 0.72f, 0)); c.Yaw = y + ((float)rng.NextDouble() - 0.5f) * miss * 2; c.Pitch = p + ((float)rng.NextDouble() - 0.5f) * miss * 2; c.Aim = near > 9; c.Fire = s.Gun.Mode == Fire.Auto || rng.Next(3) > 0; c.X = m.side * (rng.Next(12) == 0 ? 0 : 0.8f); c.Skill = rng.Next(20) == 0; c.Throw = rng.Next(160) == 0;
            if (s.Held == 0 && s.Ammo[0] + s.Spare[0] == 0) c.Slot = 2;
        }
        bool plant = info != null && info.Mode.Rule == Rule.Bomb && (info.Planted ? !attack && (s.Pos - info.BombPos).Len < 1.7f : attack && map.Sites.Any(q => (q - s.Pos).Flat.Len < 2.6f && Math.Abs(q.Y - s.Pos.Y) < 1.4f));
        if (plant && (foe == null || near > 20)) { c.X = c.Z = 0; c.Use = true; return c; }
        V3 goal = info != null && info.Planted ? info.BombPos : goals[m.goal]; int id = info != null && info.Planted ? 1000 + (int)(goal.X * 7 + goal.Z * 91) : m.goal;
        if (foe == null || near > 25 && s.Index / 2 % 2 == 0)
        {
            V3? step = Ways.Step(id, goal, s.Pos); if (step != null) { V3 d = step.Value - s.Pos; if (d.Flat.Len > 0.1f) { float yaw = foe != null ? c.Yaw : (float)Math.Atan2(d.X, d.Z); c.Yaw = yaw; V3 way = d.Flat.Norm; c.Z = V3.Dot(way, V3.Dir(yaw, 0)); c.X = V3.Dot(way, V3.Right(yaw)); c.Jump = d.Y > 0.4f; c.Sprint = foe == null && s.Index / 2 % 2 == 0; } }
        }
        c.Heal = foe == null && s.Hp < 45; return c;
    }
}

public class MapTests(ITestOutputHelper output)
{
    public static IEnumerable<object[]> All => Enumerable.Range(0, 7).Select(i => new object[] { i });

    [Theory, MemberData(nameof(All))]
    public void Every_place_that_matters_is_free_and_can_be_reached(int id)
    {
        MapDef m = Maps.Get(id); var ways = new Ways(m, m.Spawns[0][0]); output.WriteLine($"{m.Name}: {m.Boxes.Length} boxes, {ways.Places} places");
        for (int side = 0; side < 3; side++) foreach (V3 s in m.Spawns[side])
        {
            float x = s.X, z = s.Z; m.World.PushOut(ref x, ref z, s.Y + 0.3f, s.Y + 1.8f, Fight.Radius); Assert.True(Math.Abs(x - s.X) + Math.Abs(z - s.Z) < 0.01f, $"{m.Name}: spawn {s.X} {s.Z} is inside something"); Assert.Equal(s.Y, m.World.FloorAt(s.X, s.Z, s.Y + 0.3f), 1); Assert.True(ways.Reach(s), $"{m.Name}: spawn {s.X} {s.Z}");
        }
        foreach (V3 p in m.Posts) Assert.True(ways.Reach(p, 3), $"{m.Name}: place {p.X} {p.Z}"); foreach (V3 p in m.Sites) Assert.True(ways.Reach(p), $"{m.Name}: site {p.X} {p.Z}"); foreach (Pick p in m.Picks) Assert.True(ways.Reach(p.Pos), $"{m.Name}: {p.Kind} {p.Pos.X} {p.Pos.Z}");
    }

    [Fact]
    public void Both_teams_have_enough_and_equally_good_places_to_start()
    {
        var seen = new List<string>();
        foreach (ModeDef mode in Modes.All) foreach (int id in mode.Maps)
        {
            MapDef m = Maps.Get(id); if (mode.Rule == Rule.Solo) { Assert.True(m.Spawns[2].Length >= mode.Seats, m.Name); continue; } Assert.True(m.Spawns[0].Length >= mode.Size && m.Spawns[1].Length >= mode.Size, $"{mode.Key} on {m.Name}: {m.Spawns[0].Length} {m.Spawns[1].Length}");
            // Nobody sees an enemy at the start.
            foreach (V3 a in m.Spawns[0].Take(mode.Size)) foreach (V3 b in m.Spawns[1].Take(mode.Size)) if (m.World.Clear(a + new V3(0, 1.6f, 0), b + new V3(0, 1.6f, 0))) seen.Add($"{mode.Key} on {m.Name}: {a.X:0.0} {a.Z:0.0} sees {b.X:0.0} {b.Z:0.0}");
            if (mode.Rule == Rule.Control) { Assert.True(m.Posts.Length >= (mode.Size > 3 ? 3 : 1), m.Name); float w = 0, e = 0; foreach (V3 p in m.Posts) { w += m.Spawns[0].Min(s => (s - p).Len); e += m.Spawns[1].Min(s => (s - p).Len); } Assert.True(Math.Abs(w - e) < 0.18f * (w + e), $"{m.Name}: ways to the places {w} and {e}"); }
            if (mode.Rule == Rule.Bomb) { Assert.Equal(2, m.Sites.Length); foreach (V3 p in m.Sites) { float att = m.Spawns[0].Min(s => (s - p).Len), def = m.Spawns[1].Min(s => (s - p).Len); Assert.True(def < att, $"{m.Name}: attackers are closer to a site"); } }
        }
        Assert.True(seen.Count == 0, string.Join("\n", seen.Take(12)) + $"\n{seen.Count} views");
    }
}

public class MatchTests(ITestOutputHelper output)
{
    public static Match Full(ModeDef mode, int map, int seed, int? people = null) { var m = new Match(mode, map, seed); var rng = new Random(seed); for (int i = 0; i < (people ?? mode.Seats); i++) { PlayerInfo p = PlayerInfo.Plain("P" + i, i % 11); p.Arms = [rng.Next(16), 16 + rng.Next(5), 21 + rng.Next(4), 25 + rng.Next(4)]; m.Join(p, i % 2); } return m; }

    public static void Play(Match m, Crew crew, float most) { for (int i = 0; i < most * 30 && !m.Over; i++) { foreach (Soldier s in m.Fight.Soldiers) if (s.Alive) s.Input = crew.Think(m.Fight, s, m.Info); m.Step(); } }

    [Theory]
    [InlineData("duel", 3), InlineData("duel", 1), InlineData("squad", 3), InlineData("squad", 0), InlineData("squad", 1), InlineData("team", 1), InlineData("team", 0), InlineData("team", 5), InlineData("team", 4), InlineData("war", 2), InlineData("war", 4), InlineData("war", 5), InlineData("showdown", 1), InlineData("showdown", 3), InlineData("showdown", 0), InlineData("showdown", 5), InlineData("bomb", 0), InlineData("bomb", 5), InlineData("bomb", 1)]
    public void Every_mode_can_be_played_to_the_end_on_every_map(string key, int map)
    {
        ModeDef mode = Modes.Get(key); Assert.Contains(map, mode.Maps); Match m = Full(mode, map, 5 + map); Play(m, new Crew(m.Map, 3), mode.Rounds ? (mode.Seconds + 10) * (mode.Goal * 2 + 3) : mode.Seconds + 20);
        int kills = m.Fight.Soldiers.Sum(s => s.Kills), deaths = m.Fight.Soldiers.Sum(s => s.Deaths);
        output.WriteLine($"{key} on {m.Map.Name}: {m.Played:0} s, {m.Info.Score[0]:0} : {m.Info.Score[1]:0}, winner {m.Winner}, kills {kills}, captures {m.Fight.Soldiers.Sum(s => s.Captures)}, plants {m.Fight.Soldiers.Sum(s => s.Plants)}, defuses {m.Fight.Soldiers.Sum(s => s.Defuses)}");
        Assert.True(m.Over); Assert.True(kills > 3); Assert.True(deaths >= kills);
        if (mode.TwoSides && m.Winner >= 0) Assert.True(m.Info.Score[m.Winner] > m.Info.Score[1 - m.Winner]); if (!mode.TwoSides && m.Winner >= 0) Assert.Equal(m.Fight.Soldiers.Max(s => s.Kills), m.Fight.Soldiers[m.Winner].Kills);
        if (key == "squad" || key == "war") Assert.True(m.Fight.Soldiers.Sum(s => s.Captures) > 0);
    }

    [Fact]
    public void The_bomb_is_planted_explodes_and_can_be_defused()
    {
        ModeDef mode = Modes.Get("bomb"); var ends = new List<string>();
        foreach (bool defuse in new[] { false, true })
        {
            Match m = Full(mode, 0, 9, 4); Play(m, new IdleCrew(m.Map), 6); Assert.Equal(MatchInfo.Stage.Play, m.Info.State); Soldier a = m.Fight.Soldiers.First(s => s.Team == m.Info.Attackers), d = m.Fight.Soldiers.First(s => s.Team != m.Info.Attackers); a.Pos = m.Map.Sites[0];
            for (int i = 0; i < 100 && !m.Info.Planted; i++) { a.Input = new Command { Use = true }; m.Step(); } Assert.True(m.Info.Planted); a.Input = default; a.Pos = m.Map.Spawns[0][0];
            if (defuse) { d.Pos = m.Info.BombPos; for (int i = 0; i < 160 && m.Info.State == MatchInfo.Stage.Play; i++) { d.Input = new Command { Use = true }; m.Step(); } Assert.Equal(1, d.Defuses); Assert.Equal(1 - m.Info.Attackers, m.Info.RoundWinner); }
            else { for (int i = 0; i < 40 * 30 && m.Info.State == MatchInfo.Stage.Play; i++) m.Step(); Assert.Equal(m.Info.Attackers, m.Info.RoundWinner); }
            Assert.Equal(1, m.Info.Score[m.Info.RoundWinner]); for (int i = 0; i < 9 * 30 && m.Info.Round == 1; i++) m.Step(); Assert.Equal(2, m.Info.Round); Assert.False(m.Info.Planted); Assert.All(m.Fight.Soldiers, s => Assert.True(s.Alive));
        }
    }
    class IdleCrew(MapDef m) : Crew(m, 1) { }

    [Fact]
    public void Late_players_get_a_free_place_and_leaving_ends_a_match_without_enemies()
    {
        ModeDef mode = Modes.Get("team"); Match m = Full(mode, 1, 3, 4); Assert.True(m.Open); for (int i = 0; i < 300; i++) m.Step();
        int team = m.FreeTeam(); Assert.InRange(team, 0, 1); int n = m.Join(PlayerInfo.Plain("Late"), team); Assert.Equal(4, n); Assert.True(m.Fight.Soldiers[n].Alive); m.Leave(0); Assert.True(m.Fight.Soldiers[0].Gone);
        Assert.Equal(0, m.Join(PlayerInfo.Plain("Next"), 0)); Assert.False(m.Fight.Soldiers[0].Gone); Assert.Equal("Next", m.Roster[0].Name);
        foreach (Soldier s in m.Fight.Soldiers.Where(s => s.Team == 1).ToArray()) m.Leave(s.Index); for (int i = 0; i < 11 * 30 && !m.Over; i++) m.Step(); Assert.True(m.Over); Assert.Equal(0, m.Winner);
        Match duel = Full(Modes.Get("duel"), 3, 3); Assert.False(duel.Open);
    }
}

// A line with delay and lost messages, like a phone on the street.
class Wire : IChannel
{
    public Wire? Other; public bool Closed { get; set; } public static float Now; public float Delay, Loss; readonly Random rng = new(7); readonly Queue<(float at, byte[] data)> inbox = new(); public int Bytes;
    public static (Wire phone, Wire server) Pair(float delay, float loss = 0) { var a = new Wire { Delay = delay, Loss = loss }; var b = new Wire { Delay = delay, Loss = loss, Other = a }; a.Other = b; return (a, b); }
    // Messages over the internet arrive in order (WebSocket): a lost one only comes later, together with those behind it.
    float last; public void Send(Msg type, byte[] data, bool droppable = false) { if (Closed) return; Bytes += data.Length + 1; float at = Now + Delay + (rng.NextDouble() < Loss ? 0.15f : 0) + (float)rng.NextDouble() * Delay * 0.3f; at = last = Math.Max(last, at); Other!.inbox.Enqueue((at, [(byte)type, .. data])); }
    public bool Read(out byte[] m) { if (inbox.Count > 0 && inbox.Peek().at <= Now) { m = inbox.Dequeue().data; return true; } m = []; return false; }
    public void Close() { Closed = true; Other!.Closed = true; }
}

public class NetTests(ITestOutputHelper output)
{
    class Phone(Wire line) { public Wire Line = line; public Guest? G; public Crew? Crew; public void Read() { while (Line.Read(out byte[] m)) { var r = new BinaryReader(new MemoryStream(m, 1, m.Length - 1)); if (m[0] == (byte)Msg.Start) { G = new Guest(r); Crew = new Crew(G.Fight.Map, G.Me); } else if (m[0] == (byte)Msg.Snapshot) G!.Snapshot(r); else if (m[0] == (byte)Msg.Roster) G!.People(r); } } public void Step(Func<Phone, Command>? act = null) { Read(); if (G != null) Line.Send(Msg.Command, G.Tick(act != null ? act(this) : Crew!.Think(G.Fight, G.Self, G.Info, 0.01f))); } }

    static (MatchHost host, List<Phone> phones) Start(string mode, int map, int people, float delay, float loss = 0)
    {
        Wire.Now = 0; var host = new MatchHost(Modes.Get(mode), map, 11); var phones = new List<Phone>();
        for (int i = 0; i < people; i++) { var (p, s) = Wire.Pair(delay, loss); PlayerInfo q = PlayerInfo.Plain("P" + i, i % 11); q.Arms = [i % 3, 16 + i % 5, 21, 25 + i % 4]; host.Join(q, i % 2, s); phones.Add(new Phone(p)); } foreach (MatchHost.Seat s in host.Seats) host.SendStart(s); return (host, phones);
    }

    [Theory]
    [InlineData("team", 1, 10, 0.03f, 0f), InlineData("war", 2, 20, 0.05f, 0.01f), InlineData("squad", 3, 6, 0.12f, 0.03f)]
    public void Phones_show_what_the_server_decides(string mode, int map, int people, float delay, float loss)
    {
        var (host, phones) = Start(mode, map, people, delay, loss); float worst = 0; int seen = 0, far = 0, kills = 0; const int seconds = 45;
        for (int t = 0; t < seconds * 30 && !host.Match.Over; t++)
        {
            Wire.Now += Fight.Tick; foreach (Phone p in phones) p.Step(); host.Step(); if (t < 240) continue;
            foreach (Phone p in phones) foreach (Soldier s in p.G!.Fight.Soldiers) { if (s.Index == p.G.Me || !s.Alive || !host.Match.Fight.Soldiers[s.Index].Alive) continue; Pose real = host.Match.Fight.PoseAt(host.Match.Fight.Soldiers[s.Index], p.G.Clock); float d = (real.Pos - s.Pos).Len; if (d < 6) { worst = Math.Max(worst, d); seen++; if (d > 0.9f) far++; } }
        }
        kills = host.Match.Fight.Soldiers.Sum(s => s.Kills); int wrong = phones.Sum(p => p.G!.Wrong); double kb = phones[0].Line.Other!.Bytes / 1024.0 / seconds; output.WriteLine($"{mode}: kills {kills}, worst distance {worst:0.00} m of {seen}, corrections per player and minute {wrong * 60.0 / seconds / people:0.0}, {kb:0.0} KB/s down");
        Assert.True(kills > 0); Assert.True(far < seen * 0.002f, $"{far} of {seen} places were more than 0.9 m wrong");      // the rest are soldiers who just came back
        Assert.True(wrong * 60.0 / seconds / people < 25); Assert.True(kb < 60);
        foreach (Phone p in phones) { Soldier a = p.G!.Self, b = host.Match.Fight.Soldiers[p.G.Me]; Assert.Equal(b.Alive, a.Alive); }
    }

    [Fact]
    public void The_own_soldier_moves_at_once_and_the_server_agrees()
    {
        var (host, phones) = Start("duel", 3, 2, 0.1f); Command Walk(Phone p) => new() { Z = 1, X = p.G!.Me * 0.4f, Yaw = p.G.Self.Yaw, Sprint = true, Jump = (int)(Wire.Now * 30) % 40 == 0 };
        for (int t = 0; t < 30 * 12; t++) { Wire.Now += Fight.Tick; foreach (Phone p in phones) p.Step(Walk); host.Step(); }
        foreach (Phone p in phones) { Assert.True(p.G!.Wrong <= 2, $"{p.G.Wrong} corrections"); Assert.True((p.G.Self.Pos - host.Match.Fight.Soldiers[p.G.Me].Pos).Len < 2.2f); }
    }

    // With a slow line, a shot at the place where the enemy is SEEN must hit on the server.
    [Theory]
    [InlineData(0.02f), InlineData(0.08f), InlineData(0.15f)]
    public void Shots_at_the_picture_of_a_running_enemy_hit(float delay)
    {
        int shots = 0, hits = 0; var (host, phones) = Start("team", 6, 2, delay); Fight real = host.Match.Fight; bool ready = false;
        for (int t = 0; t < 30 * 40; t++)
        {
            Wire.Now += Fight.Tick; foreach (Phone p in phones) if (p.G == null) p.Read();
            if (!ready && host.Match.Info.State == MatchInfo.Stage.Play && t > 200) { ready = true; real.Soldiers[0].Pos = new V3(0, 0, -30); real.Soldiers[1].Pos = new V3(0, 0, -8); }
            if (ready) { real.Soldiers[1].Hp = 100; real.Soldiers[1].Safe = 0; real.Soldiers[0].Ammo[0] = 30; }
            phones[1].Step(p => new Command { X = (t / 40) % 2 == 0 ? 1 : -1, Yaw = Num.Pi });
            phones[0].Step(p => { Soldier me = p.G!.Self, foe = p.G.Fight.Soldiers[1]; if (!ready || t < 260 || !foe.Alive) return new Command { Aim = true }; var (y, q) = Lab.At(p.G.Fight, me, foe.Pos + new V3(0, 1.25f, 0)); return new Command { Yaw = y, Pitch = q, Aim = true, Stance = 1, Fire = t % 12 == 0 }; });
            host.Step(); foreach (Event e in real.Events) { if (e.Type == What.Shoot && e.Who == 0) shots++; if (e.Type == What.Hit && e.By == 0) hits++; }
        }
        output.WriteLine($"delay {delay * 1000} ms: {hits} of {shots}"); Assert.True(shots > 40); Assert.True(hits > shots * 0.85f);
    }

    [Fact]
    public void Broken_messages_only_hurt_the_one_who_sent_them()
    {
        var (host, phones) = Start("team", 0, 6, 0.01f); var rng = new Random(3);
        for (int t = 0; t < 600; t++) { Wire.Now += Fight.Tick; foreach (Phone p in phones.Skip(1)) p.Step(); if (t % 3 == 0) { var junk = new byte[rng.Next(0, 40)]; rng.NextBytes(junk); phones[0].Line.Send((Msg)rng.Next(0, 20), junk); } host.Step(); }
        Assert.False(host.Match.Over); Assert.All(phones.Skip(1), p => Assert.False(p.Line.Closed));
        // Numbers that are no numbers, impossible weapons and names that are too long.
        var bad = new Command { X = float.NaN, Z = float.PositiveInfinity, Yaw = float.NaN, Pitch = 1e30f, Seen = float.NaN }; Assert.Throws<InvalidDataException>(() => CommandCodec.Read(new BinaryReader(new MemoryStream(CommandCodec.Write(bad, 1))), out _));
        PlayerInfo q = PlayerInfo.Plain("x"); q.Arms = [17, 0, 0, 0]; Assert.Throws<InvalidDataException>(() => PlayerInfo.Read(new BinaryReader(new MemoryStream(q.Write())))); q = PlayerInfo.Plain(new string('x', 40)); Assert.Throws<InvalidDataException>(() => PlayerInfo.Read(new BinaryReader(new MemoryStream(q.Write()))));
        for (int i = 0; i < 3000; i++) { var junk = new byte[rng.Next(1, 300)]; rng.NextBytes(junk); try { phones[1].G!.Snapshot(new BinaryReader(new MemoryStream(junk))); } catch (Exception e) when (e is IOException or InvalidDataException) { } }
    }

    [Fact]
    public void Players_come_late_leave_and_come_back()
    {
        var (host, phones) = Start("team", 1, 4, 0.02f); void Run(int ticks) { for (int t = 0; t < ticks; t++) { Wire.Now += Fight.Tick; foreach (Phone p in phones) if (!p.Line.Closed) p.Step(); host.Step(); } }
        Run(300); var (a, b) = Wire.Pair(0.02f); MatchHost.Seat s = host.Join(PlayerInfo.Plain("Late", 9), host.Match.FreeTeam(), b); host.SendStart(s); host.SendRoster(s); var late = new Phone(a); phones.Add(late); Run(60);
        Assert.Equal(5, late.G!.Fight.Soldiers.Count); Assert.Equal("Late", phones[0].G!.Fight.Soldiers[4].Name); Assert.True(late.G.Self.Alive);
        host.Leave(host.Seats[1]); Run(30); Assert.True(phones[0].G!.Fight.Soldiers[1].Gone);
        // a lost connection: the place stays, the soldier stands still, and the new line goes on
        phones[2].Line.Close(); V3 at = host.Match.Fight.Soldiers[2].Pos; Run(60); Assert.True(host.Seats.First(x => x.Index == 2).Away > 1); var (c, d) = Wire.Pair(0.02f); host.Seats.First(x => x.Index == 2).Link = d; host.SendStart(host.Seats.First(x => x.Index == 2)); phones[2] = new Phone(c); Run(60); Assert.Equal(0, host.Seats.First(x => x.Index == 2).Away); Assert.Equal(2, phones[2].G!.Me);
    }
}

public class TrainingTests
{
    [Fact]
    public void Targets_show_the_damage_come_back_and_never_shoot()
    {
        var t = new Training(PlayerInfo.Plain("x")); t.Start(0); int max = 0; for (int i = 0; i < 30 * 50 && t.Drill >= 0; i++) { Soldier? foe = t.Fight.Soldiers.Skip(1).FirstOrDefault(s => s.Alive); Command c = foe != null ? Lab.Aim(t.Fight, t.Me, foe.Pos + new V3(0, Body.Eye(foe.Low), 0), i % 5 > 1) : default; t.Step(c); Assert.DoesNotContain(t.Fight.Events, e => e.Type == What.Shoot && e.Who > 0); max = Math.Max(max, t.Points); if (t.Finished) break; }
        Assert.True(t.Finished); Assert.True(max > 200); Assert.True(t.LastDamage > 0); Assert.Equal(100, t.Me.Hp);
        t.Start(1); for (int i = 0; i < 30 * 61 && !t.Finished; i++) t.Step(default); Assert.True(t.Finished); t.Reset(); Assert.Equal(-1, t.Drill); Assert.True(t.Fight.Soldiers.Skip(1).All(s => s.Alive));
    }

    [Fact]
    public void The_obstacle_course_can_be_finished()
    {
        var t = new Training(PlayerInfo.Plain("x")); t.Start(2); var ways = new Ways(Maps.Get(Maps.Training), t.Me.Pos, true); Assert.True(ways.Reach(new V3(17, 0, 24)));
        bool done = false; World w = Maps.Get(Maps.Training).World; byte stance = 0;
        for (int i = 0; i < 30 * 58 && !done; i++)
        {
            V3 p = t.Me.Pos; V3? s = ways.Step(1, new V3(17, 0, 24), p); if (s == null) break; V3 d = s.Value - p, way = d.Flat.Norm; float roof = 9;
            foreach (float k in new[] { -0.4f, 0, 0.5f, 1 }) { V3 q = p + way * k; roof = Math.Min(roof, w.RoofAt(q.X, q.Z, Math.Max(w.FloorAt(q.X, q.Z, p.Y + 1), 0) + 0.3f) - p.Y); }
            stance = (byte)(roof < 1.34f ? 2 : roof < 1.85f ? 1 : 0); bool wait = Math.Abs(t.Me.Low - stance) > 0.05f;
            t.Step(new Command { Yaw = (float)Math.Atan2(d.X, d.Z), Z = wait ? 0 : 1, Sprint = stance == 0, Jump = d.Y > 0.42f && stance == 0, Stance = stance }); done = t.Finished && t.Points > 100;
        }
        Assert.True(done, $"stopped at {t.Me.Pos.X:0.0} {t.Me.Pos.Y:0.0} {t.Me.Pos.Z:0.0}");
    }
}

public class ProfileTests
{
    static Profile Copy(Profile p) { var d = new Dictionary<string, int>(); p.Save((k, v) => d[k] = v); var q = new Profile(); q.Load((k, v) => d.TryGetValue(k, out int x) ? x : v); return q; }

    [Fact]
    public void Buying_wearing_and_saving()
    {
        var p = new Profile { Gold = 20000, Level = 30 }; int scar = Weapons.IdOf("scar"); Assert.False(p.Take(scar)); Assert.True(p.BuyWeapon(scar)); Assert.False(p.BuyWeapon(scar)); Assert.True(p.Take(scar)); Assert.Equal(scar, p.Arms[0]); Assert.True(p.Buy(124)); Assert.True(p.Paint(scar, 124)); Assert.True(p.BuyMan(0)); Assert.True(p.UseMan(0)); Assert.True(p.Buy(101)); Assert.True(p.WearOutfit(0, 101)); Assert.False(p.WearOutfit(0, 107));
        Profile q = Copy(p); PlayerInfo a = p.Info("A"), b = q.Info("A"); Assert.Equal(a.Write(), b.Write()); Assert.Equal(p.Gold, q.Gold); Assert.Equal([124, 120, 120], b.Skins); Assert.Equal(101, b.Outfit);
        var poor = new Profile { Gold = 10, Level = 30 }; Assert.False(poor.BuyWeapon(scar)); var young = new Profile { Gold = 99999 }; Assert.False(young.BuyWeapon(scar)); Assert.Contains("Level", young.WhyNot(1, 8));
    }

    [Fact]
    public void A_broken_save_never_breaks_the_game()
    {
        var rng = new Random(2); for (int i = 0; i < 300; i++) { var p = new Profile(); p.Load((k, d) => rng.Next(3) == 0 ? d : rng.Next(4) == 0 ? rng.Next(int.MinValue, int.MaxValue) : rng.Next(-5, 200)); PlayerInfo n = PlayerInfo.Read(new BinaryReader(new MemoryStream(p.Info("abc").Write()))); Assert.InRange(p.Level, 1, Profile.MaxLevel); Assert.True(p.Gold >= 0); Assert.Equal("abc", n.Name); p.NewDay(20000); _ = p.ReadyCount; }
    }

    [Fact]
    public void Tasks_count_kills_pay_once_and_change_every_day()
    {
        var p = new Profile(); p.NewDay(20448); Tally t = new() { Kills = 60, Headshots = 30, Knife = 9, Nade = 9, Sniper = 9, Pistol = 9, Assists = 20, Damage = 9000, Captures = 9, Bombs = 9, Seconds = 300 }; ModeDef m = Modes.Get("team"); for (int i = 0; i < 3; i++) p.Finish(m, 1, t, false, 20448); for (int i = 0; i < 6; i++) p.FinishDrill(0, 100 + i);
        for (int i = 0; i < 3; i++) { Assert.True(p.Ready(0, i), p.DailyGoal(i).Text); int gold = p.Gold; Assert.NotNull(p.Claim(0, i)); Assert.True(p.Gold > gold); Assert.Null(p.Claim(0, i)); } Assert.True(p.Ready(2, 0)); Assert.True(Copy(p).Claimed(0, 1));
        p.NewDay(20449); for (int i = 0; i < 3; i++) { Assert.False(p.Claimed(0, i)); Assert.Equal(0, p.Progress(0, i)); } int login = p.Gold; Assert.NotNull(p.Login(20449)); Assert.Null(p.Login(20449)); Assert.Equal(login + 50, p.Gold); Assert.NotNull(p.Login(20450)); Assert.Equal(1, p.LoginStep(20450)); Assert.Equal(0, p.LoginStep(20460));
        var seen = new HashSet<string>(); for (int d = 0; d < 40; d++) { p.NewDay(20500 + d); var three = Enumerable.Range(0, 3).Select(i => p.DailyGoal(i).Text).ToArray(); Assert.Equal(3, three.Distinct().Count()); foreach (string x in three) seen.Add(x); } Assert.True(seen.Count >= 8);
    }

    [Fact]
    public void Winning_pays_more_than_losing_and_leaving_pays_nothing()
    {
        Tally t = new() { Kills = 5, Points = 700, Seconds = 300 }; ModeDef m = Modes.Get("team"); Reward win = new Profile().Finish(m, 1, t, false, 5), lose = new Profile().Finish(m, 0, t, false, 5), left = new Profile().Finish(m, 0, t, true, 5); Assert.True(win.Gold > lose.Gold && lose.Gold > 0 && win.FirstWin); Assert.Equal(0, left.Gold + left.Xp); var p = new Profile { XpBoost = 1 }; Assert.True(p.Finish(m, 0, t, false, 5).DoubleXp); Assert.False(p.Finish(m, 0, t, false, 5).DoubleXp);
    }

    [Fact]
    public void An_old_save_keeps_its_gold_and_level()
    {
        var d = new Dictionary<string, int> { ["rt.v"] = 4, ["gold"] = 5000, ["rt.hero"] = 1, ["c1.level"] = 9 }; var p = new Profile(); p.Load((k, v) => d.TryGetValue(k, out int x) ? x : v); Assert.True(p.Gold >= 500); Assert.True(p.OwnsWeapon(p.Arms[0]));
    }
}

public class ScoringTests
{
    [Fact]
    public void Ratings_are_fair()
    {
        Assert.Equal(16, Scoring.Elo(1000, 1000, 1)); Assert.Equal(-Scoring.Elo(1200, 1000, 1), Scoring.Elo(1000, 1200, 0)); Assert.True(Scoring.Elo(1000, 1400, 1) > Scoring.Elo(1400, 1000, 1)); int[] r = [1000, 1000, 1000, 1000]; Assert.Equal(16, Scoring.Group(r, [1, 2, 3, 4], 0)); Assert.Equal(-16, Scoring.Group(r, [1, 2, 3, 4], 3)); Assert.Equal(0, Scoring.Division(999)); Assert.Equal(7, Scoring.Division(9999));
    }

    [Fact]
    public void Days_weeks_and_months_begin_and_end_right()
    {
        var friday = new DateTime(2026, 12, 25, 23, 41, 0, DateTimeKind.Utc); Assert.Equal(new DateTime(2026, 12, 25), Ranks.Start(Period.Day, friday)); Assert.Equal(new DateTime(2026, 12, 21), Ranks.Start(Period.Week, friday)); Assert.Equal(DayOfWeek.Monday, Ranks.Start(Period.Week, friday).DayOfWeek); Assert.Equal(new DateTime(2026, 12, 1), Ranks.Start(Period.Month, friday)); Assert.Equal(new DateTime(2027, 1, 1), Ranks.End(Period.Month, friday)); var sunday = friday.AddDays(2); Assert.Equal(new DateTime(2026, 12, 21), Ranks.Start(Period.Week, sunday)); Assert.Equal(new DateTime(2026, 12, 28), Ranks.End(Period.Week, sunday));
        Assert.Equal("bomb", Events.On(friday).Key); Assert.Equal(2, Events.Factor("bomb", friday)); Assert.Equal(1, Events.Factor("duel", friday)); foreach (ModeDef m in Modes.All) Assert.Equal(2, Events.Factor(m.Key, sunday)); Assert.Equal(new DateTime(2026, 12, 28), Events.Ends(friday.AddDays(1)));
        foreach (ModeDef m in Modes.All) Assert.Contains(Events.Week, e => e.Modes.Contains(m.Key));
    }

    [Fact]
    public void Ranking_points_reward_playing_well_and_not_leaving()
    {
        int win = Ranks.Points(1200, 1, 300, false, 1), lose = Ranks.Points(1200, 0, 300, false, 1); Assert.Equal(170, win); Assert.Equal(130, lose); Assert.Equal(340, Ranks.Points(1200, 1, 300, false, 2)); Assert.Equal(0, Ranks.Points(1200, 1, 300, true, 2)); Assert.Equal(0, Ranks.Points(0, 1, 20, false, 2));
        Assert.Equal(300, Ranks.Reward(Period.Month, 1).Runes); Assert.Null(Ranks.Reward(Period.Day, 51)); foreach (Period p in Enum.GetValues<Period>()) for (int i = 2; i <= 50; i++) Assert.True(Ranks.Reward(p, i).Gold <= Ranks.Reward(p, i - 1).Gold);
    }
}
