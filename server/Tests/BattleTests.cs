using System.Collections.Concurrent;
using System.Diagnostics;
using RuneTrap.Core;
using Xunit;
using Xunit.Abstractions;

namespace RuneTrap.Tests;

static class Make
{
    public static Duel Range(int gun, float gap, ClassId a = ClassId.Hunter, ClassId b = ClassId.Guardian, int side = Guns.Sidewinder)
    {
        var d = new Duel(Build.Fair(a, Loadout.Starter.Arm(gun, side)), Build.Fair(b, Loadout.Starter), Arenas.Court, Duel.NoRing);
        d.Fighters[0].Pos = new V2(0, -gap / 2);
        d.Fighters[1].Pos = new V2(0, gap / 2);
        return d;
    }

    public static Battle Battle(ModeDef m, int seed, float skill = 0.6f, int map = -1)
    {
        var rng = new Random(seed);
        var names = new HashSet<string>();
        var all = new List<Recruit>();
        for (int t = 0; t < m.Teams; t++) for (int i = 0; i < m.Size; i++) all.Add(Recruit.Random(rng, t, skill, names));
        return new Battle(m, m.Maps[map >= 0 ? map : seed % m.Maps.Length], all, (uint)seed + 1);
    }

    public static PlayerInfo Player(string name, ClassId c) => new() { Name = name, Class = c, Outfit = 0, Wings = 20, Aura = 30, Spells = 60, Title = 70, Skin = 80, Level = 10, Loadout = Loadout.Starter };
    public static IEnumerable<ArenaDef> Maps => Modes.All.SelectMany(m => m.Maps).Distinct();
}

public class GunTests
{
    static Command Fire(float x, float z) => new() { Fire = true, Look = new V2(x, z) };

    [Fact]
    public void Every_gun_hits_and_empties_its_magazine_at_the_written_speed()
    {
        foreach (GunDef g in Guns.All)
        {
            Duel d = g.Side ? Make.Range(Guns.Warden, 2.2f, side: g.Id) : Make.Range(g.Id, 2.2f);
            Fighter f = d.Fighters[0], foe = d.Fighters[1];
            if (g.Side) { d.Step(new Command { Swap = true }, default); for (int i = 0; i < 15; i++) d.Step(default, default); }
            Assert.Same(g, f.Gun);
            int shots = 0;
            float started = d.Time;
            float need = g.Magazine > 0 ? g.Magazine / (g.Rate * g.Burst) : 3;
            for (int i = 0; i < need * 30 && !d.Over; i++)
            {
                foe.Hp = foe.MaxHp;
                foe.Vel = new V2(0, 0);
                foe.Pos = new V2(0, 1.1f);
                f.Pos = new V2(0, -1.1f);
                d.Step(Fire(0, 2.2f), default);
                shots += d.Events.Count(e => (e.Type == EventType.Shoot || e.Type == EventType.Swing) && e.Fighter == 0);
            }
            Assert.True(foe.Taken > 0, g.Name + " never hits");
            float rate = shots / (d.Time - started);
            Assert.InRange(rate, g.Rate * g.Burst * (g.Spin > 0 ? 0.7f : 0.9f), g.Rate * g.Burst * 1.12f + 0.5f);
        }
    }

    [Fact]
    public void An_empty_gun_reloads_by_itself_and_the_other_one_is_faster()
    {
        Duel d = Make.Range(Guns.Longwatch, 9);
        Fighter f = d.Fighters[0];
        f.Ammo[0] = 0;
        d.Step(Fire(0, 1), default);
        Assert.True(f.Reloading > 0);
        d.Step(new Command { Swap = true }, default);
        Assert.Equal(1, f.Held);
        Assert.Equal(0, f.Reloading);
        for (int i = 0; i < 10; i++) d.Step(Fire(0, 1), default);
        Assert.True(f.Ammo[1] < Guns.Get(Guns.Sidewinder).Magazine);
        Assert.True(Guns.Get(Guns.Sidewinder).Swap < Guns.Get(Guns.Longwatch).Reload / 4);
    }

    [Fact]
    public void Bullets_end_at_their_range_and_get_weaker_on_the_way()
    {
        float Damage(float gap) { Duel d = Make.Range(Guns.Judge, gap, side: Guns.Judge); d.Fighters[0].Held = 1; d.Step(Fire(0, 1), default); for (int i = 0; i < 40; i++) d.Step(default, default); return d.Fighters[1].Taken; }
        GunDef g = Guns.Get(Guns.Judge);
        Assert.True(Damage(3) > Damage(g.Range - 0.5f));
        Assert.True(Damage(g.Range - 0.5f) > 0);
        Assert.Equal(0, Damage(g.Range + 2.5f));
    }

    [Fact]
    public void Even_the_fastest_bullet_stops_at_walls_and_never_jumps_over_a_body()
    {
        for (int k = 0; k < 40; k++)
        {
            Duel d = Make.Range(Guns.Longwatch, 4 + k * 0.17f);
            d.Step(Fire(0, 1), default);
            for (int i = 0; i < 20; i++) d.Step(default, default);
            Assert.True(d.Fighters[1].Taken > 0, "missed at " + (4 + k * 0.17f));
        }
        Duel w = Make.Range(Guns.Longwatch, 9);
        w.Fighters[0].Pos = new V2(3.25f, 0); w.Fighters[1].Pos = new V2(3.25f, 6);       // a pillar stands between them
        for (int i = 0; i < 60; i++) w.Step(Fire(0, 1), default);
        Assert.Equal(0, w.Fighters[1].Taken);
    }

    [Fact]
    public void Two_sides_close_the_rune_trap_and_one_side_does_not()
    {
        Duel Setup(V2 second)
        {
            var d = new Duel(null, null, Arenas.Court, Duel.NoRing) { AutoEnd = false };
            d.AddHero(Build.Fair(ClassId.Hunter, Loadout.Starter), 0, new V2(0, -5));
            d.AddHero(Build.Fair(ClassId.Shaman, Loadout.Starter), 0, second);
            d.AddHero(Build.Fair(ClassId.Guardian, Loadout.Starter), 1, new V2(0, 0));
            return d;
        }
        int Traps(Duel d)
        {
            int n = 0;
            for (int i = 0; i < 150; i++)
            {
                foreach (Fighter f in d.Fighters) { f.Hp = f.MaxHp; if (f.Team == 0) f.Input = new Command { Fire = true, Look = f.Pos * -1f }; }
                d.Step();
                n += d.Events.Count(e => e.Type == EventType.Trap);
            }
            return n;
        }
        Duel sides = Setup(new V2(5, 0)), same = Setup(new V2(1.5f, -5));
        Assert.Equal(1, Traps(sides));                 // once, then the victim has a pause
        Assert.True(sides.Fighters[0].Traps == 1 && sides.Fighters[1].Traps == 1);
        Assert.Equal(0, Traps(same));
    }

    [Fact]
    public void A_shield_is_open_from_behind()
    {
        Duel d = Make.Range(Guns.Warden, 4);
        Fighter g = d.Fighters[1];
        g.Time[(int)Status.Shield] = 5; g.Mag[(int)Status.Shield] = 0.55f;
        g.Facing = new V2(0, -1);
        float hp = g.Hp;
        d.Hurt(g, 40, School.Physical, d.Fighters[0]);
        float front = hp - g.Hp;
        g.Facing = new V2(0, 1);
        hp = g.Hp;
        d.Hurt(g, 40, School.Physical, d.Fighters[0]);
        Assert.InRange(front, 17.9, 18.1);
        Assert.InRange(hp - g.Hp, 39.9, 40.1);
    }

    [Fact]
    public void Tall_grass_hides_who_is_quiet_and_shooting_gives_them_away()
    {
        ArenaDef map = Maps.Squad[0];
        var d = new Duel(null, null, map, Duel.NoRing) { AutoEnd = false };
        Fighter a = d.AddHero(Build.Fair(ClassId.Hunter, Loadout.Starter), 0, map.Bushes[0]);
        Fighter b = d.AddHero(Build.Fair(ClassId.Hunter, Loadout.Starter), 1, map.Bushes[0] + new V2(6, 0));
        for (int i = 0; i < 5; i++) d.Step();
        Assert.True(a.Hidden);
        Assert.Null(d.GunTarget(b, 20));
        a.Input = new Command { Fire = true, Look = new V2(-1, 0) };
        d.Step();
        d.Step();
        Assert.False(a.Hidden);
        a.Input = default;
        for (int i = 0; i < 60; i++) d.Step();
        Assert.True(a.Hidden);
        b.Pos = a.Pos + new V2(1.5f, 0);
        d.Step();
        Assert.False(a.Hidden);         // somebody is standing right there
    }

    [Fact]
    public void The_catalogue_is_complete()
    {
        Assert.Equal(Guns.All.Length, Guns.All.Select(g => g.Name).Distinct().Count());
        Assert.All(Guns.All, g => { Assert.NotEmpty(g.Text); Assert.True(g.Kind == GunKind.Blade || g.Magazine > 0); Assert.InRange(g.ShowPower, 0.05, 1); });
        Assert.True(Guns.All.Count(g => g.Level == 1) >= 3);        // everybody starts with a rifle, a pistol and a blade
        Assert.False(Guns.Legal(Guns.Sidewinder, Guns.Warden));
    }
}

public class MapTests
{
    [Fact]
    public void Team_maps_are_fair_open_and_connected()
    {
        foreach (ArenaDef a in Make.Maps.Where(m => m.Boxed))
        {
            // The same place from both sides: walls for feet and walls for bullets.
            for (float x = -a.HalfX + 0.4f; x < a.HalfX; x += 0.75f) for (float z = 0.35f; z < a.HalfZ; z += 0.75f)
            {
                var p = new V2(x, z);
                Assert.True(a.Map.Hits(p, 0.05f, true) == a.Map.Hits(p * -1f, 0.05f, true) && a.Map.Hits(p, 0.05f, false) == a.Map.Hits(p * -1f, 0.05f, false), $"{a.Name}: {x}, {z} is different on the other side");
            }
            Assert.Equal(a.Spawns[0].Length, a.Spawns[1].Length);
            var nav = new Nav(a);
            V2 home = a.Spawns[0][0];
            foreach (V2 p in a.Spawns[0].Concat(a.Spawns[1]).Concat(a.Posts).Concat(a.Packs).Concat(a.Bushes))
            {
                Assert.False(a.Map.Hits(p, 0.45f, true), a.Name + ": something stands in a wall");
                Assert.True(nav.Distance(home, p) < 500, a.Name + ": a place cannot be reached");
            }
            foreach (V2 s in a.Spawns[0]) foreach (V2 e in a.Spawns[1]) Assert.False(a.Map.Sees(s, e) && (s - e).Len < 20, a.Name + ": the bases see each other");
        }
        Assert.All(Modes.All, m => Assert.All(m.Maps, a => Assert.True(m.Rule == Rule.Rounds || m.Rule == Rule.Raid || a.Spawns[0].Length + (m.Rule == Rule.Showdown ? a.Spawns[1].Length : 0) >= (m.Rule == Rule.Showdown ? 8 : m.Size), a.Name)));
    }

    [Fact]
    public void Nobody_walks_through_the_walls_of_a_team_map()
    {
        foreach (ArenaDef a in Make.Maps.Where(m => m.Boxed))
        {
            var d = new Duel(null, null, a, Duel.NoRing) { AutoEnd = false };
            Fighter f = d.AddHero(Build.Fair(ClassId.Hunter, Loadout.Starter), 0, a.Spawns[0][0]);
            var rng = new Random(3);
            for (int i = 0; i < 6000; i++)
            {
                if (i % 25 == 0) f.Input = new Command { Move = new V2(1, 0).Turn((float)rng.NextDouble() * 6.28f) };
                f.Input.Cast = i % 70 == 0 ? 5 : 0;
                d.Step();
                Assert.True(a.Contains(f.Pos), a.Name + ": outside");
                Assert.False(a.Map.Hits(f.Pos, f.Body - 0.12f, true), a.Name + ": inside a wall at " + f.Pos.X + ", " + f.Pos.Z);
            }
        }
    }
}

public class BattleTests(ITestOutputHelper output)
{
    [Fact]
    public void Bots_finish_every_mode_and_no_side_is_favoured()
    {
        foreach (ModeDef m in Modes.All)
        {
            var wins = new ConcurrentBag<int>();
            var times = new ConcurrentBag<float>();
            int games = m.Rule == Rule.Conquest ? 10 : 16;
            Parallel.For(0, games, s =>
            {
                Battle b = Make.Battle(m, s * 3 + 1);
                int ticks = 0;
                while (!b.Over && ticks++ < 30 * 600) b.Step();
                Assert.True(b.Over, m.Name + " never ends");
                wins.Add(b.Winner);
                times.Add(b.Duel.Time);
                Fighter[] heroes = b.Duel.Fighters.Where(f => f.Armed).ToArray();
                Assert.Equal(m.Seats, heroes.Length);
                Assert.All(heroes, f => Assert.True(f.Kills + f.Deaths + f.Dealt > 0 || m.Rule == Rule.Showdown, "somebody never took part"));
                if (m.TwoSides && m.Rule != Rule.Rounds) Assert.True(Math.Abs(heroes.Sum(f => f.Kills) - heroes.Sum(f => f.Deaths)) <= 3);
                if (m.Rule == Rule.Showdown) Assert.Equal(Enumerable.Range(1, 8), b.Place.OrderBy(p => p));
                if (m.Rule == Rule.Rounds) Assert.True(b.Info.Score.Max() == m.Goal);
                Assert.InRange(b.Best(), 0, m.Seats - 1);
            });
            output.WriteLine($"{m.Key,-9} {times.Average():0}s, team 0 won {wins.Count(w => w == 0)}, team 1 won {wins.Count(w => w == 1)} of {games}");
            if (m.TwoSides) Assert.True(wins.Count(w => w == 0) > 0 && wins.Count(w => w == 1) > 0, m.Name + ": only one side ever wins");
            if (m.Rule == Rule.Raid) Assert.Contains(0, wins);
            Assert.InRange(times.Average(), 15, m.Rule == Rule.Rounds ? 200 : m.Time + 5);
        }
    }

    [Fact]
    public void Sharper_bots_win_more()
    {
        int won = 0;
        Parallel.For(0, 30, s =>
        {
            var rng = new Random(s);
            var all = new List<Recruit>();
            for (int i = 0; i < 6; i++) all.Add(Recruit.Random(rng, i / 3, i < 3 ? 0.9f : 0.2f));
            var b = new Battle(Modes.Get("squad"), Maps.Squad[s % 2], all, (uint)s + 5);
            while (!b.Over) b.Step();
            if (b.Winner == 0) Interlocked.Increment(ref won);
        });
        output.WriteLine($"skill 0.9 beats 0.2 in {won} of 30");
        Assert.True(won >= 22, won + " of 30");
    }

    [Fact]
    public void Vocation_and_gun_report()
    {
        var wins = new ConcurrentDictionary<string, (int Won, int All)>();
        Parallel.For(0, 90, s =>
        {
            Battle b = Make.Battle(Modes.Get("team"), s, 0.65f);
            while (!b.Over) b.Step();
            foreach (Fighter f in b.Duel.Fighters)
                foreach (string key in new[] { f.Class.Name, f.Class.Monster ? "" : "gun " + Guns.Get(f.Arms[0]).Name })
                    wins.AddOrUpdate(key, (f.Team == b.Winner ? 1 : 0, 1), (_, v) => (v.Won + (f.Team == b.Winner ? 1 : 0), v.All + 1));
        });
        foreach (var w in wins.OrderBy(w => w.Key)) output.WriteLine($"{w.Key,-20} {w.Value.Won / (double)w.Value.All:P0} of {w.Value.All}");
        foreach (ClassInfo c in Classes.All) Assert.InRange(wins[c.Name].Won / (double)wins[c.Name].All, 0.3, 0.7);
    }

    [Fact]
    public void A_new_round_starts_clean()
    {
        Battle b = Make.Battle(Modes.Get("duel"), 4);
        while (b.Info.Round == 1 && !b.Over) b.Step();
        Assert.Equal(2, b.Info.Round);
        Assert.Empty(b.Duel.Shots);
        Assert.Empty(b.Duel.Zones);
        Assert.All(b.Duel.Fighters, f => { Assert.Equal(f.MaxHp, f.Hp); Assert.Equal(f.Gun.Magazine, f.Ammo[f.Held]); Assert.True(f.Cooldowns.Take(3).All(c => c == 0)); });
        Assert.Equal(1, b.Info.Score.Sum());
    }

    [Fact]
    public void Coming_back_is_protected_until_the_first_shot()
    {
        Battle b = Make.Battle(Modes.Get("team"), 2);
        while (b.Info.State != BattleInfo.Stage.Play) b.Step();
        Fighter f = b.Duel.Fighters[0];
        b.Hand(0, false);
        b.Duel.Revive(f, b.Map.Spawns[0][0], new V2(0, 1), 1.6f);
        float hp = f.Hp;
        b.Duel.Hurt(f, 50, School.Physical, b.Duel.Fighters[5]);
        Assert.Equal(hp, f.Hp);
    }

    [Fact]
    public void Twenty_heroes_fit_easily_into_one_tick()
    {
        Battle b = Make.Battle(Modes.Get("war"), 1);
        for (int i = 0; i < 600; i++) b.Step();
        var clock = Stopwatch.StartNew();
        for (int i = 0; i < 1500 && !b.Over; i++) b.Step();
        double each = clock.Elapsed.TotalMilliseconds / 1500;
        output.WriteLine($"{each:0.000} ms per tick");
        Assert.True(each < 6, each + " ms");
    }
}

public class BattleNetTests(ITestOutputHelper output)
{
    // A connection that needs some time, like a real one.
    class Wire : IChannel
    {
        public Wire Other;
        readonly Queue<(int At, byte[] Data)> way = new();
        public static int Now;
        public int Delay = 3;
        public long Bytes, Count;
        public bool Closed { get; private set; }
        public void Send(Msg type, byte[] data, bool droppable = false) { Bytes += data.Length + 1; Count++; if (!Closed) Other.way.Enqueue((Now + Delay, [(byte)type, .. data])); }
        public bool Read(out byte[] m) { m = null; if (way.Count == 0 || way.Peek().At > Now) return false; m = way.Dequeue().Data; return true; }
        public void Close() { Closed = true; Other.Closed = true; }
        public static (Wire, Wire) Pair() { var a = new Wire(); var b = new Wire { Other = a }; a.Other = b; return (a, b); }
    }

    class Phone(Wire wire)
    {
        public Guest Guest;
        public Wire Wire = wire;
        public void Read()
        {
            while (Wire.Read(out byte[] m))
            {
                var r = new BinaryReader(new MemoryStream(m, 1, m.Length - 1));
                if (m[0] == (byte)Msg.Start) { r.ReadByte(); Guest = new Guest(r); }
                else if (m[0] == (byte)Msg.Snapshot) Guest?.Snapshot(r);
            }
        }
        public void Tick(Command c) { if (Guest != null) Wire.Send(Msg.Command, Guest.Tick(c)); }
    }

    static (BattleHost, Phone[]) Room(ModeDef mode, int people, int seed = 3)
    {
        Wire.Now = 0;
        var infos = Enumerable.Range(0, people).Select(i => Make.Player("P" + i, (ClassId)(i % 4))).ToList();
        var host = new BattleHost(mode, 0, BattleHost.Fill(mode, infos, 0.6f, seed), (uint)seed);
        var phones = new Phone[people];
        for (int i = 0; i < people; i++) { var (a, b) = Wire.Pair(); phones[i] = new Phone(b); host.SendStart(host.Join(i, a)); }
        return (host, phones);
    }

    [Fact]
    public void Both_teams_see_themselves_at_the_bottom_and_the_same_fight()
    {
        foreach (string key in new[] { "squad", "war", "showdown", "raid", "duel" })
        {
            var (host, phones) = Room(Modes.Get(key), Math.Min(4, Modes.Get(key).Seats));
            var rng = new Random(1);
            for (int t = 0; t < 30 * 25 && !host.Battle.Over; t++)
            {
                Wire.Now = t;
                foreach (Phone p in phones) { p.Read(); p.Tick(new Command { Move = new V2((float)Math.Sin(t * 0.02), 1), Fire = t % 40 < 20 }); }
                host.Step(null);
            }
            for (int k = 0; k < 6; k++) { Wire.Now += 10; foreach (Phone p in phones) p.Read(); }
            Battle b = host.Battle;
            for (int i = 0; i < phones.Length; i++)
            {
                Guest g = phones[i].Guest;
                float k = b.Mode.TwoSides && b.Roster[i].Team == 1 ? -1 : 1;
                Assert.Equal("P" + i, g.Battle.Names[0]);
                Assert.Equal(0, g.Duel.Fighters[0].Team);
                Assert.InRange((b.Duel.Find(i).Pos * k - g.Duel.Fighters[0].Pos).Len, 0, 1.2);
                Assert.Equal(b.Duel.Fighters.Count(f => f.Alive), g.Duel.Fighters.Count(f => f.Alive));
                int foe = b.Roster[i].Team == 0 ? 1 : 0;
                if (b.Mode.TwoSides) Assert.Equal(b.Info.Score[b.Roster[i].Team], g.Battle.Score[0], 0);
                foreach (Fighter f in b.Duel.Fighters.Where(f => f.Armed && f.Alive))
                {
                    int at = f.Index == i ? 0 : f.Index == 0 ? i : f.Index;
                    Fighter seen = g.Duel.Find(at);
                    Assert.Equal(f.Class, seen.Class);
                    Assert.Equal(Math.Ceiling(f.Hp), seen.Hp, 0);
                    Assert.Equal(f.Team == b.Roster[i].Team, seen.Team == 0);
                }
                for (int q = 0; q < b.Info.Posts.Count; q++)
                {
                    Post real = b.Info.Posts[q], shown = g.Battle.Posts.Single(p => (p.Pos * k - real.Pos).Len < 0.1f);
                    Assert.Equal(real.Owner < 0 ? -1 : real.Owner == b.Roster[i].Team ? 0 : 1, shown.Owner);
                }
            }
        }
    }

    [Fact]
    public void The_own_hero_reacts_at_once_and_stays_where_the_server_puts_it()
    {
        var (host, phones) = Room(Modes.Get("squad"), 2);
        Phone me = phones[1];               // the turned side
        float worst = 0;
        int checks = 0, own = 0, fired = 0;
        var real = new Dictionary<int, V2>();
        for (int t = 0; t < 30 * 20; t++)
        {
            Wire.Now = t;
            foreach (Phone p in phones) p.Read();
            phones[0].Tick(default);
            Fighter mine = me.Guest?.Duel.Fighters[0];
            V2 before = mine?.Pos ?? default;
            bool play = me.Guest != null && me.Guest.Battle.State == BattleInfo.Stage.Play && mine.Alive && mine.Stun <= 0 && mine.Root <= 0 && mine.DashTime <= 0;
            me.Tick(new Command { Move = new V2((float)Math.Cos(t * 0.05), (float)Math.Sin(t * 0.05)), Fire = t % 60 < 30, Look = new V2(0, 5) });
            if (me.Guest != null) own += me.Guest.Duel.Events.Count(e => e.Type == EventType.Shoot && e.Fighter == 0);
            host.Step(null);
            fired += host.Battle.Duel.Events.Count(e => e.Type == EventType.Shoot && e.Fighter == 1);
            Fighter f = host.Battle.Duel.Find(1);
            real[t] = f.Pos * -1f;
            // The phone is ahead of the server by one trip there.
            if (play && t > 200 && real.ContainsKey(t) && f.Alive && f.Calm > 1)
            {
                checks++;
                worst = Math.Max(worst, (mine.Pos - real[t]).Len);
            }
        }
        output.WriteLine($"{checks} checks, largest distance {worst:0.00} m, {own} own shots shown, {fired} fired");
        Assert.True(checks > 100);
        Assert.True(fired > 30);
        Assert.InRange(own, fired * 0.85, fired * 1.15);       // no missing and no invented shots
        Assert.True(worst < 1.3f, worst + " m");        // about 0.1 s of walking plus a small correction
    }

    [Fact]
    public void A_ten_against_ten_battle_fits_into_a_phone_connection()
    {
        var (host, phones) = Room(Modes.Get("war"), 1);
        for (int t = 0; t < 30 * 60; t++) { Wire.Now = t; phones[0].Read(); phones[0].Tick(default); host.Step(null); }
        Wire down = (Wire)host.Seats[0].Link, up = phones[0].Wire;
        output.WriteLine($"down {down.Bytes / 60 / 1024.0:0.0} KB/s, {down.Bytes / down.Count} bytes per message, up {up.Bytes / 60 / 1024.0:0.0} KB/s");
        Assert.True(down.Bytes / 60 < 24 * 1024, "too much data");
    }

    [Fact]
    public void Whoever_hides_is_not_told_to_the_other_team()
    {
        ModeDef mode = Modes.Get("squad");
        var (host, phones) = Room(mode, 2);
        while (host.Battle.Info.State != BattleInfo.Stage.Play) { Wire.Now++; host.Step(null); foreach (Phone p in phones) p.Read(); }
        Fighter f = host.Battle.Duel.Find(1);
        int hiddenTicks = 0;
        for (int t = 0; t < 40; t++)
        {
            Wire.Now++;
            f.Pos = host.Battle.Map.Bushes[0];
            f.Quiet = f.Calm = 9;
            f.Hp = f.MaxHp;
            foreach (Phone p in phones) { p.Read(); p.Tick(default); }
            host.Step(null);
            if (f.Hidden) hiddenTicks++;
        }
        Assert.True(hiddenTicks > 20);
        Fighter seen = phones[0].Guest.Duel.Find(1);
        Assert.True(seen.Hidden);
        Assert.True((seen.Pos - f.Pos).Len > 3, "the position was sent");
    }

    [Fact]
    public void A_bot_keeps_the_place_of_somebody_who_leaves()
    {
        var (host, phones) = Room(Modes.Get("team"), 2);
        for (int t = 0; t < 200; t++) { Wire.Now = t; foreach (Phone p in phones) { p.Read(); p.Tick(default); } host.Step(null); }
        V2 stood = host.Battle.Duel.Find(1).Pos;
        phones[1].Wire.Close();
        for (int t = 200; t < 500; t++) { Wire.Now = t; phones[0].Read(); phones[0].Tick(default); host.Step(null); }
        Assert.True(host.Seats[1].Away > 9);
        Assert.True((host.Battle.Duel.Find(1).Pos - stood).Len > 2, "nobody plays the empty seat");
    }

    [Fact]
    public void Broken_messages_close_the_connection_and_never_the_battle()
    {
        var (host, phones) = Room(Modes.Get("squad"), 3);
        var rng = new Random(9);
        for (int t = 0; t < 300; t++)
        {
            Wire.Now = t;
            phones[0].Read(); phones[0].Tick(default);
            var junk = new byte[rng.Next(0, 14)];
            rng.NextBytes(junk);
            if (!phones[1].Wire.Closed) phones[1].Wire.Send(Msg.Command, junk);
            if (t == 50) phones[2].Wire.Send(Msg.Command, [1, 0, 7, 0, 0]);         // right length, but there is no seventh button
            host.Step(null);
        }
        Assert.True(phones[1].Wire.Closed && phones[2].Wire.Closed);
        Assert.False(phones[0].Wire.Closed);
        Assert.Equal(6, host.Battle.Duel.Fighters.Count(f => f.Armed));
    }

    [Fact]
    public void Friends_on_the_same_wifi_play_together()
    {
        const int port = 27788;
        var room = new LanRoom(Make.Player("Host", ClassId.Guardian), port) { Mode = Modes.Get("team") };
        Assert.Equal("", room.Problem);
        var links = Enumerable.Range(0, 3).Select(_ => Link.WifiJoin("127.0.0.1", port)).ToArray();
        var clock = Stopwatch.StartNew();
        var told = new bool[3];
        while (room.People < 4 && clock.Elapsed.TotalSeconds < 10)
        {
            room.Poll();
            for (int i = 0; i < 3; i++) if (!told[i] && links[i].State == Link.Status.Ready) { told[i] = true; links[i].Send(Msg.Info, Make.Player("Friend" + i, (ClassId)i).Write()); }
            Thread.Sleep(5);
        }
        Assert.Equal(4, room.People);
        BattleHost host = room.Start(0.5f, 77);
        Assert.Equal(10, host.Battle.Roster.Count);
        Assert.Equal(new[] { 0, 1, 0, 1 }, host.Battle.Roster.Take(4).Select(r => r.Team));
        var guests = new Guest[3];
        bool lobby = false;
        for (int t = 0; t < 180; t++)
        {
            host.Step(new Command { Move = new V2(0, 1) });
            for (int i = 0; i < 3; i++)
            {
                while (links[i].Read(out byte[] m))
                {
                    var r = new BinaryReader(new MemoryStream(m, 1, m.Length - 1));
                    if (m[0] == (byte)Msg.Lobby) lobby = true;
                    else if (m[0] == (byte)Msg.Start) { r.ReadByte(); guests[i] = new Guest(r); }
                    else if (m[0] == (byte)Msg.Snapshot) guests[i].Snapshot(r);
                }
                if (guests[i] != null) links[i].Send(Msg.Command, guests[i].Tick(new Command { Move = new V2(1, 0) }));
            }
            Thread.Sleep(3);
        }
        Assert.True(lobby);
        Assert.All(guests, g => { Assert.NotNull(g); Assert.Equal(10, g.Duel.Fighters.Count); Assert.Equal(BattleInfo.Stage.Play, g.Battle.State); });
        Assert.Equal("Friend1", guests[1].Battle.Names[0]);
        links[0].Close();
        room.Close();
        foreach (Link l in links) l.Close();
    }
}

public class ArsenalTests
{
    static Profile Hero(ClassId c = ClassId.Hunter, int gold = 0) { var p = new Profile { Gold = gold, Iron = 500 }; p.Choose(c); return p; }
    static Profile Copy(Profile p)
    {
        var save = new Dictionary<string, int>();
        p.Save((k, v) => save[k] = v);
        var q = new Profile();
        q.Load((k, d) => save.TryGetValue(k, out int v) ? v : d);
        return q;
    }

    [Fact]
    public void Guns_need_level_and_gold_and_are_kept()
    {
        Profile p = Hero(gold: 700);
        Assert.True(p.OwnsGun(Guns.Warden) && p.OwnsGun(Guns.Sidewinder) && p.OwnsGun(Guns.Blade));
        Assert.False(p.BuyGun(Guns.Longwatch));             // level 7
        Assert.False(p.EquipGun(Guns.Longwatch));
        p.Hero.Level = 8;
        Assert.False(p.BuyGun(Guns.Longwatch));             // 1000 gold
        p.Gold = 3000;
        Assert.True(p.BuyGun(Guns.Longwatch));
        Assert.False(p.BuyGun(Guns.Longwatch));
        Assert.Equal(2000, p.Gold);
        Assert.True(p.EquipGun(Guns.Longwatch) && p.EquipGun(Guns.Blade));
        Assert.True(p.ForgeGun(Guns.Longwatch) && p.ForgeGun(Guns.Longwatch));
        Profile q = Copy(p);
        Assert.Equal(2, q.GunRank(Guns.Longwatch));
        Assert.Equal(Guns.Longwatch, q.Loadout.Gun);
        Assert.Equal(Guns.Blade, q.Loadout.Side);
        Build b = q.MissionBuild();
        Assert.Equal(2, b.GunRank);
        Assert.Equal(0, b.SideRank);
        Assert.True(new Duel(b, Build.Fair(ClassId.Hunter, Loadout.Starter), Arenas.Court, 0).Fighters[0].ArmPower[0] > 1.07f);
    }

    [Fact]
    public void The_arena_opens_every_gun_but_ignores_the_forge()
    {
        Profile p = Hero(gold: 9000);
        p.Hero.Level = 30;
        p.BuyGun(Guns.Bellbreaker);
        for (int i = 0; i < 4; i++) Assert.True(p.ForgeGun(Guns.Bellbreaker));
        Assert.True(p.EquipArenaGun(Guns.Bellbreaker) && p.EquipArenaGun(Guns.Judge));
        Assert.False(p.OwnsGun(Guns.Judge));
        Build b = p.FairBuild();
        Assert.Equal(Guns.Bellbreaker, b.Loadout.Gun);
        Assert.Equal(Guns.Judge, b.Loadout.Side);
        Assert.Equal(0, b.GunRank);
        Assert.Equal(Guns.Judge, Copy(p).Arena.Side);
    }

    [Fact]
    public void Version_three_saves_keep_everything_and_get_the_starter_guns()
    {
        Profile p = Hero(ClassId.Shaman, 1234);
        p.Hero.Level = 12;
        p.FinishMission(0, 7);
        p.NewDay(20000);
        p.Stats[(int)Stat.Kills] = 900;
        var save = new Dictionary<string, int>();
        p.Save((k, v) => save[k] = v);
        foreach (string k in save.Keys.Where(k => k.StartsWith("gun.") || k.StartsWith("lg.") || k.StartsWith("lw.") || k.StartsWith("ln.") || k is "lo.g" or "lo.s" or "la.g" or "la.s" or "cw.7" or "st.10" or "st.11" or "st.12" or "st.13").ToList()) save.Remove(k);
        save["rt.v"] = 3;
        for (int i = 0; i < 5; i++) save["q." + i] = 0;
        var q = new Profile();
        q.Load((k, d) => save.TryGetValue(k, out int v) ? v : d);
        Assert.Equal(p.Gold, q.Gold);
        Assert.Equal(12, q.Hero.Level);
        Assert.Equal(p.StarCount, q.StarCount);
        Assert.True(q.Loadout.Legal(Classes.Get(ClassId.Shaman), 12) && q.Loadout.Gun == Guns.Warden && q.Loadout.Side == Guns.Sidewinder);
        Assert.Equal(1000, q.League[1]);
        Assert.Equal(80, q.Wears[(int)CosmeticKind.Gun]);
        for (int i = 0; i < Quest.Count; i++) Assert.Equal(0, q.QuestDone(i));          // 900 old kills do not finish a new quest
    }

    [Fact]
    public void The_bot_league_moves_with_results_and_never_with_raids_or_online_battles()
    {
        Profile p = Hero();
        var me = new Fighter { Kills = 7, Traps = 3 };
        ModeDef team = Modes.Get("team"), raid = Modes.Get("raid"), alone = Modes.Get("showdown");
        Reward won = p.FinishBattle(team, 1, 0, 0, me, 150, true);
        Assert.Equal(20, won.Change);
        Assert.Equal(1020, p.League[team.Id]);
        Assert.True(won.Gold > 50 && won.Xp > 50);
        Assert.Equal(-20, p.FinishBattle(team, 0, 0, 4, me, 150, true).Change);
        Assert.Equal(0, p.FinishBattle(team, 1, 0, 0, me, 150, false).Change);
        Assert.Equal(0, p.FinishBattle(raid, 1, 0, 0, me, 90, true).Change);
        Assert.Equal(30, p.FinishBattle(alone, 1, 1, 0, me, 90, true).Change);
        Assert.Equal(-20, p.FinishBattle(alone, 0, 8, 0, me, 20, true).Change);
        Assert.Equal(35, p.Stats[(int)Stat.Takedowns] - 7);
        Assert.Equal(4, p.Stats[(int)Stat.Battles]);
        Assert.Equal(1, p.Stats[(int)Stat.Bosses]);
        Assert.Equal(2, p.LeagueGames[team.Id]);
        Assert.Equal(p.League[alone.Id], Copy(p).League[alone.Id]);
        Assert.InRange(Profile.BotSkill(1000), 0.1, 0.25);
        Assert.Equal(1, Profile.BotSkill(2400));
    }

    [Fact]
    public void Quests_of_one_day_are_different_and_every_quest_appears()
    {
        var daily = new HashSet<string>(); var weekly = new HashSet<string>();
        for (int day = 20000; day < 20100; day++)
        {
            string[] t = Enumerable.Range(0, Quest.Count).Select(i => Quest.Get(i, day).Text).ToArray();
            Assert.Equal(Quest.Count, t.Distinct().Count());
            for (int i = 0; i < 3; i++) daily.Add(t[i]);
            weekly.Add(t[3]); weekly.Add(t[4]);
        }
        Assert.Equal(9, daily.Count);
        Assert.Equal(7, weekly.Count);
        Assert.True(Achievement.All.Length < 32);           // one bit each
        Assert.Equal(Guns.All.Length, Achievement.All.Single(a => a.Stat == Stat.Guns).Need);
    }

    [Fact]
    public void Losing_quickly_is_no_way_to_get_rich()
    {
        Profile p = Hero();
        var me = new Fighter();
        Reward quick = p.FinishBattle(Modes.Get("duel"), 0, 0, 0, me, 12, true), honest = p.FinishBattle(Modes.Get("team"), 1, 0, 1, me, 150, true);
        Assert.True(quick.Gold < honest.Gold / 4);
    }
}
