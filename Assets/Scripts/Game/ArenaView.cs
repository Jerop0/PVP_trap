using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Kind = RuneTrap.Particles.Kind;

namespace RuneTrap
{
    // One battlefield: ground, cover, surroundings, light, weather and the shrinking danger zone. Each region is built differently.
    public partial class ArenaView
    {
        const int Segments = 72;
        const float Outer = 80f;
        class Mood { public Color Sun, Sky, Fog, Flame, Edge; public float SunPower, Near, Far; public int Ground; public Kind Weather; public Color WeatherColor; public float WeatherSpeed, WeatherSize; }

        static readonly Dictionary<Region, Mood> moods = new Dictionary<Region, Mood>
        {
            { Region.Court, new Mood { Sun = new Color(1f, 0.93f, 0.82f), Sky = new Color(0.5f, 0.55f, 0.7f), Fog = new Color(0.2f, 0.25f, 0.4f), Flame = new Color(1f, 0.62f, 0.25f), Edge = new Color(0.45f, 0.7f, 1f), SunPower = 1.15f, Near = 20, Far = 48, Ground = 0, Weather = Kind.Glow, WeatherColor = new Color(0.6f, 0.8f, 1f, 0.5f), WeatherSpeed = 0.3f, WeatherSize = 0.1f } },
            { Region.Crypt, new Mood { Sun = new Color(0.62f, 0.76f, 1f), Sky = new Color(0.36f, 0.43f, 0.6f), Fog = new Color(0.1f, 0.15f, 0.26f), Flame = new Color(0.3f, 0.75f, 1f), Edge = new Color(0.3f, 0.7f, 1f), SunPower = 0.95f, Near = 16, Far = 40, Ground = 0, Weather = Kind.Glow, WeatherColor = new Color(0.4f, 0.8f, 1f, 0.6f), WeatherSpeed = 0.5f, WeatherSize = 0.16f } },
            { Region.Ember, new Mood { Sun = new Color(1f, 0.72f, 0.48f), Sky = new Color(0.52f, 0.36f, 0.33f), Fog = new Color(0.27f, 0.1f, 0.06f), Flame = new Color(1f, 0.45f, 0.1f), Edge = new Color(1f, 0.5f, 0.15f), SunPower = 1.1f, Near = 17, Far = 42, Ground = 1, Weather = Kind.Spark, WeatherColor = new Color(1f, 0.55f, 0.15f, 0.9f), WeatherSpeed = 1.6f, WeatherSize = 0.14f } },
            { Region.Frost, new Mood { Sun = new Color(0.85f, 0.93f, 1f), Sky = new Color(0.55f, 0.64f, 0.8f), Fog = new Color(0.52f, 0.64f, 0.8f), Flame = new Color(0.6f, 0.9f, 1f), Edge = new Color(0.65f, 0.9f, 1f), SunPower = 1.05f, Near = 18, Far = 46, Ground = 2, Weather = Kind.Smoke, WeatherColor = new Color(1, 1, 1, 0.9f), WeatherSpeed = -1.8f, WeatherSize = 0.13f } },
            { Region.Rot, new Mood { Sun = new Color(0.82f, 0.95f, 0.62f), Sky = new Color(0.4f, 0.48f, 0.38f), Fog = new Color(0.16f, 0.22f, 0.11f), Flame = new Color(0.55f, 1f, 0.3f), Edge = new Color(0.6f, 1f, 0.35f), SunPower = 0.95f, Near = 14, Far = 38, Ground = 3, Weather = Kind.Glow, WeatherColor = new Color(0.65f, 0.95f, 0.35f, 0.5f), WeatherSpeed = 0.4f, WeatherSize = 0.2f } },
            { Region.Capital, new Mood { Sun = new Color(1f, 0.7f, 0.62f), Sky = new Color(0.45f, 0.38f, 0.52f), Fog = new Color(0.23f, 0.11f, 0.25f), Flame = new Color(1f, 0.5f, 0.2f), Edge = new Color(0.75f, 0.45f, 1f), SunPower = 1.05f, Near = 18, Far = 46, Ground = 4, Weather = Kind.Smoke, WeatherColor = new Color(0.55f, 0.5f, 0.5f, 0.6f), WeatherSpeed = -0.7f, WeatherSize = 0.14f } },
        };

        readonly Mesh danger = new Mesh();
        readonly Vector3[] points = new Vector3[Segments * 2 + 2];
        readonly GameObject dangerObject;
        readonly LineRenderer edge;
        readonly Light sun, fill;
        readonly List<Vector3> flames = new List<Vector3>();
        readonly List<Light> lamps = new List<Light>();
        readonly List<Renderer> markers = new List<Renderer>();
        GameObject root;
        Mood mood;
        ArenaDef def;
        bool restored;
        public Color Accent { get { return mood.Edge; } }

        public ArenaView()
        {
            sun = Object.FindAnyObjectByType<Light>();
            if (sun == null || sun.type == LightType.Point) sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50, -35, 0);
            fill = new GameObject("Rim light").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(24, 147, 0);

            dangerObject = Look.Mesh("Danger", danger, Look.Clear(new Color(0.75f, 0.06f, 0.1f, 0.45f)));
            dangerObject.transform.position = new Vector3(0, 0.045f, 0);
            edge = new GameObject("Edge").AddComponent<LineRenderer>();
            edge.loop = true;
            edge.positionCount = Segments;
            edge.widthMultiplier = 0.14f;
            edge.shadowCastingMode = ShadowCastingMode.Off;
            edge.sharedMaterial = Look.Glow(Color.white);
            Build(Arenas.Court, false);
        }

        // ---------------- building ----------------

        public void Build(ArenaDef arena, bool saved)
        {
            if (def == arena && restored == saved && root != null) return;
            if (root != null) { foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null && f.sharedMesh.name == "Scenery") Object.Destroy(f.sharedMesh); Look.Remove(root, true); }
            def = arena;
            restored = saved;
            mood = moods[arena.Region];
            root = new GameObject("Arena " + arena.Name);
            flames.Clear();
            lamps.Clear();
            markers.Clear();
            posts.Clear();
            packs.Clear();

            // A saved region gets warmer light and loses most of its fog.
            Color warm = new Color(1f, 0.95f, 0.85f);
            sun.color = saved ? Color.Lerp(mood.Sun, warm, 0.6f) : mood.Sun;
            sun.intensity = mood.SunPower * (saved ? 1.12f : 1);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            fill.color = Color.Lerp(mood.Edge, Color.white, 0.3f);
            fill.intensity = 0.5f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = mood.Sky * (saved ? 1.2f : 1.05f);
            RenderSettings.ambientEquatorColor = mood.Sky * 0.85f;
            RenderSettings.ambientGroundColor = mood.Sky * 0.55f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = saved ? Color.Lerp(mood.Fog, new Color(0.5f, 0.6f, 0.78f), 0.4f) : mood.Fog;
            RenderSettings.fogStartDistance = mood.Near;
            RenderSettings.fogEndDistance = mood.Far * (saved ? 1.25f : 1);

            Material ground = Look.Lit(Color.white, Art.Ground(mood.Ground));
            ground.mainTextureScale = Vector2.one * (mood.Ground == 1 ? 0.09f : 0.16f);
            ground.SetColor("_RimColor", Color.clear);
            if (mood.Ground == 1) ground.SetColor("_Emission", new Color(0.32f, 0.14f, 0.08f));
            if (arena.Boxed) { BuildMap(ground); SetRing(arena.Radius); return; }
            var floor = new MeshBuilder();
            floor.Disc(Vector3.zero, 34, 48);
            Look.Mesh("Ground", Named(floor), ground, root.transform);

            GameObject crest = Look.Decal("Crest", Look.Glow(new Color(mood.Edge.r, mood.Edge.g, mood.Edge.b, 0.28f), Art.Runes), root.transform);
            crest.transform.localPosition = Vector3.up * 0.03f;
            crest.transform.localScale = Vector3.one * 2.4f;

            var b = new MeshBuilder().Seed(arena.Name.Length * 17 + (int)arena.Region);
            foreach (Solid s in arena.Solids) Cover(b, s);
            Surround(b, arena.Radius);
            Material stone = Look.Lit(Color.white, Art.Noise);
            stone.mainTexture = null;
            Look.Mesh("Scenery", Named(b), stone, root.transform);

            foreach (Patch p in arena.Patches)
            {
                bool lava = p.School == School.Fire, ice = p.School == School.Frost;
                GameObject g = Look.Decal("Patch", ice ? Look.Clear(new Color(0.62f, 0.86f, 1f, 0.6f), Art.Scorch) : lava ? Look.Flow(new Color(0.4f, 0.05f, 0.01f, 1), new Color(1f, 0.7f, 0.15f), 0.05f) : Look.Flow(new Color(0.13f, 0.2f, 0.05f, 0.95f), new Color(0.5f, 0.8f, 0.2f), 0.03f), root.transform);
                g.transform.localPosition = new Vector3(p.X, 0.035f, p.Z);
                g.transform.localScale = Vector3.one * (p.R * 1.06f);
                if (lava && lamps.Count < 2) Lamp(new Vector3(p.X, 1, p.Z), mood.Flame, 7);
            }
            Banners();
            foreach (V2 p in arena.Packs) packs.Add(MakePack(p));
            SetRing(arena.Radius);
        }

        static Mesh Named(MeshBuilder b) { return b.Build("Scenery"); }

        void Lamp(Vector3 pos, Color c, float range)
        {
            Light l = new GameObject("Lamp").AddComponent<Light>();
            l.transform.SetParent(root.transform, false);
            l.transform.localPosition = pos;
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = 2;
            l.shadows = LightShadows.None;
            lamps.Add(l);
        }

        void Torch(MeshBuilder b, Vector3 p, float height)
        {
            b.Move(p);
            b.Color = new Color(0.25f, 0.2f, 0.2f);
            b.Tube(Vector3.zero, height, 0.09f, 0.07f, 6);
            b.Tube(Vector3.up * height, 0.25f, 0.12f, 0.24f, 6);
            flames.Add(p + Vector3.up * (height + 0.35f));
            if (lamps.Count < 4) Lamp(p + Vector3.up * (height + 0.6f) - p.normalized, mood.Flame, 8);
        }

        // Cover inside the arena. The shape fits the circle that the rules use, so what you see is what blocks you.
        void Cover(MeshBuilder b, Solid s)
        {
            var p = new Vector3(s.X, 0, s.Z);
            float turn = b.Rand(0, 360);
            b.Move(p, turn, s.R);
            switch (def.Region)
            {
                case Region.Crypt:
                    b.Color = new Color(0.42f, 0.46f, 0.56f) * b.Rand(0.9f, 1.1f);
                    if (s.R < 0.6f) { b.Move(p, b.Rand(-9, 9), s.R); b.Box(new Vector3(0, 0.9f, 0), new Vector3(1.5f, 1.8f, 1.2f), 0.9f); b.Tube(new Vector3(0, 1.75f, 0), 0.4f, 0.85f, 0.45f, 8); }
                    else { b.Box(new Vector3(0, 0.35f, 0), new Vector3(1.9f, 0.7f, 1.9f), 0.92f); b.Tube(new Vector3(0, 0.7f, 0), 2.1f, 0.5f, 0.4f, 8); b.Box(new Vector3(0, 2.9f, 0), new Vector3(1.2f, 0.25f, 1.2f)); }
                    break;
                case Region.Ember:
                    b.Color = new Color(0.27f, 0.22f, 0.23f); b.Rock(new Vector3(0, 0.6f, 0), new Vector3(2.1f, 2.4f, 2.1f), 0.18f);
                    b.Color = new Color(1f, 0.42f, 0.1f); b.Rock(new Vector3(0, 0.25f, 0), new Vector3(2.12f, 0.35f, 2.12f), 0.05f);
                    break;
                case Region.Frost:
                    b.Color = new Color(0.72f, 0.9f, 1f); b.Crystal(Vector3.zero, 3.1f, 0.85f, new Vector3(0.2f, 0, 0.1f));
                    b.Color = new Color(0.6f, 0.82f, 0.97f); for (int i = 0; i < 4; i++) { Vector3 d = Quaternion.Euler(0, i * 90 + 20, 0) * Vector3.forward; b.Crystal(d * 0.5f, b.Rand(1.2f, 1.9f), 0.42f, d * 0.45f); }
                    break;
                case Region.Rot:
                    b.Color = new Color(0.27f, 0.23f, 0.17f); b.Tube(Vector3.zero, 2.6f, 0.95f, 0.5f, 7, 0.14f);
                    for (int i = 0; i < 4; i++) { b.Move(p + Vector3.up * s.R * 2.2f, Quaternion.Euler(b.Rand(35, 60), i * 90 + turn, 0), Vector3.one * s.R); b.Tube(Vector3.zero, b.Rand(1.6f, 2.6f), 0.24f, 0.03f, 5, 0.2f); }
                    b.Move(p, turn, s.R); b.Color = new Color(0.55f, 0.8f, 0.3f); for (int i = 0; i < 3; i++) b.Rock(Quaternion.Euler(0, i * 130, 0) * new Vector3(0, 0.5f + i * 0.5f, 0.75f), new Vector3(0.5f, 0.25f, 0.5f));
                    break;
                case Region.Capital:
                    b.Color = new Color(0.52f, 0.46f, 0.52f) * b.Rand(0.9f, 1.1f); b.Move(p, b.Rand(-6, 6), s.R);
                    b.Box(new Vector3(0, 0.75f, 0), new Vector3(1.75f, 1.5f, 1.75f), 0.95f); b.Box(new Vector3(b.Rand(-0.2f, 0.2f), 1.5f + b.Rand(0.2f, 0.7f), 0), new Vector3(1.4f, 1.2f, 1.3f), 0.8f);
                    break;
                default:
                    b.Move(p, 0, s.R); b.Color = new Color(0.5f, 0.54f, 0.64f);
                    b.Box(new Vector3(0, 0.2f, 0), new Vector3(1.9f, 0.4f, 1.9f), 0.92f); b.Tube(new Vector3(0, 0.4f, 0), 3.4f, 0.68f, 0.58f, 8); b.Box(new Vector3(0, 3.95f, 0), new Vector3(1.7f, 0.35f, 1.7f), 1.1f);
                    b.Color = new Color(0.45f, 0.75f, 1f); b.Hoop(new Vector3(0, 1.8f, 0), 0.62f, 0.05f, 0.12f, 10);
                    break;
            }
        }

        // The world around the fight. Nothing tall stands on the camera side.
        void Surround(MeshBuilder b, float radius)
        {
            float rim = radius + 1.1f;
            for (int i = 0; i < 40; i++)
            {
                float a = i * 9 + b.Rand(-2, 2);
                Vector3 d = Quaternion.Euler(0, a, 0) * Vector3.forward, p = d * (rim + b.Rand(0, 0.5f));
                bool back = d.z > -0.25f;
                b.Move(p, a, 1);
                switch (def.Region)
                {
                    case Region.Crypt:
                        b.Color = new Color(0.34f, 0.38f, 0.48f) * b.Rand(0.85f, 1.15f);
                        if (back) b.Box(new Vector3(0, 1.1f, 0), new Vector3(2.1f, b.Rand(1.4f, 3f), 0.7f), 0.95f); else b.Rock(new Vector3(0, 0.1f, 0), new Vector3(1.2f, 0.6f, 0.9f));
                        break;
                    case Region.Ember: b.Color = new Color(0.23f, 0.18f, 0.19f) * b.Rand(0.8f, 1.2f); b.Rock(new Vector3(0, 0.2f, 0), new Vector3(2.2f, back ? b.Rand(1.6f, 4.5f) : 0.8f, 1.8f)); break;
                    case Region.Frost:
                        b.Color = new Color(0.7f, 0.8f, 0.92f); b.Rock(new Vector3(0, 0, 0), new Vector3(2.6f, back ? b.Rand(1f, 2f) : 0.7f, 2f), 0.12f);
                        if (back && i % 3 == 0) { b.Color = new Color(0.62f, 0.84f, 1f); b.Crystal(Vector3.zero, b.Rand(2.4f, 4.6f), 0.55f, new Vector3(b.Rand(-0.6f, 0.6f), 0, 0.4f)); }
                        break;
                    case Region.Rot:
                        b.Color = new Color(0.28f, 0.27f, 0.16f); b.Rock(Vector3.zero, new Vector3(1.8f, 0.7f, 1.4f));
                        if (back && i % 2 == 0) { b.Color = new Color(0.22f, 0.19f, 0.15f); b.Tube(Vector3.zero, b.Rand(3f, 5.5f), 0.34f, 0.12f, 6, 0.2f); for (int k = 0; k < 4; k++) { b.Move(p + Vector3.up * b.Rand(1.8f, 3.6f), Quaternion.Euler(b.Rand(40, 75), b.Rand(0, 360), 0), Vector3.one); b.Tube(Vector3.zero, b.Rand(1f, 2f), 0.12f, 0.02f, 4, 0.2f); } }
                        break;
                    case Region.Capital:
                        b.Color = new Color(0.44f, 0.38f, 0.44f) * b.Rand(0.8f, 1.15f);
                        if (back) { b.Box(new Vector3(0, 1.3f, 0), new Vector3(2.2f, b.Rand(1.6f, 4.4f), 0.9f)); if (i % 2 == 0) b.Box(new Vector3(0.6f, 2.8f, 0), new Vector3(0.6f, 1.4f, 0.8f)); } else b.Rock(new Vector3(0, 0.1f, 0), new Vector3(1.4f, 0.7f, 1f));
                        break;
                    default:
                        b.Color = new Color(0.4f, 0.44f, 0.54f) * b.Rand(0.93f, 1.07f);
                        if (back) { b.Box(new Vector3(0, 1.2f, 0), new Vector3(2.15f, 2.4f, 0.8f)); b.Box(new Vector3(0, 2.6f, 0), new Vector3(0.9f, 0.5f, 0.85f)); } else b.Box(new Vector3(0, 0.2f, 0), new Vector3(2.1f, 0.4f, 0.6f), 0.95f);
                        break;
                }
            }
            for (int i = 0; i < 6; i++) { float a = -75 + i * 30; Torch(b, Quaternion.Euler(0, a, 0) * Vector3.forward * (rim - 0.35f), 1.7f); }

            // Far shapes give each region its own skyline.
            for (int i = 0; i < 11; i++)
            {
                float a = -85 + i * 17 + b.Rand(-4, 4), far = b.Rand(20, 28);
                Skyline(b, Quaternion.Euler(0, a, 0) * Vector3.forward * far, a, i);
            }
            Details(b, radius);
        }

        void Skyline(MeshBuilder b, Vector3 p, float turn, int i)
        {
            b.Move(p, turn, 1);
            switch (def.Region)
            {
                case Region.Crypt: b.Color = new Color(0.25f, 0.29f, 0.4f); b.Box(new Vector3(0, 2, 0), new Vector3(3.2f, 4, 3.2f)); b.Tube(new Vector3(0, 4, 0), 2.4f, 2.5f, 0, 4); break;
                case Region.Ember: b.Color = new Color(0.2f, 0.13f, 0.13f); b.Tube(Vector3.zero, b.Rand(6, 12), 4.5f, 1.1f, 7, 0.15f); break;
                case Region.Frost: b.Color = new Color(0.5f, 0.6f, 0.76f); b.Tube(Vector3.zero, b.Rand(6, 13), 5, 0, 6, 0.15f); break;
                case Region.Rot: b.Color = new Color(0.17f, 0.2f, 0.12f); b.Box(new Vector3(0, 3, 0), new Vector3(2.6f, 6, 2.6f), 0.8f); b.Tube(new Vector3(0, 6, 0), 3, 1.7f, 0, 5); break;
                default:
                    b.Color = restored ? new Color(0.55f, 0.55f, 0.62f) : new Color(0.33f, 0.27f, 0.36f);
                    b.Box(new Vector3(0, 3, 0), new Vector3(3, 6 + (i % 3) * 2, 3)); b.Color = restored ? new Color(0.35f, 0.5f, 0.75f) : new Color(0.24f, 0.18f, 0.26f); b.Tube(new Vector3(0, 6 + (i % 3), 0), restored || i % 2 == 0 ? 3.4f : 1, 2.3f, restored || i % 2 == 0 ? 0 : 1.6f, 4);
                    if (!restored && def.Region == Region.Capital && i % 3 == 0) flames.Add(p + Vector3.up * 5);
                    break;
            }
        }

        void Details(MeshBuilder b, float radius)
        {
            int count = Settings.Quality == Settings.Level.Low ? 50 : 150;
            for (int i = 0; i < count; i++)
            {
                float a = b.Rand(0, 360), r = Mathf.Sqrt(b.Rand(0.02f, 1)) * (radius + 5);
                Vector3 p = Quaternion.Euler(0, a, 0) * Vector3.forward * r;
                Detail(b, p, a, r > radius + 0.4f, i);
            }
        }

        // One small thing on the ground.
        void Detail(MeshBuilder b, Vector3 p, float turn, bool outside, int i)
        {
            b.Move(p, turn, 1);
            switch (def.Region)
            {
                case Region.Frost: b.Color = new Color(0.72f, 0.82f, 0.92f); b.Rock(Vector3.zero, new Vector3(b.Rand(0.3f, 0.8f), 0.12f, b.Rand(0.3f, 0.7f)), 0.1f); break;
                case Region.Ember: b.Color = new Color(0.25f, 0.2f, 0.2f); b.Rock(Vector3.zero, Vector3.one * b.Rand(0.12f, outside ? 0.6f : 0.25f)); break;
                case Region.Rot:
                    if (i % 4 == 0) { b.Color = new Color(0.75f, 0.45f, 0.6f); b.Tube(Vector3.zero, 0.2f, 0.03f, 0.03f, 4); b.Tube(Vector3.up * 0.18f, 0.1f, 0.13f, 0, 6); }
                    else for (int k = 0; k < 4; k++) { b.Color = new Color(0.36f, 0.5f, 0.2f) * b.Rand(0.8f, 1.2f); b.Blade(new Vector3(b.Rand(-0.15f, 0.15f), 0, b.Rand(-0.15f, 0.15f)), b.Rand(0.15f, 0.42f), 0.035f, b.Rand(0, 180), 0.1f); }
                    break;
                default:
                    if (i % 3 == 0) { b.Color = new Color(0.42f, 0.45f, 0.53f) * b.Rand(0.85f, 1.1f); b.Rock(Vector3.zero, new Vector3(b.Rand(0.1f, 0.3f), 0.1f, b.Rand(0.1f, 0.3f))); }
                    else if (def.Region != Region.Capital || restored) for (int k = 0; k < 5; k++) { b.Color = Color.Lerp(new Color(0.26f, 0.42f, 0.32f), new Color(0.4f, 0.55f, 0.35f), b.Rand(0, 1)); b.Blade(new Vector3(b.Rand(-0.18f, 0.18f), 0, b.Rand(-0.18f, 0.18f)), b.Rand(0.12f, 0.32f), 0.03f, b.Rand(0, 180), 0.08f); }
                    break;
            }
            if (def.Region == Region.Crypt && outside && i % 5 == 0) { b.Color = new Color(0.45f, 0.49f, 0.58f); b.Box(new Vector3(0, 0.4f, 0), new Vector3(0.5f, 0.8f, 0.14f), 0.85f); }
        }

        // The banners of the original courtyard, in the court and in every saved region.
        void Banners()
        {
            if (def.Region != Region.Court && !restored) return;
            Material m = Look.Lit(Color.white, Look.Tex("dungeon_tex"));
            for (int i = 0; i < 6; i++)
            {
                float a = -62 + i * 25;
                GameObject g = Look.Model(a < 0 ? "banner_patternA_blue" : "banner_patternA_red", m, root.transform);
                if (g == null) return;
                Vector3 d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                g.transform.localPosition = d * (def.Radius + 0.62f);
                g.transform.localRotation = Quaternion.LookRotation(-d) * g.transform.localRotation;
            }
        }

        // ---------------- every frame ----------------

        public void Draw(Particles dust, Vector3 focus)
        {
            float t = Time.time;
            Shader.SetGlobalVector("_RuneHero", new Vector4(focus.x, focus.z, 0, 0));        // tall grass bends away here
            for (int i = 0; i < lamps.Count; i++) lamps[i].intensity = 1.7f + 0.5f * Mathf.PerlinNoise(t * 5, i * 9.1f);
            foreach (Vector3 f in flames) if (Particles.Now(14)) dust.One(Kind.Flame, f + Random.insideUnitSphere * 0.08f, Vector3.up * 1.1f, mood.Flame, f.y > 4 ? 2.6f : 0.65f, 0.5f);
            if (Particles.Now(restored ? 8 : 22))
            {
                Vector2 at = Random.insideUnitCircle * 13;
                float up = mood.WeatherSpeed;
                dust.One(mood.Weather, new Vector3(focus.x + at.x, up < 0 ? 7 : 0.2f, focus.z + at.y + 2), new Vector3(Random.Range(-0.4f, 0.4f), up, Random.Range(-0.3f, 0.3f)), mood.WeatherColor, mood.WeatherSize * Random.Range(0.7f, 1.4f), up < 0 ? 3.5f : 2.5f);
            }
        }

        public void SetRing(float radius)
        {
            for (int i = 0; i <= Segments; i++)
            {
                float a = i * Mathf.PI * 2 / Segments;
                Vector3 d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                points[i * 2] = d * radius;
                points[i * 2 + 1] = d * Outer;
                if (i < Segments) edge.SetPosition(i, d * radius + Vector3.up * 0.1f);
            }
            danger.vertices = points;
            if (danger.GetIndexCount(0) == 0)
            {
                var t = new int[Segments * 6];
                for (int i = 0; i < Segments; i++)
                {
                    int v = i * 2, k = i * 6;
                    t[k] = v; t[k + 1] = v + 1; t[k + 2] = v + 2;
                    t[k + 3] = v + 1; t[k + 4] = v + 3; t[k + 5] = v + 2;
                }
                danger.triangles = t;
                danger.bounds = new Bounds(Vector3.zero, new Vector3(200, 2, 200));
            }
            bool closing = radius < def.Radius - 0.05f;
            dangerObject.SetActive(closing);
            edge.enabled = closing || !def.Boxed;
            edge.sharedMaterial.color = closing ? new Color(1f, 0.32f, 0.22f, 0.95f) : new Color(mood.Edge.r, mood.Edge.g, mood.Edge.b, 0.45f);
        }

        // Runes, fragments, gates and seals of a mission.
        public void ShowMarkers(FieldInfo info, Particles dust)
        {
            int n = info == null ? 0 : info.Markers.Count;
            while (markers.Count < n)
            {
                Material m = Look.Telegraph(Color.white);
                m.SetFloat("_Shape", 5);
                m.SetFloat("_Stripes", 0);
                markers.Add(Look.Decal("Marker", m, root.transform).GetComponent<Renderer>());
            }
            for (int i = 0; i < markers.Count; i++)
            {
                bool on = i < n && !(info.Markers[i].Look == 1 && info.Markers[i].Done);
                markers[i].gameObject.SetActive(on);
                if (!on) continue;
                Marker k = info.Markers[i];
                bool open = (info.Open & (1 << i)) != 0;
                Color c = k.Done ? new Color(0.35f, 1f, 0.65f, 0.7f) : !open ? new Color(0.5f, 0.5f, 0.6f, 0.35f) : k.Look == 1 ? new Color(1f, 0.85f, 0.4f, 0.9f) : k.Look == 2 ? new Color(0.45f, 1f, 0.75f, 0.9f) : new Color(0.55f, 0.75f, 1f, 0.9f);
                markers[i].sharedMaterial.color = c;
                markers[i].sharedMaterial.SetFloat("_Fill", k.Progress);
                var p = new Vector3(k.Pos.X, 0.065f, k.Pos.Z);
                markers[i].transform.localPosition = p;
                markers[i].transform.localScale = Vector3.one * k.Radius;
                if (!open && !k.Done) continue;
                if (Particles.Now(k.Look == 1 ? 14 : 9)) dust.One(k.Look == 1 ? Kind.Spark : Kind.Glow, p + Random.insideUnitSphere * (k.Radius * 0.5f) + Vector3.up * (k.Look == 1 ? 0.7f : 0.1f), Vector3.up * (k.Done ? 2.6f : 1.4f), c, k.Look == 1 ? 0.35f : 0.25f, 1);
            }
        }
    }
}
