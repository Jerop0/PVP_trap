using System;
using System.Collections.Generic;
using System.Linq;
using RuneTrap.Core;

namespace RuneTrap.Tests;

// Helpers for all rule tests.
public static class Lab
{
    // An empty flat field, 100 m in every direction.
    public static MapDef Field(params Box[] boxes)
    {
        var m = new MapDef { Id = 99, Key = "field", Name = "Field", HalfX = 100, HalfZ = 100, Boxes = boxes, Ramps = [], Picks = [], Spawns = [[new V3(0, 0, -10)], [new V3(0, 0, 10)], [new V3(0, 0, -10), new V3(0, 0, 10)]], Posts = [], Sites = [] };
        return m;
    }

    public static Fight Duel(float gap, string gunA = "ak47", string gunB = "ak47", MapDef? map = null, int manA = 4, int manB = 4)
    {
        var f = new Fight(map ?? Field());
        for (int i = 0; i < 2; i++)
        {
            var s = new Soldier { Index = i, Team = i }; PlayerInfo p = PlayerInfo.Plain("P" + i, i == 0 ? manA : manB);
            Weapon w = Weapons.Get(i == 0 ? gunA : gunB)!; p.Arms[w.Slot] = w.Id; s.Arm(p); f.Soldiers.Add(s);
            s.Fresh(new V3(0, 0, i == 0 ? 0 : gap), i == 0 ? 0 : Num.Pi); s.Safe = 0; s.Held = w.Slot > 2 ? 0 : w.Slot; s.Input = new Command { Yaw = s.Yaw };
        }
        return f;
    }

    // The view that puts the crosshair on this point.
    public static (float yaw, float pitch) At(Fight f, Soldier s, V3 target)
    {
        float yaw = s.Yaw, pitch = 0;
        for (int i = 0; i < 6; i++) { V3 d = target - f.Shoulder(s, yaw); yaw = (float)Math.Atan2(d.X, d.Z); pitch = (float)Math.Atan2(d.Y, d.Flat.Len); }
        return (yaw, pitch);
    }

    public static Command Aim(Fight f, Soldier s, V3 target, bool fire = false, byte stance = 0) { var (y, p) = At(f, s, target); return new Command { Yaw = y, Pitch = p, Fire = fire, Aim = true, Stance = stance }; }

    // Aims for a moment, then pulls the trigger once.
    public static List<Event> Shoot(Fight f, V3 target, byte stance = 0, float seconds = 1)
    {
        var all = new List<Event>(); Soldier a = f.Soldiers[0];
        for (int i = 0; i < seconds * 30; i++) { a.Input = Aim(f, a, target, false, stance); f.Step(); }
        a.Input = Aim(f, a, target, true, stance); f.Step(); all.AddRange(f.Events);
        a.Input = Aim(f, a, target, false, stance); f.Step(); all.AddRange(f.Events);
        return all;
    }
    public static void Run(Fight f, float seconds, Command a = default, Command b = default) { for (int i = 0; i < seconds * 30; i++) { f.Soldiers[0].Input = a; if (f.Soldiers.Count > 1) f.Soldiers[1].Input = b; f.Step(); } }
}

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
