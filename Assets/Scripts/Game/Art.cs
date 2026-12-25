using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneTrap
{
    // Pictures painted by code (sparks, smoke, buttons, crosshairs) and the ones that come from files (icons, weapons, portraits).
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

        // The star of fire in front of a gun.
        public static Texture2D Muzzle { get { return Paint("muzzle", 128, (x, y) => { float r = Len(x, y), a = Mathf.Atan2(y, x), spike = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2.5f + 0.3f)), 6) * 0.75f + 0.25f; return White(Smooth(spike, spike * 0.1f, r) + Smooth(0.35f, 0, r)); }); } }
        public static Texture2D Hole { get { return Paint("hole", 64, (x, y) => { float a = Mathf.Atan2(y, x), r = Len(x, y), edge = 0.3f + 0.1f * Mathf.PerlinNoise(a * 2 + 9, 3); float dark = Smooth(edge, edge * 0.5f, r), dust = Smooth(0.95f, 0.3f, r + 0.25f * Mathf.PerlinNoise(a * 3 + 20, 7)) * 0.45f; float c = Mathf.Lerp(0.55f, 0.03f, dark); return new Color(c, c * 0.96f, c * 0.9f, Mathf.Clamp01(dark + dust)); }); } }
        public static Texture2D Splat { get { return Paint("splat", 128, (x, y) => { float a = Mathf.Atan2(y, x), r = Len(x, y) + 0.45f * Mathf.PerlinNoise(a * 2.2f + 30, 5) + 0.12f * Mathf.PerlinNoise(x * 9 + 40, y * 9 + 40); return White(Smooth(0.86f, 0.72f, r)); }); } }
        public static Texture2D Cloud { get { return Paint("cloud", 128, (x, y) => { float n = Fbm(x * 2.2f + 12, y * 3.2f + 7); return White(Smooth(0.42f, 0.75f, n) * Smooth(1, 0.35f, Len(x, y * 1.1f)) * 0.9f); }); } }
        // Spots for painted weapons.
        public static Texture2D Camo { get { return Paint("camo", 256, (x, y) => { float n = Mathf.Clamp01((Tile(x, y, 7) - 0.28f) * 2.1f), k = Mathf.Floor(n * 5) / 4; n = Mathf.Clamp01(Mathf.Lerp(n, k, 0.75f)); return new Color(n, n, n, 1); }, true); } }

        static float Fbm(float x, float y) { return Mathf.PerlinNoise(x, y) * 0.55f + Mathf.PerlinNoise(x * 2.1f + 7, y * 2.1f + 3) * 0.3f + Mathf.PerlinNoise(x * 4.3f + 1, y * 4.3f + 9) * 0.15f; }

        // Repeats without a seam by blending the noise with its shifted copies.
        static float Tile(float x, float y, float f)
        {
            float u = (x + 1) / 2, v = (y + 1) / 2;
            return Mathf.Lerp(Mathf.Lerp(Fbm(u * f, v * f), Fbm((u - 1) * f + 50, v * f), Smooth(0.7f, 1, u)), Mathf.Lerp(Fbm(u * f, (v - 1) * f + 50), Fbm((u - 1) * f + 50, (v - 1) * f + 50), Smooth(0.7f, 1, u)), Smooth(0.7f, 1, v));
        }

        public static Texture2D Noise { get { return Paint("noise", 128, (x, y) => { float n = Mathf.Clamp01(Tile(x, y, 5) * 1.5f - 0.25f); return new Color(n, n, n, 1); }, true); } }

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

        // Dark plate with one cut corner, like the lid of an ammunition box.
        static float Plate(float x, float y, float half, float cut) { float d = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) - half; return Mathf.Max(d, (x + y - (2 * half - cut)) * 0.7071f, (-x - y - (2 * half - cut)) * 0.7071f); }
        public static Sprite PanelSprite { get { return Slice("panel", 64, 20, (x, y) => { float d = Plate(x, y, 0.98f, 0.34f), l = 0.92f + 0.08f * (y + 1) / 2; return new Color(l, l, l, Smooth(0.02f, -0.02f, d)); }); } }
        public static Sprite FrameSprite { get { return Slice("frame", 64, 20, (x, y) => { float d = Plate(x, y, 0.98f, 0.34f); return White(Smooth(0.02f, -0.01f, d) * Smooth(-0.1f, -0.05f, d)); }); } }
        public static Sprite ButtonSprite { get { return Slice("button", 64, 20, (x, y) => { float d = Plate(x, y, 0.98f, 0.34f), l = Mathf.Lerp(0.78f, 1.02f, Smooth(-1, 0.6f, y)); if (d > -0.07f) l *= y > 0 ? 1.15f : 0.7f; l = Mathf.Clamp01(l); return new Color(l, l, l, Smooth(0.02f, -0.02f, d)); }); } }
        // One slanted piece of a health bar.
        public static Sprite Segment { get { return Slice("segment", 64, 0, (x, y) => { float k = x - y * 0.32f, d = Mathf.Max(Mathf.Abs(k) - 0.60f, Mathf.Abs(y) - 0.96f), l = 0.78f + 0.26f * Smooth(-0.6f, 0.7f, y); return new Color(l, l, l, Smooth(0.03f, -0.03f, d)); }); } }
        public static Sprite Slant { get { return Slice("slant", 128, 0, (x, y) => { float k = x - y * 0.12f; return White(Smooth(0.02f, -0.01f, Mathf.Max(Mathf.Abs(k) - 0.86f, Mathf.Abs(y) - 0.97f))); }); } }
        public static Sprite Square { get { return Slice("square", 8, 0, (x, y) => Color.white); } }
        public static Sprite Disc { get { return Slice("disc", 128, 0, (x, y) => White((1 - Len(x, y)) * 50)); } }
        public static Sprite Hoop { get { return Slice("hoop", 128, 0, (x, y) => { float r = Len(x, y); return White(Mathf.Min((1 - r) * 50, (r - 0.87f) * 50)); }); } }
        // A quarter of a ring at the top: shows where a hit came from.
        public static Sprite HurtArc { get { return Slice("arc", 256, 0, (x, y) => { float r = Len(x, y), a = Mathf.Abs(Mathf.Atan2(x, y)); return White(Smooth(0.8f, 0.9f, r) * Smooth(1, 0.94f, r) * Smooth(0.42f, 0.1f, a)); }); } }
        public static Sprite Glow { get { return Slice("glow", 64, 0, (x, y) => { float a = Mathf.Clamp01(1 - Len(x, y)); return White(a * a); }); } }
        public static Sprite Fade { get { return Slice("fade", 32, 0, (x, y) => White((y + 1) / 2)); } }
        public static Sprite FadeX { get { return Slice("fadex", 32, 0, (x, y) => White((x + 1) / 2)); } }
        public static Sprite BarSprite { get { return Slice("bar", 32, 10, (x, y) => { float d = Cut(x, y, 0.95f, 0.5f), l = 0.82f + 0.2f * Smooth(-0.2f, 0.6f, y); return new Color(l, l, l, Smooth(0.04f, -0.04f, d)); }); } }
        // Dark edges of the screen.
        public static Sprite Vignette { get { return Slice("vignette", 128, 0, (x, y) => White(Smooth(0.55f, 1.35f, Len(x * 1.05f, y * 1.05f)))); } }
        // What a sniper sees: a clear circle, black around it, thin lines with marks for the distance.
        public static Sprite ScopeLens
        {
            get
            {
                return Slice("lens", 512, 0, (x, y) =>
                {
                    float r = Len(x, y), ax = Mathf.Abs(x), ay = Mathf.Abs(y), black = Smooth(0.93f, 0.965f, r), soft = Smooth(0.72f, 0.95f, r) * 0.55f, m = Mathf.Min(ax, ay), l = Mathf.Max(ax, ay);
                    float thin = Smooth(0.0045f, 0.002f, m), thick = l > 0.42f ? Smooth(0.014f, 0.011f, m) : 0, mark = y < 0 && ax < 0.03f && Mathf.Abs(Mathf.Repeat(ay * 12, 1) - 0.5f) < 0.03f && ay < 0.42f ? 1 : 0;
                    return new Color(0, 0, 0, Mathf.Clamp01(Mathf.Max(Mathf.Max(black, soft), Mathf.Max(Mathf.Max(thin, thick), mark))));
                });
            }
        }
        // The plan of a map for the little picture in the corner.
        public static Sprite Plan(Core.MapDef d)
        {
            Sprite s; string key = "plan." + d.Id;
            if (sprites.TryGetValue(key, out s) && s != null) return s;
            int w = Mathf.RoundToInt(d.HalfX * 2 * 5), h = Mathf.RoundToInt(d.HalfZ * 2 * 5); var px = new Color32[w * h]; var ground = new Color32(96, 108, 118, 150);
            for (int i = 0; i < px.Length; i++) px[i] = ground;
            foreach (Core.Ramp r in d.Ramps) Rect(px, w, h, d, r.X0, r.Z0, r.X1, r.Z1, new Color32(140, 150, 158, 200));
            foreach (bool high in new[] { false, true })
                foreach (Core.Box b in d.Boxes) if (b.Y1 > 1.7f == high && b.Y0 < 1.6f) Rect(px, w, h, d, b.X0, b.Z0, b.X1, b.Z1, high ? new Color32(214, 222, 228, 235) : new Color32(156, 167, 176, 220));
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = key, wrapMode = TextureWrapMode.Clamp }; t.SetPixels32(px); t.Apply(false, true);
            return sprites[key] = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }
        static void Rect(Color32[] px, int w, int h, Core.MapDef d, float x0, float z0, float x1, float z1, Color32 c)
        {
            int a = Mathf.Clamp(Mathf.RoundToInt((x0 + d.HalfX) * 5), 0, w), b = Mathf.Clamp(Mathf.RoundToInt((x1 + d.HalfX) * 5), 0, w), e = Mathf.Clamp(Mathf.RoundToInt((z0 + d.HalfZ) * 5), 0, h), f = Mathf.Clamp(Mathf.RoundToInt((z1 + d.HalfZ) * 5), 0, h);
            for (int y = e; y < f; y++) for (int x = a; x < b; x++) px[y * w + x] = c;
        }

        // ---------------- pictures from files ----------------

        static Sprite File(string path)
        {
            Sprite s;
            if (sprites.TryGetValue(path, out s) && s != null) return s;
            Texture2D t = Look.Tex(path);
            return sprites[path] = t == null ? null : Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
        }
        public static Sprite Icon(string name) { return File("Icons/" + name); }
        public static Sprite Weapon(string key) { return File("Pictures/" + key); }
        public static Sprite Portrait(string key) { return File("Portraits/" + key); }
        public static Sprite Map(int id) { return File("Maps/" + id); }
        public static Sprite Item(int cosmetic) { return File("Items/" + cosmetic); }

        // ---------------- crosshairs ----------------

        // 12 to choose from. The four lines of the first ones move apart when the gun gets less exact.
        public const int Crosshairs = 12;
        public static Sprite Crosshair(int n)
        {
            return Slice("cross." + n, 128, 0, (x, y) =>
            {
                float r = Len(x, y), ax = Mathf.Abs(x), ay = Mathf.Abs(y), m = Mathf.Max(ax, ay), k = Mathf.Min(ax, ay), dot = r - 0.05f, d;
                switch (n)
                {
                    case 4: d = Mathf.Min(Mathf.Max(Mathf.Abs(r - 0.7f) - 0.035f, 0.28f - k), dot); break;
                    case 5: d = Mathf.Min(Mathf.Abs(r - 0.6f) - 0.03f, dot); break;
                    case 6: d = Mathf.Max(Mathf.Max(m - 0.75f, 0.68f - m), 0.45f - k); d = Mathf.Min(d, dot); break;
                    case 7: d = Mathf.Min(Mathf.Max(Mathf.Abs(ax - ay) * 0.7071f - 0.035f, Mathf.Max(m - 0.55f, 0.25f - m)), dot); break;
                    case 8: d = Mathf.Min(Mathf.Abs(ax + ay - 0.62f) * 0.7071f - 0.03f, dot); break;
                    case 9: d = Mathf.Min(Mathf.Abs(r - 0.72f) - 0.03f, Mathf.Max(k - 0.03f, Mathf.Max(m - 0.72f, 0.45f - m))); break;
                    case 10: d = Mathf.Min(Mathf.Max(Mathf.Abs(r - 0.62f) - 0.04f, 0.12f - ax), dot); break;
                    case 11: d = r - 0.1f; break;
                    default: d = dot; break;
                }
                return White(-d * 40 + 0.5f);
            });
        }
    }
}
