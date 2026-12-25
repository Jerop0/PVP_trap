using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using Kind = RuneTrap.Particles.Kind;

namespace RuneTrap
{
    // Team maps: walls, low cover, water, tall grass, bases, places to hold and health.
    public partial class ArenaView
    {
        class PostView { public Transform Top; public Material Ring, Body, Beam; public int Owner = -2; }
        class Style { public Color Wall, Cap, Trim, Low, LowTop, Grass, GrassTip, Dark, Hot; }

        static readonly Dictionary<Region, Style> styles = new Dictionary<Region, Style>
        {
            { Region.Court, new Style { Wall = new Color(0.46f, 0.51f, 0.63f), Cap = new Color(0.66f, 0.71f, 0.82f), Trim = new Color(0.45f, 0.78f, 1f, 0), Low = new Color(0.5f, 0.36f, 0.22f), LowTop = new Color(0.68f, 0.5f, 0.3f), Grass = new Color(0.2f, 0.42f, 0.22f), GrassTip = new Color(0.5f, 0.78f, 0.36f), Dark = new Color(0.04f, 0.13f, 0.24f, 0.95f), Hot = new Color(0.35f, 0.7f, 0.95f) } },
            { Region.Crypt, new Style { Wall = new Color(0.36f, 0.42f, 0.54f), Cap = new Color(0.55f, 0.62f, 0.74f), Trim = new Color(0.35f, 0.85f, 1f, 0), Low = new Color(0.4f, 0.42f, 0.5f), LowTop = new Color(0.6f, 0.64f, 0.72f), Grass = new Color(0.14f, 0.32f, 0.32f), GrassTip = new Color(0.4f, 0.72f, 0.66f), Dark = new Color(0.03f, 0.1f, 0.16f, 0.95f), Hot = new Color(0.2f, 0.75f, 0.85f) } },
            { Region.Ember, new Style { Wall = new Color(0.42f, 0.36f, 0.38f), Cap = new Color(0.66f, 0.58f, 0.56f), Trim = new Color(1f, 0.5f, 0.14f, 0), Low = new Color(0.46f, 0.3f, 0.2f), LowTop = new Color(0.7f, 0.48f, 0.3f), Grass = new Color(0.36f, 0.24f, 0.12f), GrassTip = new Color(0.86f, 0.62f, 0.28f), Dark = new Color(0.4f, 0.05f, 0.01f, 1), Hot = new Color(1f, 0.7f, 0.15f) } },
            { Region.Frost, new Style { Wall = new Color(0.4f, 0.5f, 0.66f), Cap = new Color(0.66f, 0.76f, 0.88f), Trim = new Color(0.6f, 0.92f, 1f, 0), Low = new Color(0.24f, 0.5f, 0.68f), LowTop = new Color(0.38f, 0.68f, 0.84f), Grass = new Color(0.3f, 0.46f, 0.56f), GrassTip = new Color(0.7f, 0.84f, 0.92f), Dark = new Color(0.05f, 0.2f, 0.34f, 0.95f), Hot = new Color(0.6f, 0.88f, 1f) } },
            { Region.Rot, new Style { Wall = new Color(0.36f, 0.35f, 0.25f), Cap = new Color(0.5f, 0.56f, 0.32f), Trim = new Color(0.65f, 1f, 0.35f, 0), Low = new Color(0.36f, 0.28f, 0.18f), LowTop = new Color(0.54f, 0.46f, 0.26f), Grass = new Color(0.24f, 0.32f, 0.1f), GrassTip = new Color(0.66f, 0.74f, 0.26f), Dark = new Color(0.12f, 0.2f, 0.05f, 0.97f), Hot = new Color(0.5f, 0.8f, 0.2f) } },
            { Region.Capital, new Style { Wall = new Color(0.5f, 0.43f, 0.5f), Cap = new Color(0.72f, 0.64f, 0.68f), Trim = new Color(1f, 0.66f, 0.3f, 0), Low = new Color(0.48f, 0.35f, 0.25f), LowTop = new Color(0.7f, 0.52f, 0.36f), Grass = new Color(0.28f, 0.34f, 0.2f), GrassTip = new Color(0.62f, 0.66f, 0.38f), Dark = new Color(0.1f, 0.03f, 0.16f, 0.97f), Hot = new Color(0.7f, 0.4f, 1f) } },
        };

        readonly List<PostView> posts = new List<PostView>();
        readonly List<GameObject> packs = new List<GameObject>();
        static readonly Color Mine = new Color(0.35f, 0.72f, 1f), Theirs = new Color(1f, 0.36f, 0.28f), Nobody = new Color(0.95f, 0.85f, 0.6f);

        void BuildMap(Material ground)
        {
            Style st = styles[def.Region];
            float hx = def.HalfX, hz = def.HalfZ;
            var floor = new MeshBuilder();
            const float tile = 6;
            for (float z = -hz - 30; z < hz + 30; z += tile)
                for (float x = -hx - 30; x < hx + 30; x += tile)
                {
                    bool inside = x > -hx - tile && x < hx && z > -hz - tile && z < hz;
                    floor.Color = inside ? Color.white : new Color(0.5f, 0.5f, 0.56f);
                    floor.Quad(new Vector3(x, 0, z), new Vector3(x, 0, z + tile), new Vector3(x + tile, 0, z + tile), new Vector3(x + tile, 0, z));
                }
            Look.Mesh("Ground", Named(floor), ground, root.transform);

            var b = new MeshBuilder().Seed(def.Name.Length * 31 + (int)def.Region);
            var water = new MeshBuilder();
            foreach (Block k in def.Blocks)
            {
                if (k.Kind == BlockKind.Wall) Wall(b, st, k);
                else if (k.Kind == BlockKind.Low) Low(b, st, k);
                else Water(b, water, st, k);
            }
            foreach (Solid s in def.Solids) Cover(b, s);
            Rim(b, st, hx, hz);
            Scatter(b, hx, hz);
            Material stone = Look.Lit(Color.white, Art.Noise);
            stone.mainTexture = null;
            Look.Mesh("Scenery", Named(b), stone, root.transform);
            if (water.Any) { GameObject w = Look.Mesh("Water", Named(water), Look.Flow(st.Dark, st.Hot, 0.045f), root.transform); w.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            Tall(st);

            // The two bases.
            if (def.Posts.Length > 0 || def.Spawns[0].Length > 1 && def.Spawns[1].Length < 8)
                for (int t = 0; t < 2; t++)
                {
                    if (def.Spawns[t].Length == 0 || def.Region == Region.Crypt && def.Posts.Length == 0 && def.Spawns[t].Length < 3) continue;
                    V2 mid = new V2(0, 0);
                    foreach (V2 p in def.Spawns[t]) mid += p * (1f / def.Spawns[t].Length);
                    Color c = t == 0 ? Mine : Theirs;
                    GameObject g = Look.Decal("Base", Look.Glow(new Color(c.r, c.g, c.b, 0.3f), Art.Runes), root.transform);
                    g.transform.localPosition = new Vector3(mid.X, 0.03f, mid.Z);
                    g.transform.localScale = Vector3.one * (def.Spawns[t].Length > 5 ? 5.5f : 3.4f);
                }

            foreach (V2 p in def.Posts) posts.Add(MakePost(p));
            foreach (V2 p in def.Packs) packs.Add(MakePack(p));
        }

        // The top is always the brightest part, so walls read clearly from above.
        void Wall(MeshBuilder b, Style st, Block k)
        {
            bool wide = k.W >= k.H;
            float full = (wide ? k.W : k.H) * 2, thick = (wide ? k.H : k.W) * 2;
            int parts = Mathf.Max(1, Mathf.RoundToInt(full / 1.5f));
            float part = full / parts;
            for (int i = 0; i < parts; i++)
            {
                float at = -full / 2 + part * (i + 0.5f), h = 1.18f + b.Rand(-0.05f, 0.12f);
                b.Move(new Vector3(k.X + (wide ? at : 0), 0, k.Z + (wide ? 0 : at)), wide ? 0 : 90);
                float shade = b.Rand(0.9f, 1.08f);
                b.Color = Tint(st.Wall, 0.72f); b.Box(new Vector3(0, 0.13f, 0), new Vector3(part, 0.26f, thick));
                b.Color = Tint(st.Wall, shade); b.Box(new Vector3(0, h / 2, 0), new Vector3(part, h, thick - 0.1f));
                b.Color = Tint(st.Cap, shade); b.Box(new Vector3(0, h + 0.05f, 0), new Vector3(part - (def.Region == Region.Capital ? b.Rand(0, 0.25f) : 0.02f), 0.12f, thick - 0.02f), 0.96f);
                if (i % 2 == 0 && parts > 1 || parts == 1)
                {
                    b.Color = st.Trim;
                    foreach (float side in new[] { -1f, 1f }) b.Box(new Vector3(0, 0.72f, side * (thick / 2 - 0.035f)), new Vector3(part * 0.34f, 0.07f, 0.05f));
                }
                b.Color = Tint(st.Cap, shade * 0.86f); b.Box(new Vector3(0, h + 0.12f, 0), new Vector3(part - 0.36f, 0.04f, thick - 0.36f));
                if (def.Region == Region.Frost && i % 2 == 0) { b.Color = new Color(0.8f, 0.88f, 0.96f); b.Rock(new Vector3(b.Rand(-0.2f, 0.2f), h + 0.1f, 0), new Vector3(part * 0.9f, 0.28f, thick * 0.86f), 0.12f); }
                else if (def.Region == Region.Rot && i % 2 == 1) { b.Color = Tint(st.GrassTip, 0.8f); b.Rock(new Vector3(b.Rand(-0.3f, 0.3f), h + 0.06f, b.Rand(-0.2f, 0.2f)), new Vector3(0.8f, 0.26f, 0.7f), 0.2f); }
            }
        }

        // Crates, logs and blocks: high enough to stop feet, low enough to shoot over.
        void Low(MeshBuilder b, Style st, Block k)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt(k.W * 2 / 1.5f)), nz = Mathf.Max(1, Mathf.RoundToInt(k.H * 2 / 1.5f));
            for (int x = 0; x < nx; x++)
                for (int z = 0; z < nz; z++)
                {
                    var p = new Vector3(k.X - k.W + (x + 0.5f) * 1.5f, 0, k.Z - k.H + (z + 0.5f) * 1.5f);
                    float shade = b.Rand(0.88f, 1.1f);
                    b.Move(p, b.Rand(-4, 4));
                    if (def.Region == Region.Rot)
                    {
                        b.Color = Tint(st.Low, shade);
                        for (int i = 0; i < 2; i++) { b.Move(p + new Vector3(-0.72f, 0.24f + i * 0.02f, -0.34f + i * 0.68f), Quaternion.Euler(0, b.Rand(-3, 3), -90), Vector3.one); b.Tube(Vector3.zero, 1.44f, 0.3f, 0.29f, 8, 0.05f); }
                        b.Color = Tint(st.LowTop, shade); b.Move(p + new Vector3(-0.7f, 0.56f, 0), Quaternion.Euler(0, b.Rand(-6, 6), -90), Vector3.one); b.Tube(Vector3.zero, 1.4f, 0.17f, 0.16f, 7, 0.05f);
                    }
                    else if (def.Region == Region.Frost || def.Region == Region.Crypt)
                    {
                        b.Color = Tint(st.Low, shade); b.Box(new Vector3(0, 0.3f, 0), new Vector3(1.38f, 0.6f, 1.38f), 0.94f);
                        b.Color = st.LowTop; b.Box(new Vector3(0, 0.64f, 0), new Vector3(1.3f, 0.08f, 1.3f), 0.9f);
                        if (def.Region == Region.Crypt) { b.Color = st.Trim; b.Box(new Vector3(0, 0.685f, 0), new Vector3(0.7f, 0.012f, 0.09f)); b.Box(new Vector3(0, 0.685f, 0), new Vector3(0.09f, 0.012f, 0.7f)); }
                    }
                    else
                    {
                        b.Color = Tint(st.Low, shade); b.Box(new Vector3(0, 0.32f, 0), new Vector3(1.34f, 0.64f, 1.34f));
                        b.Color = Tint(st.LowTop, shade);
                        for (int i = 0; i < 4; i++) b.Box(new Vector3(-0.5f + i * 0.333f, 0.655f, 0), new Vector3(0.29f, 0.05f, 1.36f));
                        b.Color = Tint(st.Low, 0.6f); foreach (float s in new[] { -0.6f, 0.6f }) { b.Box(new Vector3(s, 0.33f, 0), new Vector3(0.1f, 0.68f, 1.38f)); b.Box(new Vector3(0, 0.33f, s), new Vector3(1.38f, 0.68f, 0.1f)); }
                    }
                }
        }

        static Color Tint(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, c.a); }

        void Water(MeshBuilder b, MeshBuilder water, Style st, Block k)
        {
            water.FlatUv = true;
            water.Quad(new Vector3(k.X - k.W, 0.02f, k.Z - k.H), new Vector3(k.X - k.W, 0.02f, k.Z + k.H), new Vector3(k.X + k.W, 0.02f, k.Z + k.H), new Vector3(k.X + k.W, 0.02f, k.Z - k.H));
            // A stone edge, only where solid ground begins.
            b.Move(Vector3.zero);
            for (float x = k.X - k.W + 0.75f; x < k.X + k.W; x += 1.5f)
                foreach (float s in new[] { -1f, 1f })
                    if (!def.Map.Hits(new V2(x, k.Z + s * (k.H + 0.3f)), 0.05f, true)) { b.Color = Tint(st.Wall, b.Rand(0.8f, 1.1f)); b.Box(new Vector3(x, 0.05f, k.Z + s * (k.H - 0.08f)), new Vector3(b.Rand(1.2f, 1.5f), 0.12f, 0.3f), 0.9f); }
            for (float z = k.Z - k.H + 0.75f; z < k.Z + k.H; z += 1.5f)
                foreach (float s in new[] { -1f, 1f })
                    if (!def.Map.Hits(new V2(k.X + s * (k.W + 0.3f), z), 0.05f, true)) { b.Color = Tint(st.Wall, b.Rand(0.8f, 1.1f)); b.Box(new Vector3(k.X + s * (k.W - 0.08f), 0.05f, z), new Vector3(0.3f, 0.12f, b.Rand(1.2f, 1.5f)), 0.9f); }
        }

        // The border of the map. High behind and at the sides, low in front of the camera.
        void Rim(MeshBuilder b, Style st, float hx, float hz)
        {
            System.Action<Vector3, float, bool> piece = (p, turn, low) =>
            {
                b.Move(p, turn);
                float h = low ? 0.55f : 2.3f + b.Rand(-0.25f, 0.5f);
                b.Color = Tint(st.Wall, b.Rand(0.62f, 0.76f)); b.Box(new Vector3(0, h / 2, 0), new Vector3(3.02f, h, 1.4f));
                b.Color = Tint(st.Cap, 0.72f); b.Box(new Vector3(0, h + 0.07f, 0), new Vector3(3.02f, 0.16f, 1.5f), 0.96f);
                if (def.Region == Region.Frost) { b.Color = new Color(0.72f, 0.8f, 0.9f); b.Rock(new Vector3(0, h + 0.12f, 0), new Vector3(3, 0.5f, 1.4f), 0.1f); }
            };
            for (float x = -hx + 1.5f; x < hx + 1.4f; x += 3) { piece(new Vector3(x, 0, hz + 0.75f), 0, false); piece(new Vector3(x, 0, -hz - 0.75f), 0, true); }
            for (float z = -hz + 1.5f; z < hz + 1.4f; z += 3) { bool low = z < -hz + 6; piece(new Vector3(hx + 0.75f, 0, z), 90, low); piece(new Vector3(-hx - 0.75f, 0, z), 90, low); }
            for (int i = 0; i < 4; i++) Torch(b, new Vector3(-hx * 0.75f + i * hx * 0.5f, 0, hz - 0.25f), 1.9f);
            for (int i = 0; i < 14; i++)
            {
                Vector3 p = i < 6 ? new Vector3(-hx + i * hx * 0.4f, 0, hz + b.Rand(8, 16)) : new Vector3((i % 2 == 0 ? 1 : -1) * (hx + b.Rand(7, 14)), 0, -hz + (i - 6) * hz * 0.28f);
                Skyline(b, p, b.Rand(0, 90), i);
            }
        }

        void Scatter(MeshBuilder b, float hx, float hz)
        {
            int count = (int)(hx * hz * (Settings.Quality == Settings.Level.Low ? 0.08f : 0.24f));
            for (int i = 0; i < count; i++)
            {
                var p = new V2(b.Rand(-hx, hx), b.Rand(-hz, hz));
                if (!def.Map.Hits(p, 0.35f, true)) Detail(b, new Vector3(p.X, 0, p.Z), b.Rand(0, 360), false, i);
            }
        }

        void Tall(Style st)
        {
            if (def.Bushes.Length == 0) return;
            var b = new MeshBuilder().Seed(77);
            int blades = Settings.Quality == Settings.Level.Low ? 16 : 30;
            foreach (V2 p in def.Bushes)
                for (int i = 0; i < blades; i++)
                {
                    var at = new Vector3(p.X + b.Rand(-0.78f, 0.78f), 0, p.Z + b.Rand(-0.78f, 0.78f));
                    b.Color = Color.Lerp(st.Grass, st.GrassTip, b.Rand(0.1f, 1f));
                    b.Blade(at, b.Rand(0.75f, 1.3f), b.Rand(0.07f, 0.13f), b.Rand(0, 180), b.Rand(-0.25f, 0.25f));
                }
            GameObject g = Look.Mesh("Grass", Named(b), Look.Grass(), root.transform);
            g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------------- places to hold and health ----------------

        PostView MakePost(V2 p)
        {
            var v = new PostView { Ring = Look.Telegraph(Nobody), Body = Look.Lit(Color.white), Beam = Look.Glow(Nobody, Art.Beam) };
            v.Ring.SetFloat("_Shape", 5);
            v.Ring.SetFloat("_Stripes", 0);
            GameObject g = Look.Decal("Post", v.Ring, root.transform);
            g.transform.localPosition = new Vector3(p.X, 0.06f, p.Z);
            g.transform.localScale = Vector3.one * (def.Posts.Length == 1 ? 3.4f : 3);
            v.Top = Look.Mesh("Bell", Shapes.Get(def.Posts.Length == 1 ? "runestone" : "warbell"), v.Body, root.transform).transform;
            v.Top.localPosition = new Vector3(p.X, 3.1f, p.Z);
            GameObject beam = Look.Mesh("Beam", Shapes.Get("beam"), v.Beam, root.transform);
            beam.transform.localPosition = new Vector3(p.X, 0.1f, p.Z);
            beam.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return v;
        }

        GameObject MakePack(V2 p)
        {
            GameObject plate = Look.Decal("Pack plate", Look.Glow(new Color(0.35f, 1f, 0.6f, 0.5f), Art.RingTex), root.transform);
            plate.transform.localPosition = new Vector3(p.X, 0.04f, p.Z);
            plate.transform.localScale = Vector3.one * 0.8f;
            GameObject g = Look.Mesh("Pack", Shapes.Get("health"), Look.Lit(Color.white), root.transform);
            g.transform.localPosition = new Vector3(p.X, 0.75f, p.Z);
            return g;
        }

        // Owner 0 = the own team.
        public static Color OwnerColor(int owner) { return owner == 0 ? Mine : owner == 1 ? Theirs : Nobody; }

        // Every frame of a battle.
        public void ShowBattle(BattleInfo info, Particles dust)
        {
            float t = Time.time;
            for (int i = 0; i < posts.Count && i < info.Posts.Count; i++)
            {
                Post p = info.Posts[i];
                PostView v = posts[i];
                Color now = p.Fought ? Color.Lerp(Mine, Theirs, Mathf.PingPong(t * 3, 1)) : OwnerColor(p.Owner), side = Mathf.Abs(p.Value) < 0.02f ? now : OwnerColor(p.Value > 0 ? 0 : 1);
                v.Ring.color = new Color(side.r, side.g, side.b, 0.9f);
                v.Ring.SetFloat("_Fill", Mathf.Abs(p.Value));
                v.Body.color = Color.Lerp(Color.white, now, 0.75f);
                v.Body.SetColor("_Emission", now * 0.35f);
                v.Beam.color = new Color(now.r, now.g, now.b, p.Owner < 0 ? 0.16f : 0.34f);
                v.Top.localRotation = Quaternion.Euler(0, t * 40, Mathf.Sin(t * 2.2f + i) * (def.Posts.Length == 1 ? 0 : 9));
                v.Top.localPosition = new Vector3(p.Pos.X, 3.1f + Mathf.Sin(t * 1.6f + i) * 0.12f, p.Pos.Z);
                if (p.Owner >= 0 && Particles.Now(7)) dust.One(Kind.Glow, new Vector3(p.Pos.X, 0.1f, p.Pos.Z) + Quaternion.Euler(0, Random.value * 360, 0) * Vector3.forward * p.Radius, Vector3.up * 1.6f, now, 0.22f, 1);
            }
            for (int i = 0; i < packs.Count && i < info.Packs.Count; i++)
            {
                bool ready = info.Packs[i].Back <= 0;
                packs[i].SetActive(ready);
                if (ready) { packs[i].transform.localRotation = Quaternion.Euler(0, t * 70, 0); packs[i].transform.localPosition = new Vector3(info.Packs[i].Pos.X, 0.75f + Mathf.Sin(t * 2.4f + i) * 0.08f, info.Packs[i].Pos.Z); }
            }
        }
    }
}
