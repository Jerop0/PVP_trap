// EDIT THIS FILE to change the battlefields.
using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    public enum Region { Court, Crypt, Ember, Frost, Rot, Capital }

    public struct Solid
    {
        public float X, Z, R;
        public Solid(float x, float z, float r) { X = x; Z = z; R = r; }
    }

    public struct Patch      // ground that hurts or slows
    {
        public float X, Z, R, Damage, StatusTime, StatusPower;
        public School School;
        public Status Status;
    }

    // Wall stops everything. Low cover and water stop feet, but shots fly over them.
    public enum BlockKind : byte { Wall, Low, Water }

    public struct Block      // a box: centre and half sizes
    {
        public float X, Z, W, H;
        public BlockKind Kind;
        public Block(float x, float z, float w, float h, BlockKind kind) { X = x; Z = z; W = w; H = h; Kind = kind; }
    }

    public class ArenaDef
    {
        public string Name;
        public Region Region;
        public float Radius = 11;           // round arenas. Team maps: far enough to contain every corner
        public float HalfX, HalfZ;          // team maps are boxes; 0 = round
        public Solid[] Solids = { };
        public Patch[] Patches = { };
        public Block[] Blocks = { };
        public V2[] Bushes = { };           // centres of cells with tall grass
        public V2[][] Spawns = { };         // one list per team
        public V2[] Posts = { }, Packs = { };       // places to hold, places with health
        public bool Boxed { get { return HalfX > 0; } }
        Grid grid;
        public Grid Map { get { return grid ?? (grid = new Grid(this)); } }

        public V2 Inside(V2 p, float margin)
        {
            if (Boxed) return new V2(Math.Max(margin - HalfX, Math.Min(HalfX - margin, p.X)), Math.Max(margin - HalfZ, Math.Min(HalfZ - margin, p.Z)));
            float max = Radius - margin;
            return p.Len > max ? p.Norm * max : p;
        }
        public bool Contains(V2 p) { return Boxed ? Math.Abs(p.X) <= HalfX && Math.Abs(p.Z) <= HalfZ : p.Len <= Radius; }
    }

    // Quick answers about walls. Every cell knows which walls are near it, so a big map costs no more than a small one.
    public class Grid
    {
        public const float Cell = 1.5f;
        const float Reach = 1.1f;                   // the widest body plus a little
        readonly ArenaDef arena;
        readonly int w, h;
        readonly float x0, z0;
        readonly int[] first, items;                // items of cell i: first[i] .. first[i + 1]. >= 0 a solid, below zero a block
        readonly bool[] bush;

        public Grid(ArenaDef a)
        {
            arena = a;
            float hx = a.Boxed ? a.HalfX : a.Radius, hz = a.Boxed ? a.HalfZ : a.Radius;
            x0 = -hx - Cell; z0 = -hz - Cell;
            w = (int)Math.Ceiling(hx * 2 / Cell) + 2; h = (int)Math.Ceiling(hz * 2 / Cell) + 2;
            first = new int[w * h + 1];
            bush = new bool[w * h];
            var all = new List<int>();
            for (int i = 0; i < w * h; i++)
            {
                first[i] = all.Count;
                float cx = x0 + (i % w + 0.5f) * Cell, cz = z0 + (i / w + 0.5f) * Cell, reach = Cell / 2 + Reach;
                for (int k = 0; k < a.Solids.Length; k++) if (Math.Abs(a.Solids[k].X - cx) < a.Solids[k].R + reach && Math.Abs(a.Solids[k].Z - cz) < a.Solids[k].R + reach) all.Add(k);
                for (int k = 0; k < a.Blocks.Length; k++) if (Math.Abs(a.Blocks[k].X - cx) < a.Blocks[k].W + reach && Math.Abs(a.Blocks[k].Z - cz) < a.Blocks[k].H + reach) all.Add(~k);
            }
            first[w * h] = all.Count;
            items = all.ToArray();
            foreach (V2 b in a.Bushes) { int c = At(b); if (c >= 0) bush[c] = true; }
        }

        int At(V2 p)
        {
            int x = (int)Math.Floor((p.X - x0) / Cell), z = (int)Math.Floor((p.Z - z0) / Cell);
            return x < 0 || z < 0 || x >= w || z >= h ? -1 : z * w + x;
        }

        public bool Bush(V2 p) { int c = At(p); return c >= 0 && bush[c]; }

        static float Gap(Block b, V2 p, float r, out V2 near)
        {
            near = new V2(Math.Max(b.X - b.W, Math.Min(b.X + b.W, p.X)), Math.Max(b.Z - b.H, Math.Min(b.Z + b.H, p.Z)));
            return (p - near).Len - r;
        }

        // feet = also low cover and water
        public bool Hits(V2 p, float r, bool feet)
        {
            int c = At(p);
            if (c < 0) return false;
            for (int i = first[c]; i < first[c + 1]; i++)
            {
                int n = items[i];
                if (n >= 0) { Solid s = arena.Solids[n]; float dx = p.X - s.X, dz = p.Z - s.Z, need = s.R + r; if (dx * dx + dz * dz < need * need) return true; continue; }
                Block b = arena.Blocks[~n];
                if (!feet && b.Kind != BlockKind.Wall) continue;
                V2 near;
                if (Gap(b, p, r, out near) < 0) return true;
            }
            return false;
        }

        // Moves a body out of everything it touches.
        public V2 Push(V2 p, float body)
        {
            int c = At(p);
            if (c < 0) return p;
            for (int i = first[c]; i < first[c + 1]; i++)
            {
                int n = items[i];
                if (n >= 0)
                {
                    Solid s = arena.Solids[n];
                    V2 d = p - new V2(s.X, s.Z);
                    float need = s.R + body;
                    if (d.Len < need) p = new V2(s.X, s.Z) + (d.Len < 1e-3f ? new V2(1, 0) : d.Norm) * need;
                    continue;
                }
                Block b = arena.Blocks[~n];
                V2 near;
                if (Gap(b, p, body, out near) >= 0) continue;
                V2 away = p - near;
                if (away.Len > 1e-3f) { p = near + away.Norm * body; continue; }
                // The middle is already inside: leave through the closest side.
                float left = p.X - (b.X - b.W), right = b.X + b.W - p.X, down = p.Z - (b.Z - b.H), up = b.Z + b.H - p.Z, least = Math.Min(Math.Min(left, right), Math.Min(down, up));
                if (least == left) p.X = b.X - b.W - body; else if (least == right) p.X = b.X + b.W + body; else if (least == down) p.Z = b.Z - b.H - body; else p.Z = b.Z + b.H + body;
            }
            return p;
        }

        public bool Sees(V2 a, V2 b)
        {
            V2 d = b - a;
            int steps = (int)(d.Len / 0.3f);
            for (int i = 1; i < steps; i++) if (Hits(a + d * ((float)i / steps), 0.05f, false)) return false;
            return true;
        }

        // Can a body walk straight from a to b?
        public bool Walks(V2 a, V2 b, float body)
        {
            V2 d = b - a;
            int steps = Math.Max(1, (int)(d.Len / 0.35f));
            for (int i = 1; i <= steps; i++) if (Hits(a + d * ((float)i / steps), body, true)) return false;
            return true;
        }
    }

    public static class Arenas
    {
        static Patch Lava(float x, float z, float r) { return new Patch { X = x, Z = z, R = r, Damage = 9, School = School.Fire, Status = Status.Burn, StatusTime = 1, StatusPower = 3 }; }
        static Patch Ice(float x, float z, float r) { return new Patch { X = x, Z = z, R = r, School = School.Frost, Status = Status.Slow, StatusTime = 0.4f, StatusPower = 0.35f }; }
        static Patch Swamp(float x, float z, float r) { return new Patch { X = x, Z = z, R = r, Damage = 3, School = School.Nature, Status = Status.Poison, StatusTime = 2, StatusPower = 3 }; }
        static Patch Fire(float x, float z, float r) { return new Patch { X = x, Z = z, R = r, Damage = 7, School = School.Fire, Status = Status.Burn, StatusTime = 1, StatusPower = 2 }; }
        static Solid S(float x, float z, float r = 0.55f) { return new Solid(x, z, r); }

        // Rows of circles make walls, so the same collision rules work for everything.
        static Solid[] Line(float x0, float z0, float x1, float z1, float r = 0.5f)
        {
            float len = (float)Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
            int n = Math.Max(1, (int)Math.Ceiling(len / (r * 1.5f)));
            var s = new Solid[n + 1];
            for (int i = 0; i <= n; i++) s[i] = new Solid(x0 + (x1 - x0) * i / n, z0 + (z1 - z0) * i / n, r);
            return s;
        }

        static Solid[] Join(params Solid[][] parts)
        {
            var all = new List<Solid>();
            foreach (Solid[] p in parts) all.AddRange(p);
            return all.ToArray();
        }

        public static readonly ArenaDef Court = new ArenaDef { Name = "Rune Court", Region = Region.Court, Solids = new[] { S(3.25f, 3.25f), S(-3.25f, 3.25f), S(-3.25f, -3.25f), S(3.25f, -3.25f) } };

        // Two battlefields for every region.
        public static readonly ArenaDef[] All =
        {
            Court,
            new ArenaDef { Name = "Graveyard", Region = Region.Crypt, Solids = Join(Line(-6, 1.5f, -3, 1.5f), Line(3, -1.5f, 6, -1.5f), new[] { S(0, 5.2f, 0.9f), S(-4.5f, -4.5f, 0.7f), S(5, 4.8f, 0.7f) }) },
            new ArenaDef { Name = "Sunken Crypt", Region = Region.Crypt, Radius = 10, Solids = Join(Line(-2.6f, 3.4f, 2.6f, 3.4f), new[] { S(-5, -1), S(5, -1), S(-3, -5), S(3, -5) }) },
            new ArenaDef { Name = "Coal Bridge", Region = Region.Ember, Solids = new[] { S(0, 0, 1.1f), S(-4.6f, 5, 0.7f), S(4.6f, -5, 0.7f) }, Patches = new[] { Lava(-6.4f, -1, 2.3f), Lava(6.4f, 1, 2.3f) } },
            new ArenaDef { Name = "Furnace Hall", Region = Region.Ember, Solids = new[] { S(-3.6f, 0, 0.8f), S(3.6f, 0, 0.8f), S(0, 5.6f, 0.8f) }, Patches = new[] { Lava(0, 2.2f, 1.5f), Lava(-6.6f, 5, 1.7f), Lava(6.6f, 5, 1.7f) } },
            new ArenaDef { Name = "Frozen Lake", Region = Region.Frost, Radius = 12, Solids = new[] { S(-5.5f, 2, 0.8f), S(5.5f, -2, 0.8f) }, Patches = new[] { Ice(0, 0, 3), Ice(-6, -5, 2.2f), Ice(6, 5, 2.2f) } },
            new ArenaDef { Name = "Ice Watch", Region = Region.Frost, Solids = Join(Line(-1.8f, 1.2f, 1.8f, 1.2f), new[] { S(-6, 4, 0.8f), S(6, 4, 0.8f), S(-4, -4), S(4, -4) }), Patches = new[] { Ice(0, 5.5f, 2.2f), Ice(-6.5f, -1, 1.8f), Ice(6.5f, -1, 1.8f) } },
            new ArenaDef { Name = "Withered Fields", Region = Region.Rot, Solids = new[] { S(-3, 3.6f, 0.75f), S(4.4f, 0.6f, 0.75f), S(-4.6f, -3.6f, 0.75f) }, Patches = new[] { Swamp(1.4f, 5.4f, 1.9f), Swamp(-7, 0.6f, 1.9f), Swamp(5.4f, -5.2f, 1.9f) } },
            new ArenaDef { Name = "Root Throne", Region = Region.Rot, Solids = Join(Line(-5.6f, 3, -3.4f, 5.2f), Line(3.4f, 5.2f, 5.6f, 3), new[] { S(-4.4f, -3.4f), S(4.4f, -3.4f) }), Patches = new[] { Swamp(-7.4f, -2, 1.7f), Swamp(7.4f, -2, 1.7f) } },
            new ArenaDef { Name = "Broken Gate", Region = Region.Capital, Radius = 12, Solids = Join(Line(-7, 2.4f, -3.4f, 2.4f), Line(3.4f, 2.4f, 7, 2.4f), new[] { S(-3, -4.4f, 0.8f), S(3, -4.4f, 0.8f) }), Patches = new[] { Fire(-7, 6, 1.7f), Fire(7, -4, 1.7f) } },
            new ArenaDef { Name = "Bell Chamber", Region = Region.Capital, Radius = 12, Solids = new[] { S(-4.6f, 0, 0.8f), S(4.6f, 0, 0.8f) } },
        };

        public static ArenaDef Get(int i) { return i >= 0 && i < All.Length ? All[i] : Court; }
        public static int IndexOf(ArenaDef a) { return Math.Max(0, Array.IndexOf(All, a)); }
        public static ArenaDef Of(Region r, int variant) { return r == Region.Court ? Court : All[1 + ((int)r - 1) * 2 + (variant & 1)]; }
    }
}
