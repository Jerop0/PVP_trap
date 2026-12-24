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

    public class ArenaDef
    {
        public string Name;
        public Region Region;
        public float Radius = 11;
        public Solid[] Solids;
        public Patch[] Patches = { };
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
