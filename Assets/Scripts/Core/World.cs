using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    // A point or direction. x = right, y = up, z = forward, in metres.
    public struct V3
    {
        public float X, Y, Z;
        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static V3 operator +(V3 a, V3 b) { return new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static V3 operator -(V3 a, V3 b) { return new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static V3 operator *(V3 a, float k) { return new V3(a.X * k, a.Y * k, a.Z * k); }
        public float Len { get { return (float)Math.Sqrt(X * X + Y * Y + Z * Z); } }
        public float Len2 { get { return X * X + Y * Y + Z * Z; } }
        public V3 Norm { get { float l = Len; return l > 1e-6f ? this * (1 / l) : new V3(0, 0, 0); } }
        public V3 Flat { get { return new V3(X, 0, Z); } }
        public static float Dot(V3 a, V3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }
        public static V3 Cross(V3 a, V3 b) { return new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); }
        public static V3 Lerp(V3 a, V3 b, float t) { return a + (b - a) * t; }

        // Yaw 0 looks along +z and grows to the right, pitch grows upwards. Radians.
        public static V3 Dir(float yaw, float pitch) { float c = (float)Math.Cos(pitch); return new V3((float)Math.Sin(yaw) * c, (float)Math.Sin(pitch), (float)Math.Cos(yaw) * c); }
        public static V3 Right(float yaw) { return new V3((float)Math.Cos(yaw), 0, -(float)Math.Sin(yaw)); }
        // Turns a point given as right, up, forward of somebody who looks to this yaw.
        public V3 Turn(float yaw) { float s = (float)Math.Sin(yaw), c = (float)Math.Cos(yaw); return new V3(X * c + Z * s, Y, Z * c - X * s); }
        public override string ToString() { return X.ToString("0.00") + " " + Y.ToString("0.00") + " " + Z.ToString("0.00"); }
    }

    public static class Num
    {
        public const float Pi = (float)Math.PI;
        public static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
        public static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        public static float Toward(float a, float b, float step) { return Math.Abs(b - a) <= step ? b : a + Math.Sign(b - a) * step; }
        public static float Wrap(float a) { while (a > Pi) a -= 2 * Pi; while (a < -Pi) a += 2 * Pi; return a; }
        public static float LerpAngle(float a, float b, float t) { return Wrap(a + Wrap(b - a) * t); }
        // For numbers that begin again at 1.
        public static float LerpTurn(float a, float b, float t) { float d = b - a; d -= (float)Math.Floor(d + 0.5f); a += d * t; return a - (float)Math.Floor(a); }
        // Two numbers from 0 to 1 that phone and server both work out for the same shot.
        public static uint Mix(uint a, uint b) { uint h = a * 2654435761u ^ (b + 0x9E3779B9u + (a << 6) + (a >> 2)); h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; return h ^ (h >> 16); }
        public static float Unit(uint h) { return (h & 0xFFFFFF) / 16777216f; }
    }

    // What a wall is made of: decides its picture, its sound and the dust of a bullet.
    public enum Stuff : byte { Concrete, Plaster, Brick, Metal, Container, Crate, Sandbag, Wood, Rock, Barrier, Tiles, Facade, Rust, Snow, Glass, Body }

    public struct Box
    {
        public float X0, Y0, Z0, X1, Y1, Z1;
        public Stuff Stuff;
        public byte Tone;           // colour of containers and the like
        public bool Hits(float x, float z, float r) { float dx = x < X0 ? X0 - x : x > X1 ? x - X1 : 0, dz = z < Z0 ? Z0 - z : z > Z1 ? z - Z1 : 0; return dx * dx + dz * dz < r * r; }
    }

    // A slope. Way: the direction that goes up. 0 = +z, 1 = +x, 2 = -z, 3 = -x.
    public struct Ramp
    {
        public float X0, Z0, X1, Z1, Y0, Y1;
        public byte Way;
        public Stuff Stuff;
        public bool Over(float x, float z) { return x >= X0 && x <= X1 && z >= Z0 && z <= Z1; }
        public float Height(float x, float z) { float t = Way == 0 ? (z - Z0) / (Z1 - Z0) : Way == 1 ? (x - X0) / (X1 - X0) : Way == 2 ? (Z1 - z) / (Z1 - Z0) : (X1 - x) / (X1 - X0); return Y0 + (Y1 - Y0) * Num.Clamp01(t); }
    }

    public struct RayHit { public float T; public V3 Normal; public Stuff Stuff; public bool Any; }

    // Everything solid on a map, with a grid so that only near boxes are looked at.
    public class World
    {
        public readonly MapDef Map;
        public readonly Box[] Boxes;
        public readonly Ramp[] Ramps;
        const float Cell = 4;
        readonly int nx, nz;
        readonly float x0, z0;
        readonly List<int>[] cells;
        int[] seen;
        int turn;

        public World(MapDef map)
        {
            Map = map;
            Boxes = map.Boxes;
            Ramps = map.Ramps;
            x0 = -map.HalfX - 2; z0 = -map.HalfZ - 2;
            nx = (int)Math.Ceiling((map.HalfX * 2 + 4) / Cell); nz = (int)Math.Ceiling((map.HalfZ * 2 + 4) / Cell);
            cells = new List<int>[nx * nz];
            seen = new int[Boxes.Length];
            for (int i = 0; i < cells.Length; i++) cells[i] = new List<int>();
            for (int i = 0; i < Boxes.Length; i++)
            {
                Box b = Boxes[i];
                for (int z = CellZ(b.Z0); z <= CellZ(b.Z1); z++) for (int x = CellX(b.X0); x <= CellX(b.X1); x++) cells[z * nx + x].Add(i);
            }
        }
        int CellX(float x) { return Math.Max(0, Math.Min(nx - 1, (int)((x - x0) / Cell))); }
        int CellZ(float z) { return Math.Max(0, Math.Min(nz - 1, (int)((z - z0) / Cell))); }

        // ---------------- bullets and looks ----------------

        public RayHit Ray(V3 from, V3 dir, float most)
        {
            var hit = new RayHit { T = most };
            // the ground
            if (dir.Y < -1e-5f) { float t = -from.Y / dir.Y; if (t >= 0 && t < hit.T) hit = new RayHit { T = t, Normal = new V3(0, 1, 0), Stuff = Map.Floor, Any = true }; }
            foreach (Ramp r in Ramps) Against(r, from, dir, ref hit);
            turn++;
            // walk through the grid
            int cx = CellX(from.X), cz = CellZ(from.Z), sx = dir.X > 0 ? 1 : -1, sz = dir.Z > 0 ? 1 : -1;
            float ax = Math.Abs(dir.X) < 1e-6f ? 1e9f : Math.Abs(Cell / dir.X), az = Math.Abs(dir.Z) < 1e-6f ? 1e9f : Math.Abs(Cell / dir.Z);
            float tx = Math.Abs(dir.X) < 1e-6f ? 1e9f : ((x0 + (cx + (sx > 0 ? 1 : 0)) * Cell) - from.X) / dir.X, tz = Math.Abs(dir.Z) < 1e-6f ? 1e9f : ((z0 + (cz + (sz > 0 ? 1 : 0)) * Cell) - from.Z) / dir.Z, at = 0;
            for (int guard = 0; guard < 200; guard++)
            {
                foreach (int i in cells[cz * nx + cx]) if (seen[i] != turn) { seen[i] = turn; Against(ref Boxes[i], from, dir, ref hit); }
                at = Math.Min(tx, tz);
                if (at > hit.T) break;
                if (tx < tz) { cx += sx; tx += ax; if (cx < 0 || cx >= nx) break; }
                else { cz += sz; tz += az; if (cz < 0 || cz >= nz) break; }
            }
            return hit;
        }

        static void Against(ref Box b, V3 o, V3 d, ref RayHit hit)
        {
            float t0 = 0, t1 = hit.T;
            int axis = -1;
            float sign = 0;
            if (!Slab(o.X, d.X, b.X0, b.X1, 0, ref t0, ref t1, ref axis, ref sign) || !Slab(o.Y, d.Y, b.Y0, b.Y1, 1, ref t0, ref t1, ref axis, ref sign) || !Slab(o.Z, d.Z, b.Z0, b.Z1, 2, ref t0, ref t1, ref axis, ref sign)) return;
            if (axis < 0) return;           // starts inside: let it out
            hit = new RayHit { T = t0, Any = true, Stuff = b.Stuff, Normal = new V3(axis == 0 ? sign : 0, axis == 1 ? sign : 0, axis == 2 ? sign : 0) };
        }

        static bool Slab(float o, float d, float a, float b, int me, ref float t0, ref float t1, ref int axis, ref float sign)
        {
            if (Math.Abs(d) < 1e-7f) return o > a && o < b;
            float ta = (a - o) / d, tb = (b - o) / d, s = -1;
            if (ta > tb) { float x = ta; ta = tb; tb = x; s = 1; }
            if (ta > t0) { t0 = ta; axis = me; sign = s; }
            if (tb < t1) t1 = tb;
            return t0 <= t1;
        }

        static void Against(Ramp r, V3 o, V3 d, ref RayHit hit)
        {
            // Cut the way into the part above the slope's rectangle, then meet the plane.
            float t0 = 0, t1 = hit.T, sign = 0; int axis = -1;
            if (!Slab(o.X, d.X, r.X0, r.X1, 0, ref t0, ref t1, ref axis, ref sign) || !Slab(o.Z, d.Z, r.Z0, r.Z1, 2, ref t0, ref t1, ref axis, ref sign)) return;
            V3 a = o + d * t0, b = o + d * t1;
            float ha = a.Y - r.Height(a.X, a.Z), hb = b.Y - r.Height(b.X, b.Z);
            if (ha <= 0) { if (axis >= 0 && a.Y > 0) hit = new RayHit { T = t0, Any = true, Stuff = r.Stuff, Normal = new V3(axis == 0 ? sign : 0, 0, axis == 2 ? sign : 0) }; return; }
            if (hb >= 0) return;
            float t = t0 + (t1 - t0) * ha / (ha - hb), k = (r.Y1 - r.Y0) / (r.Way % 2 == 0 ? r.Z1 - r.Z0 : r.X1 - r.X0);
            var n = r.Way == 0 ? new V3(0, 1, -k) : r.Way == 1 ? new V3(-k, 1, 0) : r.Way == 2 ? new V3(0, 1, k) : new V3(k, 1, 0);
            hit = new RayHit { T = t, Any = true, Stuff = r.Stuff, Normal = n.Norm };
        }

        public bool Clear(V3 a, V3 b) { V3 d = b - a; float l = d.Len; return l < 0.01f || !Ray(a, d * (1 / l), l - 0.02f).Any; }

        // ---------------- feet ----------------

        // The highest ground under a soldier that is not above this height.
        public float FloorAt(float x, float z, float top, float r = 0.2f)
        {
            float best = 0;
            foreach (Ramp p in Ramps) if (p.Over(x, z)) { float h = p.Height(x, z); if (h <= top + 0.25f && h > best) best = h; }
            int cx0 = CellX(x - r), cx1 = CellX(x + r), cz0 = CellZ(z - r), cz1 = CellZ(z + r);
            for (int cz = cz0; cz <= cz1; cz++) for (int cx = cx0; cx <= cx1; cx++)
                foreach (int i in cells[cz * nx + cx]) { if (Boxes[i].Y1 <= top && Boxes[i].Y1 > best && Boxes[i].Hits(x, z, r)) best = Boxes[i].Y1; }
            return best;
        }

        // The lowest ceiling above this height.
        public float RoofAt(float x, float z, float from, float r = 0.25f)
        {
            float best = 1000;
            int cx0 = CellX(x - r), cx1 = CellX(x + r), cz0 = CellZ(z - r), cz1 = CellZ(z + r);
            for (int cz = cz0; cz <= cz1; cz++) for (int cx = cx0; cx <= cx1; cx++)
                foreach (int i in cells[cz * nx + cx]) { if (Boxes[i].Y0 >= from && Boxes[i].Y0 < best && Boxes[i].Hits(x, z, r)) best = Boxes[i].Y0; }
            return best;
        }

        // Pushes a round body out of all walls between two heights.
        public void PushOut(ref float x, ref float z, float low, float high, float r)
        {
            for (int again = 0; again < 3; again++)
            {
                bool moved = false;
                int cx0 = CellX(x - r), cx1 = CellX(x + r), cz0 = CellZ(z - r), cz1 = CellZ(z + r);
                for (int cz = cz0; cz <= cz1; cz++) for (int cx = cx0; cx <= cx1; cx++)
                    foreach (int i in cells[cz * nx + cx])
                    {
                        Box b = Boxes[i];
                        if (b.Y1 <= low || b.Y0 >= high) continue;
                        float px = Num.Clamp(x, b.X0, b.X1), pz = Num.Clamp(z, b.Z0, b.Z1), dx = x - px, dz = z - pz, d2 = dx * dx + dz * dz;
                        if (d2 >= r * r - 1e-6f) continue;
                        if (d2 > 1e-8f) { float d = (float)Math.Sqrt(d2), k = (r - d) / d; x += dx * k; z += dz * k; }
                        else
                        {
                            float l = x - b.X0, rr = b.X1 - x, n = z - b.Z0, f = b.Z1 - z, m = Math.Min(Math.Min(l, rr), Math.Min(n, f));
                            if (m == l) x = b.X0 - r; else if (m == rr) x = b.X1 + r; else if (m == n) z = b.Z0 - r; else z = b.Z1 + r;
                        }
                        moved = true;
                    }
                foreach (Ramp p in Ramps)
                {
                    // The high side and the flanks of a slope are walls for whoever stands below.
                    if (x + r <= p.X0 || x - r >= p.X1 || z + r <= p.Z0 || z - r >= p.Z1) continue;
                    float cxp = Num.Clamp(x, p.X0, p.X1), czp = Num.Clamp(z, p.Z0, p.Z1);
                    if (p.Height(cxp, czp) <= low + 0.05f || p.Over(x, z)) continue;
                    float dx = x - cxp, dz = z - czp, d = (float)Math.Sqrt(dx * dx + dz * dz);
                    if (d < 1e-4f || d >= r) continue;
                    x += dx * (r - d) / d; z += dz * (r - d) / d; moved = true;
                }
                if (!moved) break;
            }
            x = Num.Clamp(x, -Map.HalfX + r, Map.HalfX - r);
            z = Num.Clamp(z, -Map.HalfZ + r, Map.HalfZ - r);
        }
    }
}
