using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Everything that makes a map look lived in and stops nobody: windows, doors, awnings and beams on the houses, and what stands behind the walls.
    public partial class MapView
    {
        System.Random luck;
        float Any(float a, float b) { return a + (b - a) * (float)luck.NextDouble(); }
        int Any(int n) { return luck.Next(n); }
        static readonly Skin plain = new Skin("plates", 2), wood = new Skin("planks", 1.6f);
        Sheet Paint(uint c) { return Get("plaster", Look.Rgb(c)); }

        // A flat box on a wall: from (along, low) to (along, high), standing out by "deep".
        struct Wall { public Vector3 At, Along, Out; public float Length, Low, High; }
        void On(Sheet m, Wall w, float x0, float x1, float y0, float y1, float d0, float d1, Skin s)
        {
            Vector3 a = w.At + w.Along * x0 + w.Out * d0, b = w.At + w.Along * x1 + w.Out * d1;
            Slab(m, new Vector3(Mathf.Min(a.x, b.x), y0, Mathf.Min(a.z, b.z)), new Vector3(Mathf.Max(a.x, b.x), y1, Mathf.Max(a.z, b.z)), s, false);
        }

        static void Both(Sheet m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color low, Color high)
        {
            m.Quad(a, b, c, d, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, low, high); m.Quad(d, c, b, a, Vector2.right, Vector2.one, Vector2.up, Vector2.zero, low, high);
        }

        static void Tube(Sheet m, Vector3 a, Vector3 b, float r0, float r1, int sides = 7)
        {
            Vector3 d = (b - a).normalized, u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized, w = Vector3.Cross(d, u); float l = (b - a).magnitude;
            for (int i = 0; i < sides; i++)
            {
                float t0 = i * Mathf.PI * 2 / sides, t1 = (i + 1) * Mathf.PI * 2 / sides; Vector3 p = u * Mathf.Cos(t0) + w * Mathf.Sin(t0), q = u * Mathf.Cos(t1) + w * Mathf.Sin(t1);
                m.Quad(a + q * r0, b + q * r1, b + p * r1, a + p * r0, new Vector2(t1, 0), new Vector2(t1, l), new Vector2(t0, l), new Vector2(t0, 0), Lit, Lit);
            }
        }

        void Decorate(MapDef d)
        {
            luck = new System.Random(d.Id * 71 + 5);
            foreach (Box b in d.Boxes)
            {
                float w = b.X1 - b.X0, l = b.Z1 - b.Z0, h = b.Y1 - b.Y0;
                bool house = w > 2.9f && l > 2.9f && h > 2.5f && (b.Stuff == Stuff.Plaster || b.Stuff == Stuff.Brick || b.Stuff == Stuff.Concrete || b.Stuff == Stuff.Metal && d.Theme == Theme.Snow);
                if (house) House(b, d);
                if (d.Theme == Theme.City && b.Stuff == Stuff.Metal && b.Y0 < 0.1f && b.Y1 > 1.1f && b.Y1 < 2.8f && w + l > 5) Vehicle(b);
            }
            Horizon(d);
        }

        // ---------------- houses ----------------

        void House(Box b, MapDef d)
        {
            bool desert = d.Theme == Theme.Desert, city = d.Theme == Theme.City, snow = d.Theme == Theme.Snow; float roof = b.Y1;
            Wall[] walls =
            {
                new Wall { At = new Vector3(b.X0, 0, b.Z0), Along = Vector3.right, Out = Vector3.back, Length = b.X1 - b.X0 }, new Wall { At = new Vector3(b.X1, 0, b.Z1), Along = Vector3.left, Out = Vector3.forward, Length = b.X1 - b.X0 },
                new Wall { At = new Vector3(b.X0, 0, b.Z1), Along = Vector3.back, Out = Vector3.left, Length = b.Z1 - b.Z0 }, new Wall { At = new Vector3(b.X1, 0, b.Z0), Along = Vector3.forward, Out = Vector3.right, Length = b.Z1 - b.Z0 },
            };
            uint shutter = new[] { 0x3E6E7Eu, 0x4C6B4Au, 0x7A4A32u, 0x5E6672u }[Any(4)], cloth = new[] { 0xB5432Eu, 0x2F6A8Eu, 0xC58A2Au, 0x4C7F55u }[Any(4)];
            foreach (Wall w0 in walls)
            {
                Wall w = w0; w.Low = b.Y0; w.High = roof; int slots = Mathf.Max(0, Mathf.FloorToInt((w.Length - 0.7f) / 2.5f)); if (slots == 0) continue;
                float step = w.Length / slots; int door = b.Y0 < 0.1f && Any(3) > 0 ? Any(slots) : -1;
                for (int i = 0; i < slots; i++)
                {
                    float x = (i + 0.5f) * step; Vector3 mid = w.At + w.Along * x;
                    for (int floor = 0; floor < 3; floor++)
                    {
                        float y = b.Y0 + 1.15f + floor * 2.9f; if (y + 1.6f > roof) break;
                        // Nothing where another wall or a crate stands right in front.
                        Vector3 eye = mid + w.Out * 0.06f + Vector3.up * (y + 0.4f), far = mid + w.Out * 0.9f + Vector3.up * (y + 0.4f); if (!d.World.Clear(new V3(eye.x, eye.y, eye.z), new V3(far.x, far.y, far.z))) continue;
                        if (floor == 0 && i == door) Door(w, x, b.Y0, desert, city, cloth); else Window(w, x, y, desert, city, shutter);
                    }
                }
                // wooden beams under the roof
                if (desert) for (float x = 0.5f; x < w.Length - 0.3f; x += 0.95f) On(Get("planks", Look.Rgb(0x6E5740)), w, x, x + 0.13f, roof - 0.48f, roof - 0.35f, 0, 0.30f, wood);
                if (city) On(Get("concrete", Look.Rgb(0x8A8580)), w, 0, w.Length, b.Y0 + 0.02f, b.Y0 + 0.55f, 0, 0.05f, plain);
            }
            // things on the roof, not on roofs people can walk on
            if (roof < 3.1f) return;
            float cx = (b.X0 + b.X1) / 2, cz = (b.Z0 + b.Z1) / 2; Sheet metal = Get("plates", Look.Rgb(0x9AA3AB));
            if (desert) { Vector3 t = new Vector3(cx + Any(-1f, 1), roof, cz + Any(-1f, 1)); Tube(Get("plates", Look.Rgb(0xC9D0D4)), t + Vector3.up * 0.3f, t + Vector3.up * 1.5f, 0.55f, 0.55f, 12); Tube(Get("plates", Look.Rgb(0xB8C0C6)), t + Vector3.up * 1.5f, t + Vector3.up * 1.7f, 0.56f, 0.12f, 12); }
            else Slab(metal, new Vector3(cx - 0.7f, roof, cz - 0.5f), new Vector3(cx + 0.7f, roof + 0.8f, cz + 0.5f), plain, false);
            Vector3 a = new Vector3(b.X0 + 0.6f, roof, b.Z1 - 0.6f); Tube(metal, a, a + Vector3.up * 2.6f, 0.03f, 0.02f, 5); for (int i = 0; i < 3; i++) Tube(metal, a + new Vector3(-0.5f + i * 0.1f, 1.7f + i * 0.35f, 0), a + new Vector3(0.5f - i * 0.1f, 1.7f + i * 0.35f, 0), 0.015f, 0.015f, 4);
        }

        void Window(Wall w, float x, float y, bool desert, bool city, uint shutter)
        {
            float half = desert ? 0.42f : 0.55f, h = desert ? 1.0f : 1.25f; Sheet frame = desert ? Get("planks", Look.Rgb(0x8A6F50)) : Paint(city ? 0xD9D4CAu : 0xC4CCD2u), dark = Get("snow", Look.Rgb(Any(4) == 0 ? 0x4C6A7Eu : 0x232E37u));
            On(dark, w, x - half, x + half, y, y + h, 0, 0.012f, new Skin("snow", 5));
            On(frame, w, x - half - 0.07f, x - half, y - 0.07f, y + h + 0.07f, 0, 0.06f, wood); On(frame, w, x + half, x + half + 0.07f, y - 0.07f, y + h + 0.07f, 0, 0.06f, wood); On(frame, w, x - half, x + half, y + h, y + h + 0.07f, 0, 0.06f, wood); On(frame, w, x - half - 0.12f, x + half + 0.12f, y - 0.12f, y - 0.03f, 0, 0.14f, wood);
            On(frame, w, x - 0.02f, x + 0.02f, y, y + h, 0, 0.035f, wood); if (!desert) On(frame, w, x - half, x + half, y + h * 0.62f, y + h * 0.62f + 0.04f, 0, 0.035f, wood);
            if (!desert || Any(3) == 0) return;
            Sheet s = Get("planks", Look.Rgb(shutter)); On(s, w, x - half - 0.52f, x - half - 0.08f, y - 0.04f, y + h + 0.04f, 0, 0.05f, wood); On(s, w, x + half + 0.08f, x + half + 0.52f, y - 0.04f, y + h + 0.04f, 0, 0.05f, wood);
        }

        void Door(Wall w, float x, float y, bool desert, bool city, uint cloth)
        {
            Sheet leaf = Get("planks", Look.Rgb(desert ? 0x7C5B3Du : city ? 0x54606Bu : 0x6E7B84u)), frame = desert ? Get("planks", Look.Rgb(0x5C4732)) : Paint(0xBFB9AEu);
            On(leaf, w, x - 0.5f, x + 0.5f, y, y + 2.08f, 0, 0.03f, wood); On(frame, w, x - 0.6f, x - 0.5f, y, y + 2.18f, 0, 0.08f, wood); On(frame, w, x + 0.5f, x + 0.6f, y, y + 2.18f, 0, 0.08f, wood); On(frame, w, x - 0.6f, x + 0.6f, y + 2.08f, y + 2.2f, 0, 0.08f, wood);
            On(Get("plates", Look.Rgb(0xC9B26A)), w, x + 0.34f, x + 0.4f, y + 1.0f, y + 1.06f, 0.03f, 0.08f, plain);
            if (!desert && !city) return;
            // a striped cloth over the entrance, high enough to walk under
            for (int i = 0; i < 6; i++)
            {
                float a = x - 1.05f + i * 0.35f; Vector3 p = w.At + w.Along * a + w.Out * 0.03f, q = p + w.Along * 0.35f; Sheet m = Paint(i % 2 == 0 ? cloth : 0xE6DCC8u); Vector3 up = Vector3.up * (y + 2.85f), down = Vector3.up * (y + 2.45f) + w.Out * 1.05f;
                Both(m, p + down, p + up, q + up, q + down, Lit, Lit); Both(m, p + down - Vector3.up * 0.16f, p + down, q + down, q + down - Vector3.up * 0.16f, Lit, Lit);
            }
        }

        // A bus or a car out of the same box that stops the bullets: windows and wheels.
        void Vehicle(Box b)
        {
            bool along = b.Z1 - b.Z0 > b.X1 - b.X0; float len = along ? b.Z1 - b.Z0 : b.X1 - b.X0, top = b.Y1; bool bus = top > 1.8f; Sheet glass = Get("snow", Look.Rgb(0x232E37)), tyre = Get("asphalt", Look.Rgb(0x3A3A3C)), light = Paint(0xF2E6B8), hub = Get("plates", Look.Rgb(0xC4CACF)), strip = Paint(bus && len > 6 ? 0x26313Au : 0xD5D9DCu);
            Wall[] sides = along ? new[] { new Wall { At = new Vector3(b.X0, 0, b.Z1), Along = Vector3.back, Out = Vector3.left }, new Wall { At = new Vector3(b.X1, 0, b.Z0), Along = Vector3.forward, Out = Vector3.right } } : new[] { new Wall { At = new Vector3(b.X0, 0, b.Z0), Along = Vector3.right, Out = Vector3.back }, new Wall { At = new Vector3(b.X1, 0, b.Z1), Along = Vector3.left, Out = Vector3.forward } };
            // paint over the bare metal: one colour per vehicle, dark below the doors
            Sheet paint = Get("snow", Look.Rgb(new[] { 0xD9A02Bu, 0xE3E5E4u, 0x3F6C9Cu, 0x9A3029u, 0x5E7A54u }[bus && len > 6 ? 0 : 1 + Any(4)])), under = Get("asphalt", Look.Rgb(0x6A6A6C)); const float skin = 0.008f;
            foreach (Wall w in sides) { On(paint, w, 0, len, 0.32f, top, 0, skin, plain); On(under, w, 0, len, 0, 0.32f, 0, skin, plain); }
            float across = along ? b.X1 - b.X0 : b.Z1 - b.Z0; Slab(paint, new Vector3(b.X0, top, b.Z0), new Vector3(b.X1, top + skin, b.Z1), plain, false);
            foreach (Wall w in along ? new[] { new Wall { At = new Vector3(b.X0, 0, b.Z0), Along = Vector3.right, Out = Vector3.back }, new Wall { At = new Vector3(b.X1, 0, b.Z1), Along = Vector3.left, Out = Vector3.forward } } : new[] { new Wall { At = new Vector3(b.X0, 0, b.Z1), Along = Vector3.back, Out = Vector3.left }, new Wall { At = new Vector3(b.X1, 0, b.Z0), Along = Vector3.forward, Out = Vector3.right } }) { On(paint, w, 0, across, 0.32f, top, 0, skin, plain); On(under, w, 0, across, 0, 0.32f, 0, skin, plain); }
            foreach (Wall w in sides)
            {
                float g0 = bus ? 1.25f : top * 0.62f, g1 = bus ? 2.05f : top - 0.08f; for (float x = 0.35f; x + 0.9f < len; x += 1.05f) On(glass, w, x, x + 0.9f, g0, g1, 0, 0.02f, plain); On(strip, w, 0.02f, len - 0.02f, g0 - 0.22f, g0 - 0.10f, 0, 0.018f, plain);
                foreach (float x in new[] { len * 0.2f, len * 0.8f }) { Vector3 c = w.At + w.Along * x + Vector3.up * 0.36f; Tube(tyre, c - w.Out * 0.1f, c + w.Out * 0.03f, 0.38f, 0.38f, 12); for (int i = 0; i < 12; i++) { float t0 = i * Mathf.PI / 6, t1 = (i + 1) * Mathf.PI / 6; System.Func<float, float, Vector3> p = (t, r) => c + w.Out * 0.032f + (w.Along * Mathf.Cos(t) + Vector3.up * Mathf.Sin(t)) * r; tyre.Quad(p(t1, 0.18f), p(t1, 0.38f), p(t0, 0.38f), p(t0, 0.18f), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Lit, Lit); hub.Quad(p(t1, 0), p(t1, 0.18f), p(t0, 0.18f), p(t0, 0), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Dark, Lit); } }
            }
            Wall front = along ? new Wall { At = new Vector3(b.X0, 0, b.Z0), Along = Vector3.right, Out = Vector3.back } : new Wall { At = new Vector3(b.X0, 0, b.Z1), Along = Vector3.back, Out = Vector3.left }; float wide = along ? b.X1 - b.X0 : b.Z1 - b.Z0;
            On(glass, front, 0.12f, wide - 0.12f, bus ? 1.15f : top * 0.62f, bus ? 2.2f : top - 0.08f, 0, 0.015f, plain); On(light, front, 0.1f, 0.36f, 0.55f, 0.72f, 0, 0.03f, plain); On(light, front, wide - 0.36f, wide - 0.1f, 0.55f, 0.72f, 0, 0.03f, plain);
        }

        // ---------------- behind the walls ----------------

        void Horizon(MapDef d)
        {
            // walk once around the map and set something down every few metres
            float gap = d.Theme == Theme.Snow || d.Theme == Theme.Desert ? 6.5f : 13; Vector2[] corner = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
            for (int side = 0; side < 4; side++)
            {
                Vector2 a = Vector2.Scale(corner[side], new Vector2(d.HalfX, d.HalfZ)), b = Vector2.Scale(corner[(side + 1) % 4], new Vector2(d.HalfX, d.HalfZ)), way = (b - a).normalized, away = new Vector2(way.y, -way.x);
                for (float t = Any(0f, gap); t < (b - a).magnitude; t += gap * Any(0.7f, 1.3f))
                {
                    Vector2 g = a + way * t + away * Any(4f, d.Theme == Theme.Snow ? 16 : 11); var p = new Vector3(g.x, 0, g.y);
                    if (d.Theme == Theme.Desert) { if (Any(3) < 2) Palm(p); else Block(p, 0xE3CBA2, "plaster", Any(5f, 8), Any(5f, 8), Any(5.5f, 8.5f)); }
                    else if (d.Theme == Theme.Snow) Pine(p, Any(6f, 11));
                    else if (d.Theme == Theme.City) Block(p + new Vector3(away.x, 0, away.y) * 8, 0xD8CFC6, "facade", 11, 11, Any(11f, 24));
                    else if (d.Theme == Theme.Port) { if (Any(3) == 0) Crane(p + new Vector3(away.x, 0, away.y) * 9); else for (int i = 0; i < 2 + Any(3); i++) Slab(Get("container", Look.Rgb(tones[Any(tones.Length)])), p + new Vector3(-3, i * 2.6f, -1.2f), p + new Vector3(3, i * 2.6f + 2.55f, 1.2f), skins[Stuff.Container], false); }
                    else if (d.Theme == Theme.Factory) { if (Any(2) == 0) { Vector3 c = p + new Vector3(away.x, 0, away.y) * 12; float h = Any(20f, 32); Tube(Get("brick", Look.Rgb(0xB89A8A)), c, c + Vector3.up * h, 1.6f, 1.1f, 14); Tube(Get("plates", Look.Rgb(0xB5432E)), c + Vector3.up * (h - 2.5f), c + Vector3.up * (h - 1.2f), 1.2f, 1.17f, 14); } else Block(p + new Vector3(away.x, 0, away.y) * 9, 0x9AA3AB, "plates", 13, 10, Any(9f, 14)); }
                    else Pine(p + new Vector3(away.x, 0, away.y) * 4, Any(7f, 12));
                }
            }
            if (d.Theme != Theme.Factory) return;
            // steel beams under the open roof
            Sheet m = Get("plates", Look.Rgb(0x6F7A84)); for (float z = -d.HalfZ + 8; z < d.HalfZ; z += 12.8f) { Slab(m, new Vector3(-d.HalfX, 7, z - 0.18f), new Vector3(d.HalfX, 7.12f, z + 0.18f), plain, false); Slab(m, new Vector3(-d.HalfX, 7.5f, z - 0.18f), new Vector3(d.HalfX, 7.62f, z + 0.18f), plain, false); for (float x = -d.HalfX; x < d.HalfX - 1; x += 1.5f) Tube(m, new Vector3(x, 7.1f, z), new Vector3(x + 0.75f, 7.5f, z), 0.04f, 0.04f, 4); }
        }

        void Block(Vector3 p, uint tone, string texture, float w, float l, float h) { Slab(Get(texture, Look.Rgb(tone)), new Vector3(p.x - w / 2, 0, p.z - l / 2), new Vector3(p.x + w / 2, h, p.z + l / 2), new Skin(texture, texture == "facade" ? 9 : 3.6f), false); }

        void Palm(Vector3 p)
        {
            Sheet trunk = Get("planks", Look.Rgb(0x8A7458)), leaf = Get("grass", Look.Rgb(0xF2FFC4)); float h = Any(7f, 10), lean = Any(-0.9f, 0.9f), turn = Any(0f, 6.28f); Vector3 at = p, side = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * lean;
            for (int i = 1; i <= 5; i++) { float k = i / 5f; Vector3 n = p + Vector3.up * (h * k) + side * (k * k); Tube(trunk, at, n, 0.20f - 0.02f * i + 0.02f, 0.20f - 0.02f * i, 7); at = n; }
            for (int i = 0; i < 9; i++)
            {
                float a = turn + i * 0.7f, l = Any(2.4f, 3.2f), drop = Any(0.5f, 1.4f); Vector3 o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), s = Vector3.Cross(o, Vector3.up) * 0.30f, m1 = at + o * (l * 0.45f) + Vector3.up * 0.55f, m2 = at + o * l - Vector3.up * drop; Color deep = new Color(0.55f, 0.55f, 0.55f);
                leaf.Leaf(at - s * 0.3f, m1 - s, m1 + s, at + s * 0.3f, deep, Lit); leaf.Leaf(m1 - s, m2, m2, m1 + s, Lit, Lit);
            }
        }

        void Pine(Vector3 p, float h)
        {
            Tube(Get("planks", Look.Rgb(0x5E4C3C)), p, p + Vector3.up * h * 0.3f, 0.2f, 0.16f, 6); bool white = Def.Theme == Theme.Snow; Sheet green = Get("grass", Look.Rgb(white ? 0xC4E2D0u : 0xCFE8C0u)), snow = white ? Get("snow", Color.white) : null;
            for (int i = 0; i < 4; i++) { float y = h * (0.18f + i * 0.19f), r = h * (0.24f - i * 0.05f); Tube(green, p + Vector3.up * y, p + Vector3.up * (y + h * 0.29f), r, 0.02f, 9); if (snow != null) Tube(snow, p + Vector3.up * (y + h * 0.13f), p + Vector3.up * (y + h * 0.297f), r * 0.60f, 0.02f, 9); }
        }

        void Crane(Vector3 p)
        {
            Sheet m = Get("plates", Look.Rgb(Any(2) == 0 ? 0xD08A2Au : 0x3F6FA3u)); Vector3 along = Mathf.Abs(p.x) / Def.HalfX > Mathf.Abs(p.z) / Def.HalfZ ? Vector3.forward : Vector3.right, cross = Vector3.Cross(along, Vector3.up); const float h = 22;
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Tube(m, p + along * (a * 4) + cross * (b * 3), p + along * (a * 4) + cross * (b * 2.4f) + Vector3.up * h, 0.32f, 0.32f, 4);
            foreach (int a in new[] { -1, 1 }) { Tube(m, p + along * (a * 4) + Vector3.up * h - cross * 13, p + along * (a * 4) + Vector3.up * h + cross * 13, 0.42f, 0.42f, 4); Tube(m, p + along * (a * 4) + Vector3.up * (h + 6), p + along * (a * 4) + Vector3.up * h + cross * 12, 0.12f, 0.12f, 4); Tube(m, p + along * (a * 4) + Vector3.up * (h + 6), p + along * (a * 4) + Vector3.up * h - cross * 12, 0.12f, 0.12f, 4); Tube(m, p + along * (a * 4) + Vector3.up * h, p + along * (a * 4) + Vector3.up * (h + 6), 0.25f, 0.2f, 4); }
            for (int i = 0; i < 4; i++) Tube(m, p - along * 4 + Vector3.up * (5 + i * 5.6f), p + along * 4 + Vector3.up * (5 + i * 5.6f), 0.2f, 0.2f, 4);
        }
    }
}
