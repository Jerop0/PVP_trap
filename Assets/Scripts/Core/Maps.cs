using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    // EDIT THIS FILE to change the maps. Every wall is a box: what you see is exactly what stops feet and bullets.
    // B, S and R place something for team 0 and, turned by half a circle, the same for team 1, so both sides are always equal.
    public enum Theme { Desert, Port, Factory, Snow, City, Range }
    public enum Boost { Health, Armour, Ammo, Damage, Speed }

    public struct Pick { public Boost Kind; public V3 Pos; }

    public class MapDef
    {
        public int Id;
        public string Key, Name;
        public float HalfX, HalfZ;
        public Stuff Floor = Stuff.Concrete;
        public Theme Theme;
        public Box[] Boxes;
        public Ramp[] Ramps;
        public V3[][] Spawns;       // team 0, team 1, everybody for himself
        public V3[] Posts;          // places to hold: the middle one first
        public V3[] Sites;          // where the bomb can be placed, on the side of team 1
        public Pick[] Picks;
        World world;
        public World World { get { if (world == null) lock (this) { if (world == null) world = new World(this); } return world; } }
    }

    public static class Maps
    {
        const Stuff Co = Stuff.Concrete, Pl = Stuff.Plaster, Br = Stuff.Brick, Me = Stuff.Metal, Cr = Stuff.Crate, Sa = Stuff.Sandbag, Wo = Stuff.Wood, Ro = Stuff.Rock, Ba = Stuff.Barrier, Ru = Stuff.Rust;

        class Plan
        {
            public readonly MapDef M;
            readonly List<Box> boxes = new List<Box>();
            readonly List<Ramp> ramps = new List<Ramp>();
            readonly List<Pick> picks = new List<Pick>();
            float sx, sz, sw, sd;

            public Plan(int id, string key, string name, float hx, float hz, Theme theme, Stuff floor, float wall, Stuff border)
            {
                M = new MapDef { Id = id, Key = key, Name = name, HalfX = hx, HalfZ = hz, Theme = theme, Floor = floor, Posts = new V3[0], Sites = new V3[0] };
                One(-hx - 1, -hz - 1, hx + 1, -hz, wall, border); One(-hx - 1, hz, hx + 1, hz + 1, wall, border); One(-hx - 1, -hz, -hx, hz, wall, border); One(hx, -hz, hx + 1, hz, wall, border);
            }
            // only here
            public void One(float x0, float z0, float x1, float z1, float top, Stuff s, int tone = 0, float from = 0) { boxes.Add(new Box { X0 = Math.Min(x0, x1), X1 = Math.Max(x0, x1), Z0 = Math.Min(z0, z1), Z1 = Math.Max(z0, z1), Y0 = from, Y1 = top, Stuff = s, Tone = (byte)tone }); }
            public void B(float x0, float z0, float x1, float z1, float top, Stuff s, int tone = 0, float from = 0) { One(x0, z0, x1, z1, top, s, tone, from); One(-x1, -z1, -x0, -z0, top, s, tone > 0 ? tone + 1 : 0, from); }
            public void R(float x0, float z0, float x1, float z1, float from, float to, int way, Stuff s) { ramps.Add(new Ramp { X0 = x0, Z0 = z0, X1 = x1, Z1 = z1, Y0 = from, Y1 = to, Way = (byte)way, Stuff = s }); ramps.Add(new Ramp { X0 = -x1, Z0 = -z1, X1 = -x0, Z1 = -z0, Y0 = from, Y1 = to, Way = (byte)((way + 2) % 4), Stuff = s }); }
            // a crate, 1 m wide and high; level: how many are below it
            public void C(float x, float z, int level = 0, float size = 1.1f) { B(x - size / 2, z - size / 2, x + size / 2, z + size / 2, size * (level + 1), Cr, 0, size * level); }
            // a shipping container; along: its long side follows z
            public void K(float x, float z, bool along, int tone, int level = 0) { float a = along ? 1.22f : 3.03f, b = along ? 3.03f : 1.22f; B(x - a, z - b, x + a, z + b, 2.6f * (level + 1), Stuff.Container, tone, 2.6f * level); }
            public void Bags(float x, float z, bool along, float half = 1.5f) { B(x - (along ? 0.35f : half), z - (along ? half : 0.35f), x + (along ? 0.35f : half), z + (along ? half : 0.35f), 0.95f, Sa); }
            public void Stop(float x, float z, bool along, float half = 1.5f) { B(x - (along ? 0.3f : half), z - (along ? half : 0.3f), x + (along ? 0.3f : half), z + (along ? half : 0.3f), 1.0f, Ba); }
            public void P(Boost k, float x, float z, bool twin = true) { picks.Add(new Pick { Kind = k, Pos = new V3(x, 0, z) }); if (twin) picks.Add(new Pick { Kind = k, Pos = new V3(-x, 0, -z) }); }
            // Where team 0 starts: ten free places are found in this rectangle.
            public void Start(float x, float z, float w, float d) { sx = x; sz = z; sw = w; sd = d; }

            public MapDef Done()
            {
                M.Boxes = boxes.ToArray(); M.Ramps = ramps.ToArray();
                World w = M.World;
                Func<float, float, float, bool> free = (x, z, r) => { float a = x, b = z; w.PushOut(ref a, ref b, 0.1f, 1.8f, r); return Math.Abs(a - x) + Math.Abs(b - z) < 0.01f; };
                var home = new List<V3>(); var all = new List<V3>();
                for (float z = sz; z <= sz + sd && home.Count < 10; z += 1.7f) for (float x = sx; x <= sx + sw && home.Count < 10; x += 1.7f) if (free(x, z, 0.6f) && w.FloorAt(x, z, 0.5f) < 0.4f) home.Add(new V3(x, w.FloorAt(x, z, 0.5f), z));
                // For everybody alone: places all over the map, always the one furthest from those already chosen.
                var can = new List<V3>();
                for (float z = -M.HalfZ + 2; z < M.HalfZ - 1; z += 2) for (float x = -M.HalfX + 2; x < M.HalfX - 1; x += 2) if (free(x, z, 0.9f) && w.FloorAt(x, z, 0.5f) < 0.4f) can.Add(new V3(x, w.FloorAt(x, z, 0.5f), z));
                while (all.Count < 16 && can.Count > 0)
                {
                    int best = 0; float far = -1;
                    for (int i = 0; i < can.Count; i++) { float d = 1e9f; foreach (V3 p in all) d = Math.Min(d, (p - can[i]).Len2); if (d > far) { far = d; best = i; } }
                    all.Add(can[best]); can.RemoveAt(best);
                }
                var away = new V3[home.Count];
                for (int i = 0; i < away.Length; i++) away[i] = new V3(-home[i].X, home[i].Y, -home[i].Z);
                M.Spawns = new[] { home.ToArray(), away, all.ToArray() };
                for (int i = 0; i < picks.Count; i++) { Pick p = picks[i]; p.Pos.Y = w.FloorAt(p.Pos.X, p.Pos.Z, 1.4f); picks[i] = p; }
                M.Picks = picks.ToArray();
                for (int i = 0; i < M.Posts.Length; i++) M.Posts[i].Y = w.FloorAt(M.Posts[i].X, M.Posts[i].Z, 1.4f);
                for (int i = 0; i < M.Sites.Length; i++) M.Sites[i].Y = w.FloorAt(M.Sites[i].X, M.Sites[i].Z, 1.4f);
                return M;
            }
        }

        // A desert town: a house in the middle with a passage, two raised yards and narrow gates.
        static MapDef Sandstone()
        {
            var p = new Plan(0, "sandstone", "Sandstone", 25, 33, Theme.Desert, Stuff.Concrete, 5, Pl);
            p.B(-9, -4, -1.7f, 4, 4.2f, Pl); p.One(-1.7f, -4, 1.7f, 4, 4.2f, Pl, 0, 3);                                   // the middle house
            p.B(-9.6f, -4.5f, -8.8f, -3.7f, 4.7f, Br); p.C(-3.2f, -6.2f); p.C(-4.3f, -6.2f); p.C(-3.75f, -6.2f, 1); p.C(3.4f, -7.4f, 0, 1.3f);
            p.B(-25, -14.6f, -20, -13.8f, 3.6f, Pl); p.B(-16.4f, -14.6f, -9, -13.8f, 3.6f, Pl); p.B(-9.8f, -13.8f, -9, -9, 3.6f, Pl);      // left gate
            p.B(-25, -6, -17, 3, 1.05f, Stuff.Tiles); p.R(-23.5f, -9.2f, -20.5f, -6, 0, 1.05f, 0, Stuff.Tiles); p.B(-17.7f, -5.4f, -17, -1.4f, 2.1f, Pl, 0, 1.05f); p.C(-23.6f, 1.6f, 0, 2.2f); p.Bags(-13.4f, -2, true);
            p.B(12.5f, -22, 21, -13, 4.6f, Pl); p.B(20.2f, -13, 21, -9.6f, 2.4f, Br); p.B(9.4f, -9.6f, 13.4f, -8.8f, 3.4f, Pl); p.B(16.8f, -5, 17.8f, -4, 1.1f, Ru); p.B(17.9f, -5.2f, 18.9f, -4.2f, 1.1f, Ru); p.Bags(20.6f, -4, false, 1.9f);
            p.B(-7, -24, -1, -23.2f, 3, Pl); p.B(3.2f, -25.4f, 9, -24.6f, 3, Pl); p.C(-9.2f, -21.6f, 0, 1.3f); p.C(6.4f, -18.6f, 0, 1.3f); p.C(7.7f, -18.4f); p.Bags(-3.4f, -14.6f, false, 1.7f); p.Bags(-13, -20, false, 1.4f); p.B(1.4f, -13, 2.4f, -12, 1.1f, Ru); p.B(-25, -24, -21.4f, -21, 3.4f, Pl);
            p.M.Posts = new[] { new V3(0, 0, 0), new V3(-20.6f, 0, 0), new V3(20.6f, 0, 0) }; p.M.Sites = new[] { new V3(20.8f, 0, 3), new V3(-15.2f, 0, 10) };
            p.P(Boost.Health, -12.6f, -11.4f); p.P(Boost.Armour, 0, -10.4f); p.P(Boost.Ammo, 11.2f, -16); p.P(Boost.Damage, 0, 0, false); p.P(Boost.Speed, -23.4f, -2);
            p.Start(-14, -31.4f, 28, 5);
            return p.Done();
        }

        // Containers in two layers. Crates lead to the roofs.
        static MapDef Port()
        {
            var p = new Plan(1, "port", "Container Port", 21, 31, Theme.Port, Stuff.Concrete, 4, Me);
            p.K(-5.4f, -2.2f, true, 1); p.K(-5.4f, -2.2f, true, 3, 1); p.K(-2.2f, -7.6f, false, 5); p.K(-10.6f, -8.2f, false, 7); p.K(-14.6f, -2, true, 1); p.K(-17.6f, -2, true, 5); p.K(-17.6f, -2, true, 3, 1);
            p.K(5.2f, -11.4f, true, 3); p.K(7.7f, -11.4f, true, 7); p.K(7.7f, -11.4f, true, 1, 1); p.K(13.4f, -7.6f, false, 5); p.K(17.2f, -13.6f, true, 1); p.K(-8.2f, -16.4f, false, 3); p.K(-15.8f, -17, true, 5); p.K(-15.8f, -17, true, 7, 1); p.K(0.6f, -18.2f, false, 1); p.K(11.8f, -20.4f, false, 7);
            p.C(-7.4f, -3.8f); p.C(-7.4f, -2.7f); p.C(-7.4f, -2.7f, 1); p.C(3.2f, -9.6f); p.C(3.2f, -10.7f); p.C(3.2f, -10.7f, 1); p.C(10, -9.2f, 0, 1.3f); p.C(-12.8f, -13.4f, 0, 1.3f); p.C(18.6f, -4.4f, 0, 1.3f);
            p.Stop(0, -13.4f, false, 1.8f); p.Stop(-11.4f, -5, true); p.Stop(11.4f, -15.6f, true); p.Stop(-4.6f, -23.4f, false, 1.8f); p.Stop(5.6f, -23.6f, false, 1.8f); p.B(-19.8f, -22.4f, -18.8f, -21.4f, 1.1f, Ru); p.B(-18.7f, -22.6f, -17.7f, -21.6f, 1.1f, Ru); p.B(14.8f, -3, 15.8f, -2, 1.1f, Ru);
            p.M.Posts = new[] { new V3(0, 0, 0), new V3(-12, 0, 0), new V3(12, 0, 0) }; p.M.Sites = new[] { new V3(12.2f, 0, 3.6f), new V3(-11, 0, 11.6f) };
            p.P(Boost.Health, -11.8f, -11); p.P(Boost.Armour, 9.8f, -4.8f); p.P(Boost.Ammo, -19.2f, -9.4f); p.P(Boost.Damage, 0, 0, false); p.P(Boost.Speed, 0, -15.4f);
            p.Start(-13, -29.4f, 26, 4);
            return p.Done();
        }

        // A big hall for twenty: pillars, galleries on both sides and three places to hold.
        static MapDef Factory()
        {
            var p = new Plan(2, "factory", "Steelworks", 36, 42, Theme.Factory, Stuff.Concrete, 7, Br);
            for (int i = 0; i < 3; i++) p.B(-7.6f - i * 9.4f, -7.4f, -6.6f - i * 9.4f, -6.4f, 7, Co); p.B(6.6f, -7.4f, 7.6f, -6.4f, 7, Co); p.B(16, -7.4f, 17, -6.4f, 7, Co); p.B(25.4f, -7.4f, 26.4f, -6.4f, 7, Co);
            p.One(-3, -3, 3, 3, 0.35f, Me); p.B(-6.2f, -2.4f, -5.2f, 2.4f, 1.1f, Me); p.B(-2.4f, -7, 2.4f, -6, 1.1f, Me);
            // galleries, 3 m up
            p.B(-36, -16, -30, 10, 3.2f, Me, 0, 2.9f); p.B(-30.4f, -16, -30, 10, 4.2f, Me, 0, 3.2f); p.R(-35.6f, -23.6f, -32.4f, -16, 0, 3.2f, 0, Me); p.B(-30.6f, -10, -30, -9.4f, 2.9f, Co); p.B(-30.6f, 2, -30, 2.6f, 2.9f, Co);
            p.B(-26, -20, -12, -19, 4, Br); p.B(-8, -20, 4, -19, 4, Br); p.B(8, -20, 20, -19, 4, Br); p.B(24, -20, 30, -19, 4, Br); p.B(-12.8f, -28, -12, -20, 4, Br); p.B(12, -28, 12.8f, -20, 4, Br);
            p.B(-22, -14.6f, -16, -11.4f, 2.6f, Me); p.B(14, -15, 21, -12.4f, 2.6f, Me); p.K(-9.4f, -13, true, 1); p.K(26.6f, -13.2f, true, 5); p.B(-20.4f, -2, -16.6f, 2, 1.3f, Cr); p.C(-19.6f, -0.4f, 1, 1.3f); p.C(-13.2f, -5.4f, 0, 1.3f); p.C(-12, -5.4f, 0, 1.1f); p.C(5.8f, -11, 0, 1.3f); p.C(11.4f, -4.4f, 0, 1.3f);
            p.Stop(0, -14.4f, false, 2.2f); p.Stop(-14, -10, false); p.Stop(20.6f, -8.6f, false); p.Stop(-26.6f, -7, true, 1.8f); p.Stop(11, -8.2f, true); p.Bags(-24.6f, -25, false, 2); p.Bags(0, -25.4f, false, 2); p.Bags(20, -25, false, 2); p.B(-4.6f, -31, 4.6f, -30.2f, 3, Br); p.B(-24, -33, -17, -32.2f, 3, Br); p.B(17, -33, 24, -32.2f, 3, Br);
            p.B(28, -26, 29, -25, 1.1f, Ru); p.B(29.1f, -26.2f, 30.1f, -25.2f, 1.1f, Ru); p.B(-28.6f, -16, -27.6f, -15, 1.1f, Ru);
            p.M.Posts = new[] { new V3(0, 0, 0), new V3(-24.6f, 0, 0), new V3(24.6f, 0, 0) }; p.M.Sites = new[] { new V3(24.6f, 0, 3), new V3(-14.6f, 0, 8.4f) };
            p.P(Boost.Health, -15, -16.6f); p.P(Boost.Health, 23, -16.8f); p.P(Boost.Armour, 3.6f, -17); p.P(Boost.Ammo, -33, -8); p.P(Boost.Ammo, 9.8f, -23.6f); p.P(Boost.Damage, 0, 0, false); p.P(Boost.Speed, -12, -2);
            p.Start(-20, -40.4f, 40, 6);
            return p.Done();
        }

        // Small and quick, for one against one and three against three.
        static MapDef Killhouse()
        {
            var p = new Plan(3, "killhouse", "Killhouse", 13, 18, Theme.City, Stuff.Tiles, 4, Wo);
            p.One(-1.6f, -1.6f, 1.6f, 1.6f, 1.15f, Cr); p.One(-0.8f, -0.8f, 0.8f, 0.8f, 2.4f, Cr, 0, 1.15f);
            p.B(-13, -5.4f, -9.6f, -5, 3, Wo); p.B(-7, -5.4f, -2.6f, -5, 3, Wo); p.B(-3, -5, -2.6f, -3, 3, Wo); p.B(1.6f, -7.4f, 6, -7, 3, Wo); p.B(5.6f, -7, 6, -3.4f, 3, Wo); p.B(8.6f, -4, 13, -3.6f, 3, Wo); p.B(-8.4f, -1.6f, -8, 2.6f, 3, Wo);
            p.B(-6.6f, -11.6f, -6.2f, -8, 3, Wo); p.B(-1.8f, -12.4f, 2.4f, -12, 3, Wo); p.B(8, -12, 8.4f, -8.4f, 3, Wo); p.C(-10.6f, -9.4f); p.C(4, -10.4f); p.C(5.1f, -10.4f); p.C(11.4f, -6.2f, 0, 1.3f); p.Bags(-5, -14.4f, false, 1.3f); p.Bags(6, -14.6f, false, 1.3f); p.B(-11.4f, -1.4f, -10.4f, -0.4f, 1.1f, Ru); p.C(-4.6f, -1.8f);
            p.M.Posts = new[] { new V3(3.4f, 0, 0) }; p.M.Posts[0] = new V3(0, 0, -3.4f); p.M.Posts = new[] { new V3(0, 1.15f, 0) }; p.M.Sites = new[] { new V3(4, 0, 5), new V3(-10.6f, 0, 7) };
            p.P(Boost.Health, -10.8f, -7.2f); p.P(Boost.Armour, 11, -1); p.P(Boost.Ammo, 0, -9.4f);
            p.Start(-8.4f, -16.8f, 17, 3.6f);
            return p.Done();
        }

        // Rocks, bunkers and long sight lines in the snow.
        static MapDef Station()
        {
            var p = new Plan(4, "station", "Ice Station", 30, 38, Theme.Snow, Stuff.Snow, 5, Ro);
            p.B(-6, -5, 6, -4.4f, 3.4f, Co); p.B(-6, -4.4f, -5.4f, -1.6f, 3.4f, Co); p.B(5.4f, -4.4f, 6, -1.6f, 3.4f, Co); p.One(-6, -5, 6, 5, 3.7f, Co, 0, 3.4f); p.One(-1, -1, 1, 1, 1.1f, Me);              // the bunker
            p.B(-24, -10, -14, -4, 4, Me); p.R(-14, -9, -9.4f, -6.4f, 0, 2.4f, 3, Me); p.B(-14.02f, -9.2f, -14, -6.2f, 4, Me); p.B(-20, 2, -17, 3, 1.1f, Co);
            p.B(12, -14, 20, -9, 3.2f, Ro); p.B(14, -12.6f, 18, -10, 4.4f, Ro, 0, 3.2f); p.B(22.4f, -5.6f, 26, -2.4f, 2.2f, Ro); p.B(-11.6f, -18.4f, -7, -15, 2.6f, Ro); p.B(3, -17.6f, 6.4f, -15.2f, 1.6f, Ro); p.B(-27, -19, -22, -15.4f, 3, Ro); p.K(19.4f, -20, false, 5); p.K(26, -14, true, 1);
            p.C(8.4f, -7.4f, 0, 1.3f); p.C(9.7f, -7.4f, 0, 1.1f); p.C(-11.6f, -3, 0, 1.3f); p.Bags(-1.6f, -10.6f, false, 2); p.Bags(-15.8f, -13, false, 1.8f); p.Bags(10.6f, -19.6f, false, 1.8f); p.Stop(-3, -22.6f, false, 2); p.Stop(5, -24, false, 2); p.Stop(-26, -6, true); p.Stop(15, -4.6f, true, 1.8f); p.B(-15, -27, -8, -26.2f, 2.8f, Co); p.B(9, -28, 16, -27.2f, 2.8f, Co); p.B(20.6f, -26, 21.6f, -25, 1.1f, Ru);
            p.M.Posts = new[] { new V3(0, 0, 2.6f), new V3(-22, 0, 0), new V3(22, 0, 0) }; p.M.Posts[0] = new V3(3, 0, 0); p.M.Posts[0] = new V3(0, 0, 0); p.M.Sites = new[] { new V3(21, 0, 0.6f), new V3(-9.6f, 0, 11.6f) };
            p.P(Boost.Health, -12.6f, -12.4f); p.P(Boost.Armour, 9.6f, -12); p.P(Boost.Ammo, 24, -8.4f); p.P(Boost.Damage, 0, -3.2f); p.P(Boost.Speed, -26.4f, -11.4f);
            p.Start(-15, -36.4f, 30, 5.4f);
            return p.Done();
        }

        // A street between two brick houses with broken cars.
        static MapDef Downtown()
        {
            var p = new Plan(5, "downtown", "Downtown", 27, 35, Theme.City, Stuff.Rock, 9, Stuff.Facade);
            p.B(-13, -5.6f, -5, 5.6f, 6.4f, Br); p.One(-5, -5.6f, 5, -5, 0.2f, Co); p.One(-5, 5, 5, 5.6f, 0.2f, Co); p.One(-2, -0.9f, 2, 0.9f, 1.25f, Me); p.B(-5, -12.6f, -3, -8.4f, 1.3f, Me);     // cars
            p.B(-27, -16, -19, -8, 6.4f, Br); p.B(-16.4f, -17, -8, -16.2f, 3, Br); p.B(-8.8f, -16.2f, -8, -11.4f, 3, Br); p.B(8.6f, -19, 17, -11, 6.4f, Br); p.B(20.4f, -17.4f, 22.4f, -13.2f, 1.3f, Me); p.B(20, -8.6f, 27, -7.8f, 3, Br); p.B(9, -8.2f, 13, -7.4f, 1.1f, Co);
            p.C(-17.4f, -4.4f, 0, 1.3f); p.C(-17.4f, -3.1f, 0, 1.1f); p.C(16.4f, -4, 0, 1.3f); p.Stop(0, -15.4f, false, 2); p.Stop(-22.6f, -4.4f, false, 1.8f); p.Stop(6.6f, -22.6f, false, 2); p.Stop(-6.6f, -22.4f, false, 2); p.Bags(-13, -21.6f, false, 1.8f); p.Bags(17.6f, -23.6f, false, 1.8f); p.B(-2.4f, -26.4f, 2.4f, -25.6f, 2.8f, Br); p.B(23.8f, -4, 24.8f, -3, 1.1f, Ru); p.B(-26, -21, -24, -18, 1.3f, Me); p.B(24, -25, 26.4f, -22, 2.2f, Me);
            p.M.Posts = new[] { new V3(0, 0, 3), new V3(-20, 0, 0), new V3(20, 0, 0) }; p.M.Posts[0] = new V3(0, 1.25f, 0); p.M.Sites = new[] { new V3(20.4f, 0, 2.4f), new V3(-20.6f, 0, 13) }; p.M.Sites[1] = new V3(-14.6f, 0, 9.6f);
            p.P(Boost.Health, -14.8f, -8.6f); p.P(Boost.Armour, 6.6f, -9.2f); p.P(Boost.Ammo, 18.6f, -10); p.P(Boost.Damage, 0, -3.4f); p.P(Boost.Speed, -10.6f, -14);
            p.Start(-14, -33.4f, 28, 5);
            return p.Done();
        }

        // The training ground: lanes with targets, an obstacle course and one of everything.
        static MapDef Range()
        {
            var p = new Plan(6, "range", "Training Ground", 24, 46, Theme.Range, Stuff.Concrete, 4, Co);
            for (int i = -2; i <= 2; i++) if (i != 0) p.One(i * 4.4f - 2.3f, -34.6f, i * 4.4f - 2.1f, -31, 1.05f, Wo); p.One(-11, -33.2f, 11, -32.6f, 1.05f, Wo);
            p.One(-11.4f, -34.6f, -11, 44, 3, Co); p.One(11, -34.6f, 11.4f, 44, 3, Co);
            // course on the right: jump, crouch, crawl
            p.One(12.4f, -26, 23, -25.4f, 0.9f, Wo); p.One(12.4f, -20, 23, -19.4f, 0.9f, Wo); p.One(12.4f, -14, 23, -10, 2, Co, 0, 1.4f); p.One(11.4f, -14, 12.4f, -10, 2, Co); p.One(23, -14, 24, -10, 2, Co); p.One(12.4f, -4, 23, 1, 1.6f, Co, 0, 0.72f); p.One(11.4f, -4, 12.4f, 1, 1.6f, Co); p.One(23, -4, 24, 1, 1.6f, Co);
            p.One(13, 6, 14.3f, 7.3f, 1.1f, Cr); p.One(15.6f, 8, 16.9f, 9.3f, 2.1f, Cr); p.One(18.2f, 6, 22, 14, 3, Co); ((Action)(() => { }))();
            p.One(-22, -20, -20, -12, 1.1f, Sa); p.One(-17, -8, -13, -7.2f, 2.6f, Br); p.One(-21, 2, -17, 6, 1.05f, Stuff.Tiles); p.One(-15, 10, -13.6f, 11.4f, 1.1f, Cr);
            p.P(Boost.Health, -21, -36, false); p.P(Boost.Armour, -19, -36, false); p.P(Boost.Ammo, -17, -36, false); p.P(Boost.Damage, -15, -36, false); p.P(Boost.Speed, -13, -36, false);
            p.Start(-1, -38, 3, 4);
            return p.Done();
        }

        static readonly Func<MapDef>[] makers = { Sandstone, Port, Factory, Killhouse, Station, Downtown, Range };
        static readonly MapDef[] made = new MapDef[7];
        public const int Count = 6, Training = 6;
        public static MapDef Get(int id) { if (id < 0 || id >= made.Length) return null; lock (makers) { if (made[id] == null) made[id] = makers[id](); return made[id]; } }
    }
}
