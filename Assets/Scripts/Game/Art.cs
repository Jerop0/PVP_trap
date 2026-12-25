using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneTrap
{
    // Pictures painted by code: particles, ground marks, ground textures, buttons, frames and icons.
    public static class Art
    {
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        static Texture2D Paint(string name, int size, Func<float, float, Color> pixel, bool repeat = false, bool mips = true)
        {
            Texture2D t;
            if (textures.TryGetValue(name, out t) && t != null) return t;
            t = new Texture2D(size, size, TextureFormat.RGBA32, mips) { name = name, wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) px[y * size + x] = pixel((x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1);
            t.SetPixels32(px);
            t.Apply(true, true);
            return textures[name] = t;
        }

        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static Color White(float a) { return new Color(1, 1, 1, Mathf.Clamp01(a)); }
        static float Len(float x, float y) { return Mathf.Sqrt(x * x + y * y); }

        // ---------------- particles and ground marks ----------------

        public static Texture2D Soft { get { return Paint("soft", 64, (x, y) => { float a = Mathf.Clamp01(1 - Len(x, y)); return White(a * a); }); } }
        public static Texture2D Spark { get { return Paint("spark", 64, (x, y) => White(Mathf.Clamp01(1 - Len(x, y)) * (0.06f / (Mathf.Abs(x) + 0.05f) + 0.06f / (Mathf.Abs(y) + 0.05f)) * 0.7f)); } }
        public static Texture2D Smoke { get { return Paint("smoke", 64, (x, y) => { float n = Mathf.PerlinNoise(x * 2 + 9, y * 2 + 4); return White(Smooth(1, 0.1f, Len(x, y) + n * 0.5f - 0.1f) * 0.8f); }); } }
        public static Texture2D Flame { get { return Paint("flame", 64, (x, y) => { float w = (1 - y) * 0.42f + 0.05f, a = Smooth(w, w * 0.2f, Mathf.Abs(x + 0.12f * Mathf.Sin(y * 4))) * Smooth(-1, -0.55f, y); return White(a); }); } }
        // A line on the ground that fades towards its end.
        public static Texture2D Beam { get { return Paint("beam", 64, (x, y) => White(Smooth(1, 0.55f, Mathf.Abs(x)) * Mathf.Lerp(1, 0.25f, (y + 1) / 2) * Smooth(1, 0.94f, y))); } }
        // A flying bullet: bright head, thin tail.
        public static Texture2D Streak { get { return Paint("streak", 64, (x, y) => { float v = (y + 1) / 2, w = Mathf.Lerp(0.12f, 0.75f, v * v); return White(Smooth(w, w * 0.15f, Mathf.Abs(x)) * Smooth(0, 0.6f, v) * Smooth(1, 0.9f, v)); }); } }
        // The open side of a rune trap: everything except 80 degrees around "up", with arrows that point inwards.
        public static Texture2D Trap
        {
            get
            {
                return Paint("trap", 256, (x, y) =>
                {
                    float r = Len(x, y), a = Mathf.Abs(Mathf.Atan2(x, y)) * Mathf.Rad2Deg;
                    if (a < 80) return White(Smooth(0.035f, 0.01f, Mathf.Abs(r - 0.72f)) * 0.5f);
                    float ring = Smooth(0.05f, 0.02f, Mathf.Abs(r - 0.72f)), end = Smooth(0.03f, 0.01f, Mathf.Abs(a - 81) * Mathf.Deg2Rad * r) * (r > 0.6f && r < 0.9f ? 1 : 0);
                    float cell = Mathf.Abs(Mathf.Repeat((a - 80) / 33.4f, 1) - 0.5f) * 33.4f * Mathf.Deg2Rad * r, arrow = Mathf.Abs(r - 0.8f - cell * 0.9f) < 0.045f && cell < 0.11f ? 1 : 0;
                    return White(Mathf.Max(ring, Mathf.Max(end, arrow)));
                });
            }
        }
        public static Texture2D Shard { get { return Paint("shard", 32, (x, y) => White((1 - Mathf.Abs(x) * 2.2f - Mathf.Abs(y)) * 8)); } }
        public static Texture2D Leaf { get { return Paint("leaf", 32, (x, y) => White((0.55f * (1 - y * y) - Mathf.Abs(x)) * 8)); } }
        public static Texture2D RingTex { get { return Paint("ring", 128, (x, y) => { float r = Len(x, y); return White(Smooth(0.75f, 0.92f, r) * Smooth(1, 0.94f, r)); }); } }
        public static Texture2D Slash { get { return Paint("slash", 128, (x, y) => { float r = Len(x, y), a = Mathf.Atan2(x, y) / Mathf.PI; return White(Smooth(0.5f, 0.86f, r) * Smooth(1, 0.93f, r) * Smooth(-0.62f, 0.5f, a) * Smooth(0.62f, 0.56f, a)); }); } }
        public static Texture2D Scorch { get { return Paint("scorch", 128, (x, y) => { float a = Mathf.Atan2(y, x), r = Len(x, y) + 0.16f * Mathf.PerlinNoise(a * 3 + 10, 2) + 0.1f * Mathf.PerlinNoise(x * 6 + 5, y * 6 + 5); return White(Smooth(1.05f, 0.35f, r) * 0.9f); }); } }

        public static Texture2D Cracks
        {
            get
            {
                return Paint("cracks", 128, (x, y) =>
                {
                    float r = Len(x, y), a = Mathf.Atan2(y, x) / (Mathf.PI * 2) + 0.5f, best = 1;
                    for (int i = 0; i < 9; i++)
                    {
                        float line = (i + 0.5f * Mathf.PerlinNoise(i * 3.7f, 0.5f)) / 9 + 0.05f * Mathf.Sin(r * 9 + i * 2.1f);
                        float d = Mathf.Abs(Mathf.Repeat(a - line + 0.5f, 1) - 0.5f) * r * 6.28f;
                        best = Mathf.Min(best, d);
                    }
                    return White(Smooth(0.05f * (1.1f - r) + 0.008f, 0, best) * Smooth(1, 0.7f, r));
                });
            }
        }

        // A magic circle: rings, spokes and small signs around the edge.
        public static Texture2D Runes
        {
            get
            {
                return Paint("runes", 256, (x, y) =>
                {
                    float r = Len(x, y), a = Mathf.Atan2(y, x), v = 0;
                    v += Smooth(0.022f, 0.006f, Mathf.Abs(r - 0.95f)) + Smooth(0.016f, 0.004f, Mathf.Abs(r - 0.72f)) + Smooth(0.014f, 0.004f, Mathf.Abs(r - 0.36f));
                    float seg = Mathf.Repeat(a / (Mathf.PI * 2) * 12, 1) - 0.5f;
                    int cell = Mathf.FloorToInt(Mathf.Repeat(a / (Mathf.PI * 2) * 12, 12));
                    if (r > 0.76f && r < 0.91f)
                    {
                        float u = seg * 3.2f, w = (r - 0.835f) / 0.065f;
                        bool on = Mathf.Abs(u - (cell % 3 - 1) * 0.35f) < 0.1f || Mathf.Abs(w - (cell % 2 == 0 ? u : -u) * 1.3f) < 0.2f && Mathf.Abs(u) < 0.6f;
                        if (on) v += 0.9f;
                    }
                    // two triangles make a star inside
                    for (int k = 0; k < 2; k++)
                    {
                        float m = -1;
                        for (int i = 0; i < 3; i++) { float t = k * Mathf.PI / 3 + i * Mathf.PI * 2 / 3 + Mathf.PI / 6; m = Mathf.Max(m, x * Mathf.Cos(t) + y * Mathf.Sin(t)); }
                        v += Smooth(0.016f, 0.004f, Mathf.Abs(m - 0.36f));
                    }
                    return White(v);
                });
            }
        }

        static float Fbm(float x, float y) { return Mathf.PerlinNoise(x, y) * 0.55f + Mathf.PerlinNoise(x * 2.1f + 7, y * 2.1f + 3) * 0.3f + Mathf.PerlinNoise(x * 4.3f + 1, y * 4.3f + 9) * 0.15f; }

        // Repeats without a seam by blending the noise with its shifted copies.
        static float Tile(float x, float y, float f)
        {
            float u = (x + 1) / 2, v = (y + 1) / 2;
            return Mathf.Lerp(Mathf.Lerp(Fbm(u * f, v * f), Fbm((u - 1) * f + 50, v * f), Smooth(0.7f, 1, u)), Mathf.Lerp(Fbm(u * f, (v - 1) * f + 50), Fbm((u - 1) * f + 50, (v - 1) * f + 50), Smooth(0.7f, 1, u)), Smooth(0.7f, 1, v));
        }

        public static Texture2D Noise { get { return Paint("noise", 128, (x, y) => { float n = Mathf.Clamp01(Tile(x, y, 5) * 1.5f - 0.25f); return new Color(n, n, n, 1); }, true); } }

        // Ground of a region: 0 worn paving, 1 dark basalt with glowing seams, 2 snow, 3 mud and moss, 4 city paving
        public static Texture2D Ground(int kind)
        {
            return Paint("ground" + kind, 256, (x, y) =>
            {
                float n = Tile(x, y, 6), fine = Mathf.PerlinNoise(x * 40 + 60, y * 40 + 60);
                if (kind == 2) { float s = 0.5f + n * 0.2f + (fine - 0.5f) * 0.05f; return new Color(s * 0.8f, s * 0.93f, s * 1.08f, 1); }
                if (kind == 3) return Color.Lerp(new Color(0.27f, 0.23f, 0.17f), new Color(0.31f, 0.37f, 0.21f), Smooth(0.42f, 0.66f, n)) * (0.85f + fine * 0.3f);

                // Uneven slabs: every row is shifted, every slab has its own shade.
                float rows = kind == 1 ? 3 : 4, v = (y + 1) / 2 * rows;
                int row = Mathf.FloorToInt(v);
                float u = (x + 1) / 2 * rows + (row % 2) * 0.5f;
                int col = Mathf.FloorToInt(u) % (int)rows;
                float dx = Mathf.Min(Mathf.Repeat(u, 1), 1 - Mathf.Repeat(u, 1)), dy = Mathf.Min(Mathf.Repeat(v, 1), 1 - Mathf.Repeat(v, 1)), gap = Mathf.Min(dx, dy) + (fine - 0.5f) * 0.03f;
                float shade = 0.85f + 0.3f * Mathf.PerlinNoise(col * 5.3f + 0.4f, row * 7.1f + 0.2f) + (n - 0.5f) * 0.35f;
                if (kind == 1) return Color.Lerp(new Color(0.6f, 0.24f, 0.09f), new Color(0.31f, 0.27f, 0.28f) * shade, Smooth(0.006f, 0.032f, gap));
                Color stone = kind == 4 ? new Color(0.5f, 0.45f, 0.5f) : new Color(0.42f, 0.46f, 0.55f);
                Color c = stone * shade * Mathf.Lerp(0.5f, 1, Smooth(0.015f, 0.07f, gap)) * (1 + 0.14f * Smooth(0.1f, 0.06f, gap));
                if (kind == 0) c = Color.Lerp(c, new Color(0.25f, 0.36f, 0.28f), Smooth(0.6f, 0.75f, n) * 0.6f);      // moss
                c.a = 1;
                return c;
            }, true);
        }

        // The painted world map. Five lands in a wide valley between mountains and sea.
        public static readonly Vector2[] Lands = { new Vector2(0.13f, 0.40f), new Vector2(0.32f, 0.66f), new Vector2(0.52f, 0.34f), new Vector2(0.70f, 0.66f), new Vector2(0.88f, 0.42f) };
        static readonly Color[] LandColors = { new Color(0.27f, 0.34f, 0.44f), new Color(0.42f, 0.22f, 0.16f), new Color(0.66f, 0.76f, 0.86f), new Color(0.27f, 0.33f, 0.17f), new Color(0.42f, 0.34f, 0.44f) };
        public static Sprite Map
        {
            get
            {
                Sprite s;
                if (sprites.TryGetValue("map", out s) && s != null) return s;
                Texture2D t = Paint("map", 512, (x, y) =>
                {
                    float u = (x + 1) / 2, v = (y + 1) / 2, n = Fbm(u * 7 + 3, v * 4 + 5), fine = Fbm(u * 30, v * 16);
                    Color c = Color.black;
                    float sum = 0;
                    for (int i = 0; i < 5; i++)
                    {
                        float dx = (u - Lands[i].x) * 2.2f, dy = v - Lands[i].y, w = 1 / (0.003f + Mathf.Pow(dx * dx + dy * dy + (n - 0.5f) * 0.05f + 0.02f, 3));
                        c += LandColors[i] * w; sum += w;
                    }
                    c /= sum;
                    c *= 0.72f + fine * 0.55f;
                    float ridge = Mathf.Abs(Fbm(u * 12 + 20, v * 7 + 2) - 0.5f);
                    c = Color.Lerp(c * 1.35f, c, Smooth(0, 0.035f, ridge));
                    float coast = Mathf.Min(v - 0.1f, 0.93f - v) + (n - 0.5f) * 0.22f;
                    Color sea = Color.Lerp(new Color(0.07f, 0.13f, 0.22f), new Color(0.12f, 0.24f, 0.34f), fine);
                    c = Color.Lerp(sea, c, Smooth(0, 0.015f, coast));
                    c = Color.Lerp(new Color(0.75f, 0.72f, 0.6f), c, Smooth(0, 0.012f, Mathf.Abs(coast - 0.004f)));
                    c.a = 1;
                    return c;
                }, false, false);
                return sprites["map"] = Sprite.Create(t, new Rect(0, 0, 512, 512), new Vector2(0.5f, 0.5f));
            }
        }

        // ---------------- interface ----------------

        static Sprite Slice(string name, int size, float border, Func<float, float, Color> pixel)
        {
            Sprite s;
            if (sprites.TryGetValue(name, out s) && s != null) return s;
            Texture2D t = Paint("ui." + name, size, pixel, false, false);
            s = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, Vector4.one * border);
            return sprites[name] = s;
        }

        // Distance to a rectangle with cut corners; negative inside. Units: half of the picture.
        static float Cut(float x, float y, float half, float cut)
        {
            x = Mathf.Abs(x); y = Mathf.Abs(y);
            return Mathf.Max(Mathf.Max(x, y) - half, (x + y - (2 * half - cut)) * 0.7071f);
        }

        public static Sprite PanelSprite { get { return Slice("panel", 64, 20, (x, y) => { float d = Cut(x, y, 0.97f, 0.3f); Color c = Color.Lerp(new Color(0.93f, 0.95f, 1f), Color.white, (y + 1) / 2); c *= 0.94f; c.a = Smooth(0.02f, -0.02f, d); return c; }); } }
        // Only the border, with small corner studs.
        public static Sprite FrameSprite
        {
            get
            {
                return Slice("frame", 64, 20, (x, y) =>
                {
                    float d = Cut(x, y, 0.95f, 0.3f), line = Smooth(0.05f, 0.02f, Mathf.Abs(d + 0.03f)), thin = Smooth(0.03f, 0.01f, Mathf.Abs(d + 0.15f)) * 0.35f;
                    float stud = Smooth(0.09f, 0.05f, Mathf.Abs(Mathf.Abs(x) - 0.78f) + Mathf.Abs(Mathf.Abs(y) - 0.78f));
                    return White(Mathf.Max(line, Mathf.Max(thin, stud)));
                });
            }
        }
        public static Sprite ButtonSprite
        {
            get
            {
                return Slice("button", 64, 20, (x, y) =>
                {
                    float d = Cut(x, y, 0.95f, 0.34f), l = Mathf.Lerp(0.74f, 1.02f, Smooth(-0.9f, 0.5f, y));
                    if (d > -0.09f) l *= y > 0 ? 1.18f : 0.62f;
                    return new Color(Mathf.Clamp01(l), Mathf.Clamp01(l), Mathf.Clamp01(l), Smooth(0.02f, -0.02f, d));
                });
            }
        }
        public static Sprite Disc { get { return Slice("disc", 128, 0, (x, y) => White((1 - Len(x, y)) * 50)); } }
        public static Sprite Hoop { get { return Slice("hoop", 128, 0, (x, y) => { float r = Len(x, y); return White(Mathf.Min((1 - r) * 50, (r - 0.87f) * 50)); }); } }
        // A quarter of a ring at the top: shows where a hit came from.
        public static Sprite HurtArc { get { return Slice("arc", 256, 0, (x, y) => { float r = Len(x, y), a = Mathf.Abs(Mathf.Atan2(x, y)); return White(Smooth(0.8f, 0.9f, r) * Smooth(1, 0.94f, r) * Smooth(0.42f, 0.1f, a)); }); } }
        public static Sprite Glow { get { return Slice("glow", 64, 0, (x, y) => { float a = Mathf.Clamp01(1 - Len(x, y)); return White(a * a); }); } }
        public static Sprite Fade { get { return Slice("fade", 32, 0, (x, y) => White((y + 1) / 2)); } }
        public static Sprite BarSprite { get { return Slice("bar", 32, 10, (x, y) => { float d = Cut(x, y, 0.95f, 0.5f), l = 0.82f + 0.2f * Smooth(-0.2f, 0.6f, y); return new Color(l, l, l, Smooth(0.04f, -0.04f, d)); }); } }
        public static Sprite Star { get { return Icon("star"); } }

        // ---------------- icons ----------------
        // Every icon is a small drawing made of a few shapes. They stay sharp at any size a phone needs.

        static float Box(float x, float y, float w, float h) { return Mathf.Max(Mathf.Abs(x) - w, Mathf.Abs(y) - h); }
        static float Seg(float x, float y, float ax, float ay, float bx, float by, float r)
        {
            float px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay, t = Mathf.Clamp01((px * dx + py * dy) / (dx * dx + dy * dy));
            return Len(px - dx * t, py - dy * t) - r;
        }
        static float Arc(float x, float y, float radius, float r) { return Mathf.Abs(Len(x, y) - radius) - r; }
        static float Min(params float[] v) { return Mathf.Min(v); }
        static float Poly(float x, float y, params float[] p)      // convex shape, points clockwise
        {
            float d = -9;
            for (int i = 0; i < p.Length; i += 2)
            {
                int j = (i + 2) % p.Length;
                float ex = p[j] - p[i], ey = p[j + 1] - p[i + 1], l = Len(ex, ey);
                d = Mathf.Max(d, (-(x - p[i]) * ey + (y - p[i + 1]) * ex) / l);
            }
            return d;
        }
        static float Drop(float x, float y, float cx, float cy, float s)
        {
            x = (x - cx) / s; y = (y - cy) / s;
            float w = y > 0 ? 0.6f * (1 - Smooth(0, 1.3f, y)) : Mathf.Sqrt(Mathf.Max(0, 0.36f - y * y * 0.9f));
            return (Mathf.Abs(x) - w) * s + (y < -0.66f ? 0.2f : 0);
        }
        static float StarAt(float x, float y, float cx, float cy, float s, int n = 5, float inner = 0.45f)
        {
            x -= cx; y -= cy;
            float a = Mathf.Repeat(Mathf.Atan2(x, y) / (Mathf.PI * 2) * n, 1), t = Mathf.Abs(a - 0.5f) * 2;
            return Len(x, y) - s * Mathf.Lerp(inner, 1, t * t * 0.6f + t * 0.4f);
        }

        public static Sprite Icon(string name) { return Slice("i." + name, 96, 0, (x, y) => White(-Draw(name, x, y) * 45 + 0.5f)); }

        static float Draw(string n, float x, float y)
        {
            switch (n)
            {
                case "star": return StarAt(x, y, 0, -0.05f, 0.9f);
                case "gold": return Mathf.Min(Mathf.Max(Len(x, y) - 0.85f, 0.7f - Len(x, y)), StarAt(x, y, 0, 0, 0.5f, 4, 0.35f));
                case "runes": return Mathf.Max(Poly(x, y, 0, 0.9f, 0.6f, 0.2f, 0, -0.9f, -0.6f, 0.2f), -Seg(x, y, 0, 0.45f, 0, -0.5f, 0.06f), -Seg(x, y, -0.25f, 0.25f, 0.25f, -0.05f, 0.05f));
                case "iron": return Mathf.Min(Poly(x, y, -0.5f, 0.1f, 0.5f, 0.1f, 0.8f, -0.55f, -0.8f, -0.55f), Poly(x, y, -0.25f, 0.6f, 0.3f, 0.6f, 0.5f, 0.18f, -0.45f, 0.18f));
                case "dust": return Min(StarAt(x, y, -0.3f, 0.2f, 0.55f, 4, 0.25f), StarAt(x, y, 0.45f, 0.5f, 0.35f, 4, 0.25f), StarAt(x, y, 0.4f, -0.45f, 0.45f, 4, 0.25f));
                case "threads": return Min(Box(x, y - 0.65f, 0.55f, 0.12f), Box(x, y + 0.65f, 0.55f, 0.12f), Mathf.Max(Box(x, y, 0.35f, 0.5f), 0.05f - Mathf.Abs(Mathf.Repeat(y * 4 + x, 1) - 0.5f) * 0.4f));
                case "gear": { float a = Mathf.Atan2(y, x); return Mathf.Max(Len(x, y) - (Mathf.Repeat(a / (Mathf.PI * 2) * 8, 1) < 0.5f ? 0.88f : 0.66f), 0.3f - Len(x, y)); }
                case "bell": return Min(Mathf.Max(Len(x, y - 0.1f) - 0.52f, -y + 0.05f), Mathf.Max(Mathf.Abs(x) - 0.52f - Mathf.Max(0, -y - 0.1f) * 0.45f, Mathf.Abs(y + 0.2f) - 0.3f), Len(x, y + 0.65f) - 0.17f, Len(x, y - 0.7f) - 0.12f);
                case "world": return Min(Arc(x, y, 0.8f, 0.07f), Mathf.Max(Mathf.Abs(Len(x * 2.2f, y) - 0.8f) * 0.5f - 0.05f, Len(x, y) - 0.8f), Mathf.Max(Mathf.Abs(y) - 0.05f, Mathf.Abs(x) - 0.8f));
                case "arena": return Min(Seg(x, y, -0.65f, -0.65f, 0.65f, 0.7f, 0.08f), Seg(x, y, 0.65f, -0.65f, -0.65f, 0.7f, 0.08f), Seg(x, y, -0.7f, -0.25f, -0.25f, -0.7f, 0.07f), Seg(x, y, 0.7f, -0.25f, 0.25f, -0.7f, 0.07f));
                case "hero": return Mathf.Min(Len(x, y - 0.4f) - 0.36f, Mathf.Max(Len(x, y + 0.85f) - 0.78f, -y - 0.85f));
                case "rank": return Min(Box(x, y + 0.35f, 0.2f, 0.45f), Box(x + 0.5f, y + 0.5f, 0.2f, 0.3f), Box(x - 0.5f, y + 0.58f, 0.2f, 0.22f), StarAt(x, y, 0, 0.5f, 0.4f));
                case "shop": return Mathf.Min(Mathf.Max(Box(x, y + 0.25f, 0.62f + y * 0.1f, 0.5f), -StarAt(x, y, 0, -0.25f, 0.26f, 4, 0.4f)), Mathf.Max(Arc(x, y - 0.25f, 0.34f, 0.07f), -(y - 0.25f)));
                case "back": return Mathf.Min(Seg(x, y, -0.45f, 0, 0.3f, 0.6f, 0.12f), Seg(x, y, -0.45f, 0, 0.3f, -0.6f, 0.12f));
                case "next": return Draw("back", -x, y);
                case "lock": return Mathf.Min(Mathf.Max(Box(x, y + 0.3f, 0.55f, 0.42f), 0.12f - Len(x, y + 0.25f)), Mathf.Max(Arc(x, y - 0.12f, 0.36f, 0.09f), -(y - 0.05f)));
                case "check": return Mathf.Min(Seg(x, y, -0.55f, -0.05f, -0.15f, -0.5f, 0.13f), Seg(x, y, -0.15f, -0.5f, 0.6f, 0.5f, 0.13f));
                case "cross": return Mathf.Min(Seg(x, y, -0.5f, -0.5f, 0.5f, 0.5f, 0.13f), Seg(x, y, -0.5f, 0.5f, 0.5f, -0.5f, 0.13f));
                case "gift": return Min(Mathf.Max(Box(x, y + 0.3f, 0.6f, 0.45f), 0.08f - Mathf.Abs(x)), Mathf.Max(Box(x, y - 0.27f, 0.7f, 0.14f), 0.08f - Mathf.Abs(x)), Arc(x + 0.25f, y - 0.58f, 0.2f, 0.06f), Arc(x - 0.25f, y - 0.58f, 0.2f, 0.06f));
                case "skull": return Mathf.Min(Mathf.Max(Len(x, y - 0.15f) - 0.65f, 0.17f - Len(x - 0.26f, y - 0.1f), 0.17f - Len(x + 0.26f, y - 0.1f), 0.07f - Len(x, y + 0.2f)), Mathf.Max(Box(x, y + 0.6f, 0.34f, 0.2f), 0.035f - Mathf.Abs(Mathf.Repeat(x * 4 + 0.5f, 1) - 0.5f) / 4));
                case "flag": return Mathf.Min(Seg(x, y, -0.5f, -0.85f, -0.5f, 0.85f, 0.07f), Poly(x, y, -0.45f, 0.8f, 0.7f, 0.45f, -0.45f, 0.05f));
                case "reload": return Min(Mathf.Max(Arc(x, y, 0.6f, 0.09f), x > 0.05f && y > 0.1f ? 0.2f : -1), Poly(x, y, 0.02f, 0.95f, 0.5f, 0.6f, 0.02f, 0.25f));
                case "pointer": return Poly(x, y, -0.6f, 0.7f, 0.9f, 0, -0.6f, -0.7f);
                case "swap": return Min(Seg(x, y, -0.6f, 0.3f, 0.35f, 0.3f, 0.09f), Poly(x, y, 0.3f, 0.65f, 0.8f, 0.3f, 0.3f, -0.05f), Seg(x, y, 0.6f, -0.35f, -0.35f, -0.35f, 0.09f), Poly(x, y, -0.3f, 0f, -0.3f, -0.7f, -0.8f, -0.35f));
                case "bullet": return Mathf.Min(Mathf.Max(Box(x, y + 0.1f, 0.26f, 0.45f), 0.03f - Mathf.Abs(y + 0.35f)), Mathf.Max(Len(x * 1.25f, (y - 0.32f) * 0.62f) - 0.32f, 0.3f - y));
                case "health": return Mathf.Min(Box(x, y, 0.24f, 0.72f), Box(x, y, 0.72f, 0.24f));
                case "bot": return Mathf.Min(Mathf.Max(Box(x, y + 0.15f, 0.6f, 0.5f), 0.14f - Len(x - 0.27f, y + 0.05f), 0.14f - Len(x + 0.27f, y + 0.05f), -Box(x, y + 0.42f, 0.28f, 0.05f)), Mathf.Min(Seg(x, y, 0, 0.35f, 0, 0.65f, 0.05f), Len(x, y - 0.75f) - 0.13f));
                case "eye": return Mathf.Min(Mathf.Max(Mathf.Abs(Mathf.Max(Len(x, y + 0.55f) - 0.95f, Len(x, y - 0.55f) - 0.95f)) - 0.07f, -9), Mathf.Min(Len(x, y) - 0.2f, Seg(x, y, -0.6f, -0.65f, 0.6f, 0.65f, 0.07f)));
                case "people": return Mathf.Min(Draw("hero", (x + 0.35f) * 1.5f, y * 1.3f) / 1.5f, Draw("hero", (x - 0.42f) * 1.8f, (y + 0.1f) * 1.6f) / 1.8f);
                case "signal": return Min(Len(x, y + 0.6f) - 0.14f, Mathf.Max(Arc(x, y + 0.6f, 0.5f, 0.08f), Mathf.Abs(x) - (y + 0.6f)), Mathf.Max(Arc(x, y + 0.6f, 0.9f, 0.08f), Mathf.Abs(x) - (y + 0.6f)), Mathf.Max(Arc(x, y + 0.6f, 1.3f, 0.08f), Mathf.Abs(x) - (y + 0.6f)));
                case "pause": return Mathf.Min(Box(x - 0.3f, y, 0.14f, 0.55f), Box(x + 0.3f, y, 0.14f, 0.55f));
                case "crown": return Min(Poly(x, y, -0.75f, 0.5f, -0.3f, -0.3f, -0.6f, -0.35f), Poly(x, y, 0.75f, 0.5f, 0.6f, -0.35f, 0.3f, -0.3f), Poly(x, y, 0, 0.75f, 0.4f, -0.35f, -0.4f, -0.35f), Box(x, y + 0.5f, 0.62f, 0.14f));

                // equipment
                case "Weapon": return Min(Poly(x, y, 0.75f, 0.85f, 0.8f, 0.6f, -0.2f, -0.4f, -0.4f, -0.2f), Seg(x, y, -0.6f, -0.05f, -0.05f, -0.6f, 0.08f), Seg(x, y, -0.3f, -0.3f, -0.7f, -0.7f, 0.1f));
                case "Helmet": return Mathf.Max(Mathf.Min(Mathf.Max(Len(x, y) - 0.7f, -y), Box(x, y + 0.3f, 0.7f, 0.35f)), -Box(x, y + 0.12f, 0.45f, 0.1f), -Box(x, y + 0.45f, 0.08f, 0.3f));
                case "Armor": return Mathf.Max(Min(Poly(x, y, -0.45f, 0.7f, 0.45f, 0.7f, 0.4f, -0.75f, -0.4f, -0.75f), Len(x - 0.6f, y - 0.5f) - 0.27f, Len(x + 0.6f, y - 0.5f) - 0.27f), 0.24f - Len(x, y - 0.75f), 0.03f - Mathf.Abs(x));
                case "Boots": return Mathf.Min(Box(x + 0.15f, y - 0.2f, 0.27f, 0.6f), Mathf.Max(Box(x - 0.1f, y + 0.55f, 0.58f, 0.25f), Len(x + 0.2f, y + 0.9f) - 0.95f));
                case "Ring": return Mathf.Min(Arc(x, y + 0.2f, 0.5f, 0.1f), Poly(x, y, 0, 0.85f, 0.3f, 0.55f, 0, 0.2f, -0.3f, 0.55f));
                case "Amulet": return Mathf.Min(Mathf.Max(Arc(x, y - 0.35f, 0.55f, 0.06f), -(y - 0.15f)), Poly(x, y, 0, 0.15f, 0.35f, -0.25f, 0, -0.8f, -0.35f, -0.25f));
                case "Relic": return Draw("bell", x, y);

                // vocations
                case "Guardian": return Mathf.Max(Mathf.Min(Box(x, y - 0.25f, 0.62f, 0.55f), Poly(x, y, -0.62f, -0.28f, 0.62f, -0.28f, 0, -0.9f)), 0.05f - Mathf.Abs(x));
                case "Hunter": return Min(Mathf.Max(Arc(x + 0.45f, y, 0.85f, 0.07f), -(x - 0.05f)), Seg(x, y, 0.05f, 0.7f, 0.05f, -0.7f, 0.03f), Seg(x, y, -0.75f, 0, 0.8f, 0, 0.05f), Poly(x, y, 0.55f, 0.2f, 0.92f, 0, 0.55f, -0.2f));
                case "Flamecaller": return Mathf.Max(Drop(x, y, 0, -0.2f, 1), -Drop(x, y, 0, -0.42f, 0.5f));
                case "Shaman": return Min(Drop(x, y, 0, 0, 0.55f), Mathf.Max(Arc(x, y, 0.8f, 0.06f), -Mathf.Sin(Mathf.Atan2(y, x) * 3) * 0.3f));

                // spells
                case "Charge": return Min(Poly(x, y, 0.1f, 0.6f, 0.85f, 0, 0.1f, -0.6f), Seg(x, y, -0.8f, 0.3f, -0.05f, 0.3f, 0.07f), Seg(x, y, -0.6f, 0, 0, 0, 0.07f), Seg(x, y, -0.8f, -0.3f, -0.05f, -0.3f, 0.07f));
                case "Whirl": { float a = Mathf.Atan2(y, x), r = Len(x, y); return Mathf.Abs(Mathf.Repeat(a / (Mathf.PI * 2) * 3 + r * 1.1f, 1) - 0.5f) * r * 1.4f - 0.17f * (1.1f - r) + (r > 0.92f ? 1 : 0); }
                case "Shield Up": return Draw("Guardian", x, y);
                case "Shield Bash": return Min(Draw("Guardian", (x + 0.3f) * 1.45f, y * 1.45f), Seg(x, y, 0.4f, 0.4f, 0.8f, 0.65f, 0.07f), Seg(x, y, 0.45f, 0, 0.9f, 0, 0.07f), Seg(x, y, 0.4f, -0.4f, 0.8f, -0.65f, 0.07f));
                case "Iron Hook": return Min(Seg(x, y, -0.8f, 0.8f, 0.1f, -0.1f, 0.06f), Mathf.Max(Arc(x - 0.2f, y + 0.4f, 0.4f, 0.09f), -0.2f + (y + 0.4f - (x - 0.2f)) * -0.5f), Poly(x, y, 0.45f, 0.1f, 0.8f, -0.25f, 0.5f, -0.35f));
                case "Counterguard": return Min(Mathf.Max(Arc(x, y, 0.65f, 0.09f), -x * 0.8f - y * 0.2f), Poly(x, y, -0.2f, 0.95f, 0.25f, 0.68f, -0.2f, 0.4f), Draw("Guardian", (x + 0.1f) * 2.2f, y * 2.2f) / 2.2f);
                case "Citadel": return Min(Box(x, y + 0.35f, 0.6f, 0.4f), Box(x + 0.5f, y - 0.2f, 0.17f, 0.35f), Box(x - 0.5f, y - 0.2f, 0.17f, 0.35f), Box(x, y - 0.35f, 0.17f, 0.45f));
                case "Triple Shot": return Min(Arrow(x, y, 0), Arrow(x, y, 0.5f), Arrow(x, y, -0.5f));
                case "Roll": return Min(Mathf.Max(Arc(x, y, 0.6f, 0.1f), x - y > 0.35f ? 0.2f : -1), Poly(x, y, 0.35f, 0.15f, 0.95f, 0.15f, 0.62f, -0.35f), Len(x, y) - 0.2f);
                case "Dodge": return Min(Seg(x, y, -0.1f, 0.6f, 0.5f, 0, 0.1f), Seg(x, y, 0.5f, 0, -0.1f, -0.6f, 0.1f), Seg(x, y, -0.6f, 0.6f, 0, 0, 0.1f), Seg(x, y, 0, 0, -0.6f, -0.6f, 0.1f));
                case "Snare": { float a = Mathf.Repeat(Mathf.Atan2(y, x) / (Mathf.PI * 2) * 10, 1); return Mathf.Min(Arc(x, y, 0.75f, 0.07f), Mathf.Max(Mathf.Abs(Len(x, y) - 0.6f) - 0.16f, Mathf.Abs(a - 0.5f) * 0.5f - (Len(x, y) - 0.42f) * 0.6f)); }
                case "Piercing Arrow": return Min(Arrow(x, y, 0), Mathf.Max(Arc(x - 0.1f, y, 0.42f, 0.05f), 0.12f - Mathf.Abs(y)));
                case "Hunter's Mark": return Min(Arc(x, y, 0.6f, 0.07f), Len(x, y) - 0.14f, Mathf.Max(Box(x, y, 0.05f, 0.9f), 0.4f - Mathf.Abs(y)), Mathf.Max(Box(x, y, 0.9f, 0.05f), 0.4f - Mathf.Abs(x)));
                case "Arrow Volley": return Min(Arrow(-y + 0.05f, (x + 0.45f) * 1.5f, 0), Arrow(-y, x * 1.5f, 0), Arrow(-y + 0.05f, (x - 0.45f) * 1.5f, 0));
                case "Falcon Dive": return Min(Poly(x, y, 0, 0.35f, 0.18f, -0.2f, 0, -0.85f, -0.18f, -0.2f), Poly(x, y, 0.08f, 0.2f, 0.95f, 0.75f, 0.45f, -0.15f, 0.1f, -0.2f), Poly(x, y, -0.08f, 0.2f, -0.1f, -0.2f, -0.45f, -0.15f, -0.95f, 0.75f));
                case "Fireball": return Mathf.Min(Mathf.Max(Len(x - 0.25f, y + 0.25f) - 0.5f, 0.22f - Len(x - 0.3f, y + 0.3f)), Min(Poly(x, y, -0.9f, 0.9f, 0.3f, 0.25f, -0.2f, -0.2f), Poly(x, y, -0.35f, 0.95f, 0.65f, 0.05f, 0.1f, 0)));
                case "Meteor": return Min(Len(x - 0.05f, y + 0.1f) - 0.38f, Seg(x, y, 0.35f, 0.3f, 0.8f, 0.8f, 0.09f), Seg(x, y, 0.05f, 0.4f, 0.35f, 0.85f, 0.06f), Seg(x, y, 0.45f, 0, 0.85f, 0.35f, 0.06f), Mathf.Abs(Len(x * 0.55f, (y + 0.75f) * 2) - 0.42f) - 0.07f);
                case "Rune Wall": return Min(Box(x + 0.58f, y + 0.1f, 0.24f, 0.6f), Mathf.Max(Box(x, y - 0.05f, 0.26f, 0.8f), 0.09f - Mathf.Abs(Mathf.Abs(x) + Mathf.Abs(y) - 0.2f)), Box(x - 0.58f, y + 0.1f, 0.24f, 0.6f));
                case "Cinder Step": return Min(Drop(x, y, 0.45f, 0, 0.6f), Drop(x, y, -0.1f, -0.25f, 0.4f), Drop(x, y, -0.55f, -0.4f, 0.28f));
                case "Flame Fan": { float a = Mathf.Atan2(x, y + 0.85f), r = Len(x, y + 0.85f); return Mathf.Max(Mathf.Abs(a) - 0.62f, r - 1.55f - 0.12f * Mathf.Sin(a * 15), 0.35f - r, 0.05f - Mathf.Abs(Mathf.Repeat(r * 2.4f, 1) - 0.5f) * 0.3f); }
                case "Ember Seal": return Min(Arc(x, y, 0.8f, 0.06f), Drop(x, y, 0, -0.15f, 0.62f));
                case "Solar Collapse": return Mathf.Min(Len(x, y) - 0.36f, StarRays(x, y));
                case "Heal": return Mathf.Min(Box(x, y, 0.2f, 0.7f), Box(x, y, 0.7f, 0.2f));
                case "Frost Bolt": { float d = 9; for (int i = 0; i < 3; i++) { float t = i * Mathf.PI / 3, c = Mathf.Cos(t), s = Mathf.Sin(t), u = x * c + y * s, v = Mathf.Abs(-x * s + y * c); d = Min(d, Box(u, v, 0.85f, 0.055f), Mathf.Max(Mathf.Abs(v - (Mathf.Abs(u) - 0.42f)) - 0.07f, v - 0.28f, 0.4f - Mathf.Abs(u))); } return d; }
                case "Gust": return Min(Mathf.Max(Arc(x - 0.3f, y - 0.35f, 0.3f, 0.07f), -(x - 0.3f) + (y > 0.35f ? -1 : 0)), Seg(x, y, -0.8f, 0.05f, 0.3f, 0.05f, 0.07f), Seg(x, y, -0.6f, -0.25f, 0.75f, -0.25f, 0.07f), Seg(x, y, -0.8f, -0.55f, 0.35f, -0.55f, 0.07f));
                case "Spirit Totem": return Mathf.Max(Min(Box(x, y + 0.1f, 0.32f, 0.75f), Poly(x, y, 0.3f, 0.4f, 0.85f, 0.85f, 0.3f, 0.05f), Poly(x, y, -0.3f, 0.4f, -0.3f, 0.05f, -0.85f, 0.85f)), 0.09f - Len(Mathf.Abs(x) - 0.14f, y - 0.35f), -Box(x, y + 0.3f, 0.18f, 0.06f));
                case "Storm Thread": return Mathf.Min(Poly(x, y, 0.15f, 0.95f, 0.45f, 0.95f, 0.1f, 0.05f, -0.45f, 0.05f), Poly(x, y, 0.5f, 0.18f, -0.25f, -0.95f, -0.12f, 0.02f));
                case "Spirit Link": return Min(Arc(x + 0.38f, y, 0.33f, 0.09f), Arc(x - 0.38f, y, 0.33f, 0.09f), Seg(x, y, -0.25f, 0, 0.25f, 0, 0.07f));
                case "Ancestral Storm": return Min(Len(x + 0.35f, y - 0.35f) - 0.3f, Len(x - 0.05f, y - 0.5f) - 0.37f, Len(x - 0.45f, y - 0.32f) - 0.28f, Box(x, y - 0.2f, 0.6f, 0.15f), Poly(x, y, 0.02f, -0.05f, 0.3f, -0.05f, -0.05f, -0.9f));
                default: return Arc(x, y, 0.6f, 0.12f);
            }
        }

        static float Arrow(float x, float y, float slope)
        {
            y -= (x + 0.8f) * slope * 0.75f;
            return Min(Seg(x, y, -0.75f, 0, 0.6f, 0, 0.055f), Poly(x, y, 0.45f, 0.2f, 0.92f, 0, 0.45f, -0.2f));
        }

        static float StarRays(float x, float y)
        {
            float a = Mathf.Repeat(Mathf.Atan2(y, x) / (Mathf.PI * 2) * 8, 1), r = Len(x, y);
            return Mathf.Max(Mathf.Abs(a - 0.5f) * r * 0.75f - 0.09f * (1.4f - r), 0.48f - r, r - 0.92f);
        }
    }
}
