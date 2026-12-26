using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RuneTrap
{
    // Builds a map from its boxes: real materials, soft shadows in the corners, sky and light. What is drawn has exactly the size of what stops bullets.
    public partial class MapView
    {
        // Flat pieces with one material each.
        class Sheet
        {
            readonly List<Vector3> p = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector2> u = new List<Vector2>(); readonly List<Color> c = new List<Color>(); readonly List<int> t = new List<int>();
            public bool Any { get { return t.Count > 0; } }
            public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector2 ua, Vector2 ub, Vector2 ud, Vector2 ue, Color low, Color high)
            {
                int i = p.Count; Vector3 k = Vector3.Cross(b - a, d - a).normalized;
                p.Add(a); p.Add(b); p.Add(d); p.Add(e); u.Add(ua); u.Add(ub); u.Add(ud); u.Add(ue); c.Add(low); c.Add(high); c.Add(high); c.Add(low);
                for (int q = 0; q < 4; q++) n.Add(k);
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }
            // Leaves are lit from above on both sides, as real ones let the light through.
            public void Leaf(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color low, Color high)
            {
                int i = p.Count; p.Add(a); p.Add(b); p.Add(d); p.Add(e); u.Add(Vector2.zero); u.Add(Vector2.up); u.Add(Vector2.one); u.Add(Vector2.right); c.Add(low); c.Add(high); c.Add(high); c.Add(low);
                for (int q = 0; q < 4; q++) n.Add(Vector3.up);
                foreach (int q in new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }) t.Add(i + q);
            }
            public Mesh Make(string name)
            {
                var m = new Mesh { name = name, indexFormat = p.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(p); m.SetNormals(n); m.SetUVs(0, u); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
                return m;
            }
        }

        struct Skin { public string Texture; public float Size; public Color Tint; public bool Upright; public Skin(string t, float s, uint tint = 0xFFFFFF, bool upright = false) { Texture = t; Size = s; Tint = Look.Rgb(tint); Upright = upright; } }
        static readonly Dictionary<Stuff, Skin> skins = new Dictionary<Stuff, Skin>
        {
            { Stuff.Concrete, new Skin("concrete", 3.4f, 0xD0CEC8) }, { Stuff.Plaster, new Skin("plaster", 3.6f, 0xF0DDBE) }, { Stuff.Brick, new Skin("brick", 2.6f, 0xE8D2C4) }, { Stuff.Metal, new Skin("plates", 2.4f, 0xA9B4BD) }, { Stuff.Container, new Skin("container", 2.0f, 0xFFFFFF, true) },
            { Stuff.Crate, new Skin("planks", 1.1f, 0xB4B9AE) }, { Stuff.Sandbag, new Skin("sand", 1.6f, 0xD8C9A4) }, { Stuff.Wood, new Skin("planks", 2.2f, 0xAEB0A2) }, { Stuff.Rock, new Skin("slab", 2.6f, 0xB9BDC4) }, { Stuff.Barrier, new Skin("concrete", 2.2f, 0xE4E2DA) }, { Stuff.Tiles, new Skin("tiles", 2.4f, 0xDAD8D2) },
            { Stuff.Facade, new Skin("facade", 9, 0xE6E0DA) }, { Stuff.Rust, new Skin("rust", 1.2f, 0xC9B6A6) }, { Stuff.Snow, new Skin("snow", 4) }, { Stuff.Glass, new Skin("plates", 2) },
        };
        static readonly uint[] tones = { 0x8E979F, 0x3F6FA3, 0xB5432E, 0x4C7F55, 0xD18A2C, 0x3E7F8C, 0xC9C4B4, 0x8A3A34, 0x5C6470 };

        public MapDef Def { get; private set; }
        GameObject root;
        readonly Light sun, fill;
        readonly Dictionary<string, Sheet> sheets = new Dictionary<string, Sheet>();
        class PickView { public Transform At; public PickState State; public Transform Plate; }
        readonly List<PickView> picks = new List<PickView>();
        class PostView { public Material Ring, Beam, Flag; public Transform Cloth; }
        readonly List<PostView> posts = new List<PostView>();
        readonly List<GameObject> sites = new List<GameObject>();
        GameObject bomb;

        public MapView()
        {
            sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.86f;
            fill = new GameObject("Fill light").AddComponent<Light>(); fill.type = LightType.Directional; fill.shadows = LightShadows.None; fill.renderMode = LightRenderMode.ForceVertex;      // goes into the sky light; as a full light it would draw everything twice
            Object.DontDestroyOnLoad(sun.gameObject); Object.DontDestroyOnLoad(fill.gameObject);
        }

        Sheet Get(string texture, Color tint) { string k = texture + "|" + ColorUtility.ToHtmlStringRGB(tint); Sheet s; if (!sheets.TryGetValue(k, out s)) sheets[k] = s = new Sheet(); return s; }

        public void Build(MapDef def)
        {
            if (Def == def && root != null) { Calm(); return; }
            Clear();
            Def = def;
            root = new GameObject("Map " + def.Name);
            Floor(def);
            foreach (Box b in def.Boxes) Draw(b);
            foreach (Ramp r in def.Ramps) Draw(r);
            Decorate(def);
            foreach (KeyValuePair<string, Sheet> s in sheets)
            {
                string[] k = s.Key.Split('|'); Color c; ColorUtility.TryParseHtmlString("#" + k[1], out c);
                Texture2D t = Look.Tex("World/" + k[0]);
                Look.Mesh(k[0], s.Value.Make(k[0]), Look.Lit(c, t), root.transform);
            }
            sheets.Clear();
            Contact(def);
            Sky(def.Theme);
            Extras(def);
        }

        void Calm() { foreach (PickView p in picks) p.At.gameObject.SetActive(true); }

        public void Clear()
        {
            if (root != null) { foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null && f.name != "Decal" && f.name != "Model") Object.Destroy(f.sharedMesh); Look.Remove(root, true); }
            root = null; Def = null; picks.Clear(); posts.Clear(); sites.Clear(); bomb = null; sheets.Clear();
        }

        // ---------------- walls and things ----------------

        static readonly Color Dark = new Color(0.52f, 0.52f, 0.55f), Lit = Color.white;

        void Draw(Box b)
        {
            Skin s = skins[b.Stuff];
            Color tint = b.Stuff == Stuff.Container ? Look.Rgb(tones[b.Tone % tones.Length]) : s.Tint;
            if (Def.Theme == Theme.Desert && (b.Stuff == Stuff.Concrete || b.Stuff == Stuff.Tiles)) tint = Color.Lerp(tint, Look.Rgb(0xE8CFA2), 0.55f);
            if (Def.Theme == Theme.Snow && b.Stuff == Stuff.Rock) tint = Look.Rgb(0x8F9AA8);
            Sheet m = Get(s.Texture, tint);
            if (b.Stuff == Stuff.Sandbag) { Bags(b, m); return; }
            if (b.Stuff == Stuff.Rust && b.X1 - b.X0 < 1.3f && b.Z1 - b.Z0 < 1.3f) { Barrel(b, m); return; }
            if (b.Stuff == Stuff.Barrier) { Jersey(b, m); return; }
            Slab(m, new Vector3(b.X0, b.Y0, b.Z0), new Vector3(b.X1, b.Y1, b.Z1), s, b.Y0 < 0.02f);
            if (b.Stuff == Stuff.Crate) CrateFrame(b);
            else if (b.Stuff == Stuff.Container) ContainerFrame(b, tint);
            else if ((b.Stuff == Stuff.Plaster || b.Stuff == Stuff.Brick || b.Stuff == Stuff.Concrete) && b.Y1 > 2.2f && b.Y1 - b.Y0 > 0.6f)
                Slab(Get("concrete", Def.Theme == Theme.Desert ? Look.Rgb(0xC9AE84) : Look.Rgb(0x9A9C9E)), new Vector3(b.X0 - 0.05f, b.Y1 - 0.16f, b.Z0 - 0.05f), new Vector3(b.X1 + 0.05f, b.Y1 + 0.012f, b.Z1 + 0.05f), new Skin("concrete", 3), false);
            if (Def.Theme == Theme.Snow && b.Y1 > 0.8f && b.Stuff != Stuff.Snow) Slab(Get("snow", Color.white), new Vector3(b.X0 - 0.03f, b.Y1 - 0.02f, b.Z0 - 0.03f), new Vector3(b.X1 + 0.03f, b.Y1 + 0.07f, b.Z1 + 0.03f), new Skin("snow", 4), false);
        }

        // Six sides. The lowest half metre is darker, as if the ground kept the light away.
        void Slab(Sheet m, Vector3 a, Vector3 b, Skin s, bool ground)
        {
            float k = 1 / s.Size, mid = ground && b.y - a.y > 0.9f ? a.y + 0.55f : b.y;
            Color low = ground ? Dark : Color.Lerp(Dark, Lit, 0.6f);
            for (int part = 0; part < 2; part++)
            {
                float y0 = part == 0 ? a.y : mid, y1 = part == 0 ? mid : b.y;
                if (y1 - y0 < 1e-3f) continue;
                Color c0 = part == 0 ? low : Lit, c1 = Lit;
                Side(m, new Vector3(a.x, 0, a.z), new Vector3(b.x, 0, a.z), y0, y1, k, s.Upright, c0, c1); Side(m, new Vector3(b.x, 0, a.z), new Vector3(b.x, 0, b.z), y0, y1, k, s.Upright, c0, c1);
                Side(m, new Vector3(b.x, 0, b.z), new Vector3(a.x, 0, b.z), y0, y1, k, s.Upright, c0, c1); Side(m, new Vector3(a.x, 0, b.z), new Vector3(a.x, 0, a.z), y0, y1, k, s.Upright, c0, c1);
            }
            m.Quad(new Vector3(a.x, b.y, a.z), new Vector3(a.x, b.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(b.x, b.y, a.z), new Vector2(a.x, a.z) * k, new Vector2(a.x, b.z) * k, new Vector2(b.x, b.z) * k, new Vector2(b.x, a.z) * k, Lit, Lit);
            if (a.y > 0.05f) m.Quad(new Vector3(a.x, a.y, b.z), new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, a.z), new Vector3(b.x, a.y, b.z), new Vector2(a.x, b.z) * k, new Vector2(a.x, a.z) * k, new Vector2(b.x, a.z) * k, new Vector2(b.x, b.z) * k, Dark, Dark);
        }
        static void Side(Sheet m, Vector3 p, Vector3 q, float y0, float y1, float k, bool upright, Color low, Color high)
        {
            float u0 = (p.x + p.z) * k, u1 = u0 + (q - p).magnitude * k; Vector3 up0 = Vector3.up * y0, up1 = Vector3.up * y1;
            System.Func<float, float, Vector2> uv = (u, v) => upright ? new Vector2(v, u) : new Vector2(u, v);
            m.Quad(p + up0, p + up1, q + up1, q + up0, uv(u0, y0 * k), uv(u0, y1 * k), uv(u1, y1 * k), uv(u1, y0 * k), low, high);
        }

        void CrateFrame(Box b)
        {
            Sheet m = Get("planks", Look.Rgb(0x787466)); var s = new Skin("planks", 0.8f); float w = Mathf.Min(0.11f, (b.X1 - b.X0) * 0.12f), o = 0.012f;
            foreach (float y in new[] { b.Y0, b.Y1 - w }) { Slab(m, new Vector3(b.X0 - o, y, b.Z0 - o), new Vector3(b.X1 + o, y + w, b.Z0 + w), s, false); Slab(m, new Vector3(b.X0 - o, y, b.Z1 - w), new Vector3(b.X1 + o, y + w, b.Z1 + o), s, false); Slab(m, new Vector3(b.X0 - o, y, b.Z0 + w), new Vector3(b.X0 + w, y + w, b.Z1 - w), s, false); Slab(m, new Vector3(b.X1 - w, y, b.Z0 + w), new Vector3(b.X1 + o, y + w, b.Z1 - w), s, false); }
            foreach (float x in new[] { b.X0 - o, b.X1 - w }) foreach (float z in new[] { b.Z0 - o, b.Z1 - w }) Slab(m, new Vector3(x, b.Y0, z), new Vector3(x + w + o, b.Y1, z + w + o), s, false);
        }

        void ContainerFrame(Box b, Color tint)
        {
            Sheet m = Get("plates", Color.Lerp(tint, Color.black, 0.25f)); var s = new Skin("plates", 3); float w = 0.13f, o = 0.02f;
            foreach (float y in new[] { b.Y0, b.Y1 - w }) { Slab(m, new Vector3(b.X0 - o, y, b.Z0 - o), new Vector3(b.X1 + o, y + w, b.Z0 + w), s, false); Slab(m, new Vector3(b.X0 - o, y, b.Z1 - w), new Vector3(b.X1 + o, y + w, b.Z1 + o), s, false); Slab(m, new Vector3(b.X0 - o, y, b.Z0 + w), new Vector3(b.X0 + w, y + w, b.Z1 - w), s, false); Slab(m, new Vector3(b.X1 - w, y, b.Z0 + w), new Vector3(b.X1 + o, y + w, b.Z1 - w), s, false); }
            foreach (float x in new[] { b.X0 - o, b.X1 - w }) foreach (float z in new[] { b.Z0 - o, b.Z1 - w }) Slab(m, new Vector3(x, b.Y0, z), new Vector3(x + w + o, b.Y1, z + w + o), s, false);
            // the door with its four bars
            bool along = b.Z1 - b.Z0 > b.X1 - b.X0; Sheet g = Get("plates", Look.Rgb(0xB9BEC2));
            for (int i = 0; i < 4; i++)
            {
                float f = 0.22f + i * 0.187f;
                if (along) { float x = Mathf.Lerp(b.X0, b.X1, f); Slab(g, new Vector3(x, b.Y0 + 0.15f, b.Z0 - 0.045f), new Vector3(x + 0.045f, b.Y1 - 0.15f, b.Z0), s, false); }
                else { float z = Mathf.Lerp(b.Z0, b.Z1, f); Slab(g, new Vector3(b.X0 - 0.045f, b.Y0 + 0.15f, z), new Vector3(b.X0, b.Y1 - 0.15f, z + 0.045f), s, false); }
            }
        }

        void Bags(Box b, Sheet m)
        {
            bool along = b.Z1 - b.Z0 > b.X1 - b.X0; float len = along ? b.Z1 - b.Z0 : b.X1 - b.X0, tall = b.Y1 - b.Y0; int rows = Mathf.Max(1, Mathf.RoundToInt(tall / 0.24f)), n = Mathf.Max(1, Mathf.RoundToInt(len / 0.62f));
            Slab(Get("sand", Look.Rgb(0x5C5240)), new Vector3(b.X0 + 0.07f, b.Y0, b.Z0 + 0.07f), new Vector3(b.X1 - 0.07f, b.Y1 - 0.05f, b.Z1 - 0.07f), new Skin("sand", 1.6f), false);      // a dark core, so nothing shines through between the bags
            for (int r = 0; r < rows; r++)
                for (int i = 0; i <= n; i++)
                {
                    float w = len / n, f = (i + (r % 2 == 0 ? 0.5f : 0)) * w, a = Mathf.Max(0, f - w * 0.5f), e = Mathf.Min(len, f + w * 0.5f);
                    if (e - a < 0.05f) continue;
                    float y0 = b.Y0 + r * tall / rows, y1 = y0 + tall / rows;
                    Pillow(m, along ? new Vector3(b.X0, y0, b.Z0 + a) : new Vector3(b.X0 + a, y0, b.Z0), along ? new Vector3(b.X1, y1, b.Z0 + e) : new Vector3(b.X0 + e, y1, b.Z1), 0.82f + 0.18f * Mathf.PerlinNoise(i * 3.7f + r, r * 2.3f));
                }
        }
        // A bag: a box with sunken edges.
        static void Pillow(Sheet m, Vector3 a, Vector3 b, float shade)
        {
            float g = 0.06f; Vector3 c = (a + b) / 2, h = (b - a) / 2; Color hi = new Color(shade, shade, shade), lo = hi * 0.55f; lo.a = 1;
            System.Func<float, float, float, Vector3> p = (x, y, z) => c + new Vector3(x * h.x, y * h.y, z * h.z);
            foreach (int s in new[] { -1, 1 })
            {
                // long and short sides bulge outwards, top and bottom too
                Vector3 n1 = p(-1 + g, -0.6f, s), n2 = p(-1 + g, 0.6f, s), n3 = p(1 - g, 0.6f, s), n4 = p(1 - g, -0.6f, s); if (s > 0) { Vector3 t = n1; n1 = n4; n4 = t; t = n2; n2 = n3; n3 = t; }
                m.Quad(n1, n2, n3, n4, new Vector2(0, 0), new Vector2(0, 0.3f), new Vector2(0.4f, 0.3f), new Vector2(0.4f, 0), lo, hi);
                Vector3 e1 = p(s, -0.6f, 1 - g), e2 = p(s, 0.6f, 1 - g), e3 = p(s, 0.6f, -1 + g), e4 = p(s, -0.6f, -1 + g); if (s > 0) { Vector3 t = e1; e1 = e4; e4 = t; t = e2; e2 = e3; e3 = t; }
                m.Quad(e1, e2, e3, e4, new Vector2(0.4f, 0), new Vector2(0.4f, 0.3f), new Vector2(0.6f, 0.3f), new Vector2(0.6f, 0), lo, hi);
            }
            m.Quad(p(-1 + g, 1, -0.72f), p(-1 + g, 1, 0.72f), p(1 - g, 1, 0.72f), p(1 - g, 1, -0.72f), new Vector2(0, 0), new Vector2(0, 0.3f), new Vector2(0.4f, 0.3f), new Vector2(0.4f, 0), hi, hi);
            m.Quad(p(-1 + g, 0.6f, -1), p(-1 + g, 1, -0.72f), p(1 - g, 1, -0.72f), p(1 - g, 0.6f, -1), new Vector2(0, 0), new Vector2(0, 0.1f), new Vector2(0.4f, 0.1f), new Vector2(0.4f, 0), hi, hi);
            m.Quad(p(1 - g, 0.6f, 1), p(1 - g, 1, 0.72f), p(-1 + g, 1, 0.72f), p(-1 + g, 0.6f, 1), new Vector2(0, 0), new Vector2(0, 0.1f), new Vector2(0.4f, 0.1f), new Vector2(0.4f, 0), hi, hi);
        }

        void Barrel(Box b, Sheet m)
        {
            float r = (b.X1 - b.X0) / 2, cx = (b.X0 + b.X1) / 2, cz = (b.Z0 + b.Z1) / 2; const int n = 14; Sheet rim = Get("plates", Look.Rgb(0x6F6259));
            System.Func<int, float, float, Vector3> p = (i, y, k) => new Vector3(cx + Mathf.Cos(i * Mathf.PI * 2 / n) * r * k, y, cz + Mathf.Sin(i * Mathf.PI * 2 / n) * r * k);
            for (int i = 0; i < n; i++)
            {
                float u0 = i / (float)n * 2.6f, u1 = (i + 1) / (float)n * 2.6f;
                m.Quad(p(i + 1, b.Y0, 0.97f), p(i + 1, b.Y1, 0.97f), p(i, b.Y1, 0.97f), p(i, b.Y0, 0.97f), new Vector2(u1, 0), new Vector2(u1, 1), new Vector2(u0, 1), new Vector2(u0, 0), Dark, Lit);
                foreach (float y in new[] { b.Y0 + 0.02f, (b.Y0 + b.Y1) / 2 - 0.2f, (b.Y0 + b.Y1) / 2 + 0.2f, b.Y1 - 0.05f }) rim.Quad(p(i + 1, y, 1), p(i + 1, y + 0.05f, 1), p(i, y + 0.05f, 1), p(i, y, 1), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Lit, Lit);
                rim.Quad(new Vector3(cx, b.Y1 - 0.02f, cz), p(i + 1, b.Y1 - 0.02f, 0.97f), p(i, b.Y1 - 0.02f, 0.97f), new Vector3(cx, b.Y1 - 0.02f, cz), Vector2.zero, Vector2.up, Vector2.one, Vector2.zero, Lit, Lit);
            }
        }

        // A concrete barrier: wide foot, narrow top, warning stripes.
        void Jersey(Box b, Sheet m)
        {
            bool along = b.Z1 - b.Z0 > b.X1 - b.X0; float h = b.Y1 - b.Y0, len = along ? b.Z1 - b.Z0 : b.X1 - b.X0, half = (along ? b.X1 - b.X0 : b.Z1 - b.Z0) / 2; Vector3 c = new Vector3((b.X0 + b.X1) / 2, b.Y0, (b.Z0 + b.Z1) / 2), ax = along ? Vector3.forward : Vector3.right, sd = along ? Vector3.right : Vector3.back;
            float[] w = { 1, 1, 0.62f, 0.5f }, y = { 0, 0.12f, 0.42f, 1 }; Sheet stripe = Get("plates", Look.Rgb(0xE2A21E));
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 p0 = c - ax * (len / 2 * s) + sd * (s * -half * w[i]) + Vector3.up * (y[i] * h), p1 = c - ax * (len / 2 * s) + sd * (s * -half * w[i + 1]) + Vector3.up * (y[i + 1] * h), q0 = p0 + ax * (len * s), q1 = p1 + ax * (len * s);
                    m.Quad(p0, p1, q1, q0, new Vector2(0, y[i] * 0.5f), new Vector2(0, y[i + 1] * 0.5f), new Vector2(len * 0.45f, y[i + 1] * 0.5f), new Vector2(len * 0.45f, y[i] * 0.5f), i == 0 ? Dark : Lit, Lit);
                    if (i == 2) for (int k = 0; k < 3; k++) { float f = 0.12f + k * 0.31f; Vector3 o = sd * (s * -0.006f); Vector3 a = Vector3.Lerp(p0, q0, f) + (p1 - p0) * 0.55f + o, e = Vector3.Lerp(p0, q0, f + 0.14f) + (p1 - p0) * 0.55f + o; stripe.Quad(a, a + (p1 - p0) * 0.22f + ax * (0.1f * s), e + (p1 - p0) * 0.22f + ax * (0.1f * s), e, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Lit, Lit); }
                }
                Vector3 end = c + ax * (len / 2 * s);
                for (int i = 0; i < 3; i++) { Vector3 l0 = end + sd * (half * w[i] * s) + Vector3.up * (y[i] * h), l1 = end + sd * (half * w[i + 1] * s) + Vector3.up * (y[i + 1] * h), r0 = end - sd * (half * w[i] * s) + Vector3.up * (y[i] * h), r1 = end - sd * (half * w[i + 1] * s) + Vector3.up * (y[i + 1] * h); if (along) { m.Quad(l0, l1, r1, r0, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Dark, Lit); } else m.Quad(l0, l1, r1, r0, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Dark, Lit); }
            }
            Vector3 t0 = c + Vector3.up * h - ax * (len / 2) - sd * (half * 0.5f), t1 = t0 + sd * half;
            m.Quad(t0, t0 + ax * len, t1 + ax * len, t1, Vector2.zero, new Vector2(0, len * 0.45f), new Vector2(0.2f, len * 0.45f), new Vector2(0.2f, 0), Lit, Lit); m.Quad(t1, t1 + ax * len, t0 + ax * len, t0, Vector2.zero, new Vector2(0, len * 0.45f), new Vector2(0.2f, len * 0.45f), new Vector2(0.2f, 0), Lit, Lit);
        }

        void Draw(Ramp r)
        {
            Skin s = skins[r.Stuff]; Sheet m = Get(s.Texture, Def.Theme == Theme.Desert ? Look.Rgb(0xE8CFA2) : s.Tint); float k = 1 / s.Size;
            System.Func<float, float, Vector3> top = (x, z) => new Vector3(x, r.Height(x, z), z); System.Func<float, float, Vector2> uv = (x, z) => new Vector2(x, z) * k;
            m.Quad(top(r.X0, r.Z0), top(r.X0, r.Z1), top(r.X1, r.Z1), top(r.X1, r.Z0), uv(r.X0, r.Z0), uv(r.X0, r.Z1), uv(r.X1, r.Z1), uv(r.X1, r.Z0), Lit, Lit);
            Vector2[] ring = { new Vector2(r.X0, r.Z0), new Vector2(r.X1, r.Z0), new Vector2(r.X1, r.Z1), new Vector2(r.X0, r.Z1) };
            for (int i = 0; i < 4; i++) { Vector2 a = ring[i], b = ring[(i + 1) % 4]; float u = (a - b).magnitude * k; m.Quad(new Vector3(a.x, 0, a.y), top(a.x, a.y), top(b.x, b.y), new Vector3(b.x, 0, b.y), Vector2.zero, new Vector2(0, top(a.x, a.y).y * k), new Vector2(u, top(b.x, b.y).y * k), new Vector2(u, 0), Dark, Lit); }
        }

        // ---------------- ground, shadows at the walls, sky ----------------

        void Floor(MapDef d)
        {
            string tex = d.Theme == Theme.Desert ? "sand" : d.Theme == Theme.Port ? "asphalt" : d.Theme == Theme.Snow ? "snow" : d.Theme == Theme.City ? (d.HalfX < 20 ? "slab" : "asphalt") : d.Theme == Theme.Range ? "gravel" : "concrete";
            Color c = d.Theme == Theme.Desert ? Look.Rgb(0xF0DDB8) : d.Theme == Theme.Factory ? Look.Rgb(0xA8A6A2) : d.Theme == Theme.Range ? Look.Rgb(0xC9C2B2) : d.Theme == Theme.City && d.HalfX < 20 ? Look.Rgb(0xB9B4AA) : d.Theme == Theme.Snow ? Look.Rgb(0xE6EDF5) : Look.Rgb(0xD8D6D2);
            Sheet m = Get(tex, c); float k = 1 / 4.4f, far = 46; const float step = 7;
            for (float x = -d.HalfX - far; x < d.HalfX + far; x += step)
                for (float z = -d.HalfZ - far; z < d.HalfZ + far; z += step)
                {
                    float shade = 0.9f + 0.16f * Mathf.PerlinNoise(x * 0.09f + 50, z * 0.09f + 50); var l = new Color(shade, shade, shade);
                    m.Quad(new Vector3(x, 0, z), new Vector3(x, 0, z + step), new Vector3(x + step, 0, z + step), new Vector3(x + step, 0, z), new Vector2(x, z) * k, new Vector2(x, z + step) * k, new Vector2(x + step, z + step) * k, new Vector2(x + step, z) * k, l, l);
                }
            if (d.Theme == Theme.Desert || d.Theme == Theme.City && d.HalfX > 20)
            {
                // a paved way through the middle
                Sheet p = Get("paving", d.Theme == Theme.Desert ? Look.Rgb(0xE2C9A0) : Look.Rgb(0xB5B2AE)); float w = 6.5f;
                for (float z = -d.HalfZ; z < d.HalfZ; z += step) { float e = Mathf.Min(d.HalfZ, z + step); p.Quad(new Vector3(-w, 0.008f, z), new Vector3(-w, 0.008f, e), new Vector3(w, 0.008f, e), new Vector3(w, 0.008f, z), new Vector2(-w, z) / 3, new Vector2(-w, e) / 3, new Vector2(w, e) / 3, new Vector2(w, z) / 3, Lit, Lit); }
            }
        }

        // Dark edges where things stand on the ground: they no longer seem to float.
        void Contact(MapDef d)
        {
            var m = new Sheet(); Color dark = new Color(0, 0, 0, 0.42f), none = new Color(0, 0, 0, 0); const float w = 0.6f, y = 0.014f;
            foreach (Box b in d.Boxes)
            {
                if (b.Y0 > 0.05f || b.Y1 < 0.3f) continue;
                Vector3[] i = { new Vector3(b.X0, y, b.Z0), new Vector3(b.X0, y, b.Z1), new Vector3(b.X1, y, b.Z1), new Vector3(b.X1, y, b.Z0) }, o = { i[0] + new Vector3(-w, 0, -w), i[1] + new Vector3(-w, 0, w), i[2] + new Vector3(w, 0, w), i[3] + new Vector3(w, 0, -w) };
                for (int k = 0; k < 4; k++) { int n = (k + 1) % 4; m.Quad(i[k], o[k], o[n], i[n], Vector2.zero, Vector2.up, Vector2.one, Vector2.right, dark, none); }
            }
            GameObject g = Look.Mesh("Shade", m.Make("Shade"), Look.Clear(Color.white, null), root.transform);
            g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        void Sky(Theme t)
        {
            uint top = t == Theme.Desert ? 0x4F8FCBu : t == Theme.Port ? 0x3F6E9Cu : t == Theme.Factory ? 0x55636Fu : t == Theme.Snow ? 0x7FA3C4u : t == Theme.City ? 0x4B6A92u : 0x4E8CC8u, low = t == Theme.Desert ? 0xE9D7B4u : t == Theme.Port ? 0xF0C79Bu : t == Theme.Factory ? 0xA9AEB0u : t == Theme.Snow ? 0xDFE8F0u : t == Theme.City ? 0xE8B98Fu : 0xD5DEE4u;
            Color a = Look.Rgb(top), b = Look.Rgb(low);
            var m = new Sheet(); const int n = 24; const float far = 150; float[] e = { -0.08f, 0.03f, 0.12f, 0.3f, 0.7f, 1.5f };
            System.Func<int, float, Vector3> p = (i, el) => new Vector3(Mathf.Cos(i * Mathf.PI * 2 / n) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(i * Mathf.PI * 2 / n) * Mathf.Cos(el)) * far;
            for (int r = 0; r + 1 < e.Length; r++) for (int i = 0; i < n; i++) m.Quad(p(i, e[r]), p(i, e[r + 1]), p(i + 1, e[r + 1]), p(i + 1, e[r]), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Color.Lerp(b, a, Mathf.Pow(Mathf.Clamp01(e[r]) / 1.2f, 0.62f)), Color.Lerp(b, a, Mathf.Pow(Mathf.Clamp01(e[r + 1]) / 1.2f, 0.62f)));
            GameObject dome = Look.Mesh("Sky", m.Make("Sky"), Look.Sky(Color.white), root.transform);
            var clouds = new Sheet(); var rng = new System.Random((int)t + 3);
            for (int i = 0; i < 14; i++)
            {
                float az = (float)rng.NextDouble() * Mathf.PI * 2, el = 0.13f + (float)rng.NextDouble() * 0.5f, w = 26 + (float)rng.NextDouble() * 34; Vector3 c = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el)) * (far * 0.95f), side = Vector3.Cross(Vector3.up, c).normalized * w, up = Vector3.up * (w * 0.32f); var k = new Color(1, 1, 1, 0.75f);
                clouds.Quad(c - side - up, c - side + up, c + side + up, c + side - up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, k, k);
            }
            GameObject cl = Look.Mesh("Clouds", clouds.Make("Clouds"), Look.Sky(t == Theme.City || t == Theme.Port ? Look.Rgb(0xFFE6CC) : Color.white, Art.Cloud), root.transform);
            foreach (GameObject g in new[] { dome, cl }) { g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; g.GetComponent<MeshRenderer>().receiveShadows = false; }
            sky = dome.transform; cloud = cl.transform;

            bool warm = t == Theme.Desert || t == Theme.City || t == Theme.Port;
            sun.color = warm ? Look.Rgb(0xFFE3BC) : t == Theme.Snow ? Look.Rgb(0xFFF3E2) : Look.Rgb(0xFFF1DC); sun.intensity = t == Theme.Factory ? 1.05f : 1.42f;
            sun.transform.rotation = Quaternion.Euler(t == Theme.City || t == Theme.Port ? 38 : 48, -38, 0);
            fill.color = Color.Lerp(a, Color.white, 0.3f); fill.intensity = 0.26f; fill.transform.rotation = Quaternion.Euler(25, 142, 0);
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = Color.Lerp(a, Color.white, 0.35f) * 0.66f; RenderSettings.ambientEquatorColor = Color.Lerp(b, Color.white, 0.2f) * 0.46f; RenderSettings.ambientGroundColor = (t == Theme.Snow ? Look.Rgb(0x9AA6B4) : Look.Rgb(0x6A5D4B)) * 0.42f;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = b; RenderSettings.fogStartDistance = t == Theme.Snow ? 30 : 45; RenderSettings.fogEndDistance = t == Theme.Snow ? 120 : 190;
            if (Camera.main != null) Camera.main.backgroundColor = b;
        }
        Transform sky, cloud;

        // ---------------- boosts, places, bomb sites ----------------

        static readonly string[] pickModel = { "medkit", "armour", "ammobox", "", "" }, pickIcon = { "", "", "", "damage", "speed" };
        static readonly uint[] pickColor = { 0x57D27F, 0x4CB4FF, 0xE8C14A, 0xFF5648, 0xFF9D2E };

        void Extras(MapDef d)
        {
            foreach (Pick p in d.Picks)
            {
                Color c = Look.Rgb(pickColor[(int)p.Kind]);
                Vector3 at = new Vector3(p.Pos.X, p.Pos.Y, p.Pos.Z);
                GameObject plate = Look.Decal("Decal", Look.Glow(new Color(c.r, c.g, c.b, 0.55f), Art.RingTex), root.transform); plate.transform.localPosition = at + Vector3.up * 0.03f; plate.transform.localScale = Vector3.one * 0.62f;
                Transform t;
                if (pickModel[(int)p.Kind] != "") { ModelFile.Gun g = ModelFile.OfGun(pickModel[(int)p.Kind]); t = Look.Mesh("Model", g.Near[0], Look.Paint(g.Skin, null, false), root.transform).transform; t.localScale = Vector3.one * (p.Kind == Boost.Armour ? 1.25f : 1.5f); }
                else
                {
                    t = new GameObject("Sign").transform; t.SetParent(root.transform, false);
                    foreach (float turn in new[] { 0f, 180f }) { GameObject q = Look.Decal("Decal", Look.Glow(new Color(c.r * 1.3f, c.g * 1.3f, c.b * 1.3f, 1), Look.Tex("Icons/" + pickIcon[(int)p.Kind])), t); q.transform.localRotation = Quaternion.Euler(0, turn, 0) * Quaternion.Euler(-90, 0, 0); q.transform.localScale = Vector3.one * 0.3f; }
                }
                t.localPosition = at + Vector3.up * 0.75f;
                picks.Add(new PickView { At = t, Plate = plate.transform });
            }
        }

        public void ShowPicks(Fight f)
        {
            for (int i = 0; i < picks.Count && i < f.Picks.Count; i++)
            {
                bool on = f.Picks[i].Back <= 0; PickView p = picks[i];
                if (p.At.gameObject.activeSelf != on) p.At.gameObject.SetActive(on);
                if (on) { p.At.localRotation = Quaternion.Euler(0, Time.time * 60 + i * 40, 0); p.At.localPosition = new Vector3(f.Picks[i].Pos.X, f.Picks[i].Pos.Y + 0.75f + Mathf.Sin(Time.time * 2.2f + i) * 0.06f, f.Picks[i].Pos.Z); }
            }
        }

        public static Color Side(int team, int own) { return team < 0 ? Look.Rgb(0xE6E1D3) : team == own ? Look.Rgb(0x4CB4FF) : Look.Rgb(0xFF5648); }

        public void ShowMatch(MatchInfo m, int own)
        {
            while (posts.Count < m.Posts.Count)
            {
                Post p = m.Posts[posts.Count]; Vector3 at = new Vector3(p.Pos.X, p.Pos.Y, p.Pos.Z);
                var v = new PostView { Ring = Look.Telegraph(Color.white), Beam = Look.Glow(Color.white, Art.Beam), Flag = Look.Lit(Color.white) }; v.Ring.SetFloat("_Shape", 5); v.Ring.SetFloat("_Stripes", 0);
                GameObject g = Look.Decal("Decal", v.Ring, root.transform); g.transform.localPosition = at + Vector3.up * 0.04f; g.transform.localScale = Vector3.one * p.Radius;
                var pole = new MeshBuilder { Color = new Color(0.75f, 0.77f, 0.8f) }; pole.Tube(Vector3.zero, 4.4f, 0.045f, 0.035f, 8); Mesh pm = new Mesh(); Look.Mesh("Pole", pole.Build("Pole"), Look.Lit(Color.white), root.transform).transform.localPosition = at; Object.Destroy(pm);
                var cloth = new MeshBuilder(); cloth.Quad(new Vector3(0, 0, 0), new Vector3(0, 0.8f, 0), new Vector3(1.25f, 0.8f, 0), new Vector3(1.25f, 0, 0)); cloth.Quad(new Vector3(1.25f, 0, 0), new Vector3(1.25f, 0.8f, 0), new Vector3(0, 0.8f, 0), new Vector3(0, 0, 0));
                v.Cloth = Look.Mesh("Flag", cloth.Build("Flag"), v.Flag, root.transform).transform; v.Cloth.localPosition = at + Vector3.up * 3.5f;
                posts.Add(v);
            }
            for (int i = 0; i < posts.Count && i < m.Posts.Count; i++)
            {
                Post p = m.Posts[i]; PostView v = posts[i]; Color now = p.Fought ? Color.Lerp(Side(0, 0), Side(1, 0), Mathf.PingPong(Time.time * 3, 1)) : Side(p.Owner, own), way = Mathf.Abs(p.Value) < 0.02f ? now : Side(p.Value > 0 ? 0 : 1, own);
                v.Ring.color = new Color(way.r, way.g, way.b, 0.85f); v.Ring.SetFloat("_Fill", Mathf.Abs(p.Value)); v.Flag.color = now;
                v.Cloth.localPosition = new Vector3(p.Pos.X, p.Pos.Y + Mathf.Lerp(1.2f, 3.5f, Mathf.Abs(p.Value)), p.Pos.Z); v.Cloth.localRotation = Quaternion.Euler(0, 30 + Mathf.Sin(Time.time * 1.3f) * 14, 0);
            }
            if (m.Mode.Rule != Rule.Bomb) return;
            if (sites.Count == 0)
                for (int i = 0; i < Def.Sites.Length; i++)
                {
                    GameObject g = Look.Decal("Decal", Look.Clear(new Color(1, 0.62f, 0.18f, 0.7f), Art.RingTex), root.transform); g.transform.localPosition = new Vector3(Def.Sites[i].X, Def.Sites[i].Y + 0.03f, Def.Sites[i].Z); g.transform.localScale = Vector3.one * 3.4f; sites.Add(g);
                }
            if (m.Planted && bomb == null) { ModelFile.Gun g = ModelFile.OfGun("bomb"); bomb = Look.Mesh("Model", g.Near[0], Look.Paint(g.Skin, null, false), root.transform); bomb.transform.localScale = Vector3.one * 1.5f; }
            if (bomb != null) { bomb.SetActive(m.Planted); bomb.transform.localPosition = new Vector3(m.BombPos.X, m.BombPos.Y + 0.06f, m.BombPos.Z); }
        }

        public void Draw(Vector3 eye)
        {
            if (sky == null) return;
            sky.position = new Vector3(eye.x, 0, eye.z); cloud.position = sky.position; cloud.rotation = Quaternion.Euler(0, Time.time * 0.25f, 0);
        }
    }
}
