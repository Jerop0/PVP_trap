using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using Kind = RuneTrap.Particles.Kind;

namespace RuneTrap
{
    // Shots, traps, walls, warnings, impacts and floating numbers. Objects are kept and used again.
    public class Effects
    {
        public class Number { public Vector3 Pos; public string Text; public Color Color; public float Age, Size, Sum; public int Who = -1; }
        class Thing { public int Id; public string Key; public GameObject Obj; public Material Mat; public Transform Extra; public TrailRenderer Trail; public Vector3 Speed; public Effect Effect; public ZoneKind Kind; public bool Shot, Mine; public float Age, Radius, Time, Total, Arm; }
        class Mark { public GameObject Obj; public Material Mat; public float Age, Life, Size, Grow; public Color Color; }

        public readonly Particles Dust = new Particles();
        public readonly List<Number> Numbers = new List<Number>();
        public float Shake;
        readonly Dictionary<int, Thing> live = new Dictionary<int, Thing>();
        readonly Dictionary<string, Stack<Thing>> spare = new Dictionary<string, Stack<Thing>>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        readonly List<Mark> marks = new List<Mark>();
        readonly Stack<Mark> oldMarks = new Stack<Mark>();
        readonly List<LineRenderer> bolts = new List<LineRenderer>();
        readonly Transform root = new GameObject("Effects").transform;
        readonly Light flash;
        readonly Bullets bullets;
        float flashLeft;
        public Color MyTint = Color.white, FoeTint = Color.white;      // bought spell looks; never used for warnings

        public Effects()
        {
            Object.DontDestroyOnLoad(root.gameObject);
            flash = new GameObject("Flash").AddComponent<Light>();
            flash.transform.SetParent(root, false);
            flash.type = LightType.Point;
            flash.range = 9;
            flash.intensity = 0;
            flash.shadows = LightShadows.None;
            bullets = new Bullets(root);
        }

        public static readonly Color Fire = new Color(1f, 0.5f, 0.12f), Ice = new Color(0.45f, 0.85f, 1f), Life = new Color(0.3f, 1f, 0.65f), Storm = new Color(0.65f, 0.75f, 1f), Poison = new Color(0.55f, 0.9f, 0.25f),
            Gold = new Color(1f, 0.82f, 0.38f), Steel = new Color(0.85f, 0.9f, 1f), Leaf = new Color(0.35f, 0.9f, 0.5f), Void = new Color(0.7f, 0.4f, 1f), Danger = new Color(1f, 0.3f, 0.16f), Friendly = new Color(0.35f, 0.85f, 1f);

        public static Color ColorOf(Effect e)
        {
            switch (e)
            {
                case Effect.Fireball: case Effect.Meteor: case Effect.MeteorRain: case Effect.CinderStep: case Effect.FlameFan: case Effect.EmberSeal: case Effect.SolarCollapse:
                case Effect.FireTornado: case Effect.BurnGround: case Effect.FireBarrier: case Effect.FlameSectors: case Effect.Grenade: return Fire;
                case Effect.FrostBolt: case Effect.IceSpikes: case Effect.IceBurst: case Effect.IceClones: return Ice;
                case Effect.Heal: case Effect.SpiritTotem: case Effect.SpiritLink: case Effect.MendAlly: return Life;
                case Effect.Gust: case Effect.StormThread: case Effect.AncestralStorm: return Storm;
                case Effect.RuneWall: return new Color(0.68f, 0.5f, 1f);
                case Effect.Portal: case Effect.VoidLance: case Effect.BreakFloor: case Effect.Teleport: case Effect.Summon: return Void;
                case Effect.PoisonPool: case Effect.ToxicBurst: case Effect.HealingRoots: case Effect.Ambush: return Poison;
                case Effect.TripleShot: case Effect.Roll: case Effect.Snare: case Effect.SnareField: case Effect.PiercingArrow: case Effect.HuntersMark: case Effect.ArrowVolley: case Effect.FalconDive: return Leaf;
                case Effect.ShieldUp: case Effect.Citadel: case Effect.Counterguard: case Effect.Charge: case Effect.Whirl: case Effect.ShieldBash: case Effect.IronHook: case Effect.RuneSnap: return Gold;
                default: return Steel;
            }
        }

        static Vector3 Pos(V2 p) { return new Vector3(p.X, 0, p.Z); }

        // ---------------- pools ----------------

        Thing Take(string key, System.Func<Thing> make)
        {
            Stack<Thing> s;
            if (!spare.TryGetValue(key, out s)) spare[key] = s = new Stack<Thing>();
            Thing t = s.Count > 0 ? s.Pop() : make();
            t.Key = key;
            t.Age = 0;
            t.Obj.SetActive(true);
            if (t.Trail != null) t.Trail.Clear();
            return t;
        }

        void Give(Thing t)
        {
            t.Obj.SetActive(false);
            spare[t.Key].Push(t);
        }

        void Decal(Texture2D tex, bool glow, Vector3 pos, float size, Color color, float life, float grow = 0, float turn = -1)
        {
            Mark m = oldMarks.Count > 0 ? oldMarks.Pop() : null;
            if (m == null) { m = new Mark { Obj = Look.Decal("Mark", null, root) }; }
            if (m.Mat != null) Object.Destroy(m.Mat);
            m.Mat = glow ? Look.Glow(color, tex) : Look.Clear(color, tex);
            m.Obj.GetComponent<Renderer>().sharedMaterial = m.Mat;
            m.Obj.SetActive(true);
            m.Obj.transform.position = pos + Vector3.up * (glow ? 0.09f : 0.05f);
            m.Obj.transform.rotation = Quaternion.Euler(0, turn >= 0 ? turn : Random.Range(0, 360), 0);
            m.Age = 0; m.Life = life; m.Size = size; m.Grow = grow; m.Color = color;
            m.Obj.transform.localScale = Vector3.one * (grow > 0 ? size * 0.2f : size);
            marks.Add(m);
        }

        void Flash(Vector3 pos, Color c, float power)
        {
            if (Settings.Quality == Settings.Level.Low || power < flash.intensity) return;
            flash.transform.position = pos + Vector3.up * 1.5f;
            flash.color = c;
            flash.intensity = power;
            flashLeft = 0.35f;
        }

        // ---------------- shots and zones ----------------

        public void Sync(Duel d)
        {
            seen.Clear();
            bullets.Sync(d, Puff);
            foreach (Shot s in d.Shots)
            {
                if (s.Gun != null) continue;
                seen.Add(s.Id);
                Thing t;
                Vector3 pos = Pos(s.Pos) + Vector3.up;
                if (!live.TryGetValue(s.Id, out t))
                {
                    Fighter owner = d.Find(s.Owner);
                    bool mine = owner != null && owner.Team == 0;
                    live[s.Id] = t = NewShot(s, owner, mine);
                    t.Id = s.Id; t.Shot = true; t.Effect = s.Effect; t.Mine = mine;
                    t.Obj.transform.position = pos;
                    if (t.Trail != null) t.Trail.Clear();
                }
                t.Obj.transform.position = pos;
                t.Speed = Pos(s.Vel);
                if (t.Speed.sqrMagnitude > 0.01f) t.Obj.transform.rotation = Quaternion.LookRotation(t.Speed);
            }
            foreach (Zone z in d.Zones)
            {
                seen.Add(z.Id);
                Thing t;
                if (!live.TryGetValue(z.Id, out t))
                {
                    live[z.Id] = t = NewZone(z, z.Team == 0);
                    t.Id = z.Id; t.Shot = false; t.Effect = z.Effect; t.Kind = z.Kind; t.Mine = z.Team == 0;
                }
                t.Radius = z.Radius; t.Time = z.Time; t.Total = z.Total; t.Arm = z.Arm;
                PlaceZone(t, z);
            }
            gone.Clear();
            foreach (KeyValuePair<int, Thing> p in live) if (!seen.Contains(p.Key)) gone.Add(p.Key);
            foreach (int id in gone) { Thing t = live[id]; Vanish(t); Give(t); live.Remove(id); }
        }

        Color Tinted(Color c, bool mine) { return c * (mine ? MyTint : FoeTint); }

        Thing NewShot(Shot s, Fighter owner, bool mine)
        {
            bool arrows = owner != null && (owner.Class.Id == ClassId.Hunter && !owner.Class.Monster || owner.Class.Brain == Brain.Ranged);
            string shape = s.Effect == Effect.Fireball ? "ember" : s.Effect == Effect.FrostBolt ? "ice" : s.Effect == Effect.IronHook ? "hook" : arrows ? "arrow" : "bolt";
            School school = owner != null ? owner.Class.AttackSchool : School.Physical;
            Color c = Tinted(s.Effect != Effect.None ? ColorOf(s.Effect) : shape == "bolt" ? (school == School.Nature ? Life : school == School.Fire ? Fire : Void) : Leaf, mine);
            string key = "shot." + shape + ColorUtility.ToHtmlStringRGB(c) + (s.Effect == Effect.PiercingArrow ? "+" : "");
            return Take(key, () =>
            {
                var t = new Thing { Obj = new GameObject(key) };
                t.Obj.transform.SetParent(root, false);
                bool glow = shape == "ember" || shape == "bolt";
                t.Mat = glow ? Look.Glow(Color.Lerp(c, Color.white, 0.4f)) : Look.Lit(shape == "ice" ? c : Color.white);
                if (shape == "ice") t.Mat.SetColor("_Emission", new Color(0.35f, 0.5f, 0.6f));
                float size = shape == "ember" ? 0.42f : shape == "bolt" ? 0.2f : shape == "ice" ? 1.1f : s.Effect == Effect.PiercingArrow ? 1.7f : 1.15f;
                t.Extra = Look.Mesh("Core", Shapes.Get(shape == "bolt" ? "ember" : shape), t.Mat, t.Obj.transform).transform;
                t.Extra.localScale = Vector3.one * size;
                t.Trail = t.Obj.AddComponent<TrailRenderer>();
                t.Trail.sharedMaterial = Look.Glow(Color.white, Art.Soft);
                t.Trail.time = shape == "ember" ? 0.28f : s.Effect == Effect.PiercingArrow ? 0.35f : 0.18f;
                t.Trail.startWidth = shape == "ember" ? 0.65f : shape == "arrow" ? 0.14f : 0.3f;
                t.Trail.endWidth = 0;
                t.Trail.startColor = new Color(c.r, c.g, c.b, 0.75f);
                t.Trail.endColor = new Color(c.r, c.g, c.b, 0);
                t.Trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return t;
            });
        }

        Thing Ground(string key, Material mat, string extra = null, Material extraMat = null)
        {
            var t = new Thing { Obj = new GameObject(key), Mat = mat };
            t.Obj.transform.SetParent(root, false);
            if (mat != null) Look.Decal("Ground", mat, t.Obj.transform);
            if (extra != null) { t.Extra = Look.Mesh("Extra", Shapes.Get(extra), extraMat ?? Look.Lit(Color.white), t.Obj.transform).transform; }
            return t;
        }

        // Your own marks are blue, everything that can hurt you is red with stripes.
        Material Warn(bool mine, int shape, Color own)
        {
            Material m = Look.Telegraph(mine ? new Color(own.r, own.g, own.b, 0.75f) : Danger);
            m.SetFloat("_Shape", shape);
            m.SetFloat("_Stripes", mine ? 0 : 1);
            return m;
        }

        Thing NewZone(Zone z, bool mine)
        {
            string k = z.Kind + "." + z.Effect + (mine ? ".mine" : ".foe");
            Color c = ColorOf(z.Effect);
            switch (z.Kind)
            {
                case ZoneKind.Wall:
                    if (z.Effect == Effect.FireBarrier) return Take(k, () => Ground(k, null, "wall", Glowing(new Color(1f, 0.55f, 0.35f), new Color(0.8f, 0.2f, 0.02f))));
                    return Take(k, () => Ground(k, null, "wall", Glowing(new Color(0.95f, 0.88f, 1f), new Color(0.12f, 0.06f, 0.22f))));
                case ZoneKind.Meteor:
                    if (z.Effect == Effect.Grenade) return Take(k, () => { Thing t = Ground(k, Warn(mine, 0, Friendly), "ember", Look.Glow(new Color(1f, 0.6f, 0.25f))); t.Trail = t.Extra.gameObject.AddComponent<TrailRenderer>(); t.Trail.sharedMaterial = Look.Glow(Color.white, Art.Soft); t.Trail.time = 0.25f; t.Trail.startWidth = 0.35f; t.Trail.endWidth = 0; t.Trail.startColor = new Color(1f, 0.5f, 0.15f, 0.8f); t.Trail.endColor = new Color(1f, 0.3f, 0.1f, 0); t.Trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return t; });
                    bool rock = z.Effect == Effect.Meteor || z.Effect == Effect.MeteorRain || z.Effect == Effect.RockFall;
                    return Take(k, () =>
                    {
                        Thing t = Ground(k, Warn(mine, 0, Friendly), rock ? "rock" : z.Effect == Effect.SolarCollapse ? "ember" : null,
                            z.Effect == Effect.SolarCollapse ? Look.Glow(new Color(1f, 0.6f, 0.2f, 0.8f)) : rock ? Glowing(Color.white, z.Effect == Effect.RockFall ? Color.black : new Color(0.9f, 0.25f, 0.02f)) : null);
                        return t;
                    });
                case ZoneKind.Lane: return Take(k, () => Ground(k, Warn(mine, 1, Friendly)));
                case ZoneKind.Ring: return Take(k, () => Ground(k, Warn(mine, 3, Friendly)));
                case ZoneKind.Sector: return Take(k, () => Ground(k, Warn(mine, 2, Friendly)));
                case ZoneKind.Snare: return Take(k, () => Ground(k, Warn(mine, 0, Leaf), "jaws"));
                case ZoneKind.Tornado: return Take(k, () => Ground(k, Warn(mine, 0, Fire)));
                case ZoneKind.Hazard:
                    if (z.Effect == Effect.PoisonPool) return Take(k, () => Ground(k, Look.Flow(new Color(0.16f, 0.28f, 0.05f, 0.92f), new Color(0.6f, 1f, 0.25f), 0.05f)));
                    if (z.Effect == Effect.BreakFloor) return Take(k, () => Ground(k, Look.Flow(new Color(0.05f, 0.01f, 0.1f, 1f), new Color(0.65f, 0.3f, 1f), 0.03f)));
                    return Take(k, () => Ground(k, Look.Flow(new Color(0.35f, 0.05f, 0.01f, 0.85f), new Color(1f, 0.6f, 0.12f), 0.12f)));
                case ZoneKind.Seal: return Take(k, () => Ground(k, Look.Glow(Tinted(c, mine), Art.Runes)));
                default: return Take(k, () => Ground(k, Look.Glow(Tinted(c, mine) * 0.9f, Art.Runes)));
            }
        }

        static Material Glowing(Color color, Color emission) { Material m = Look.Lit(color); m.SetColor("_Emission", emission); return m; }

        void PlaceZone(Thing t, Zone z)
        {
            Transform o = t.Obj.transform;
            Vector3 pos = Pos(z.Pos) + Vector3.up * 0.06f;
            float size = z.Radius;
            switch (z.Kind)
            {
                case ZoneKind.Wall:
                    // Rises out of the ground and sinks back.
                    float up = Mathf.Min(Mathf.Clamp01((z.Total - z.Time) * 5 - Mathf.Abs(z.Id % 5 - 2) * 0.15f), Mathf.Clamp01(z.Time * 4));
                    o.position = new Vector3(pos.x, -1.75f * (1 - up), pos.z);
                    o.rotation = Quaternion.Euler(0, z.Id * 13 % 24 - 12, 0);
                    return;
                case ZoneKind.Lane:
                    t.Mat.SetFloat("_Aspect", z.Length / (2 * z.Radius));
                    t.Mat.SetFloat("_Fill", z.Fill);
                    o.position = pos + Pos(z.Dir) * (z.Length / 2);
                    o.rotation = Quaternion.LookRotation(Pos(z.Dir));
                    o.localScale = new Vector3(z.Radius, 1, z.Length / 2);
                    return;
                case ZoneKind.Ring:
                    t.Mat.SetFloat("_Fill", z.Length / Mathf.Max(0.1f, z.Radius));
                    o.rotation = Quaternion.LookRotation(Pos(z.Dir));
                    break;
                case ZoneKind.Sector:
                    t.Mat.SetFloat("_Fill", z.Arm > 0 ? 0 : 1);
                    o.rotation = Quaternion.LookRotation(Pos(z.Dir));
                    break;
                case ZoneKind.Meteor:
                    t.Mat.SetFloat("_Fill", z.Fill);
                    if (t.Extra != null)
                    {
                        float left = z.Time / Mathf.Max(0.01f, z.Total);
                        if (z.Effect == Effect.Grenade)
                        {
                            // Thrown in a high arc from the gun to the spot.
                            o.position = pos;
                            o.localScale = new Vector3(size, size, size);
                            t.Extra.position = Pos(z.Pos) + Pos(z.Dir) * left + Vector3.up * (0.2f + left * 0.9f + 4 * left * (1 - left) * Mathf.Min(3.2f, 0.9f + z.Dir.Len * 0.22f));
                            t.Extra.localScale = Vector3.one * (0.3f / size);
                            if (t.Age <= 0) t.Trail.Clear();
                            return;
                        }
                        if (z.Effect == Effect.SolarCollapse) { t.Extra.localPosition = Vector3.up * 1.6f; t.Extra.localScale = Vector3.one * (0.25f + 0.55f * (1 - left)); }
                        else { t.Extra.localPosition = new Vector3(left * 3, left * 9, left * 2) / size; t.Extra.localScale = Vector3.one * (Mathf.Min(1.5f, size * 0.7f) / size); }
                    }
                    break;
                case ZoneKind.Snare:
                    t.Mat.SetFloat("_Fill", 0);
                    // Your own trap is easy to see. The enemy's is faint, so watch the floor.
                    Color c = t.Mat.color; c.a = t.Mine ? 0.55f : 0.35f; t.Mat.color = c;
                    if (t.Extra != null) t.Extra.localScale = Vector3.one * (t.Mine || z.Arm > 0 ? 1 : 0.8f);
                    break;
                case ZoneKind.Hazard:
                    size *= 1.08f * (z.Arm > 0 ? 0.35f + 0.65f * Mathf.Clamp01(1 - z.Arm) : Mathf.Clamp01(z.Time * 2));
                    pos.y = 0.04f + (z.Id % 10) * 0.002f;
                    break;
                case ZoneKind.Seal: size *= z.Arm > 0 ? 0.5f : 1; break;
            }
            o.position = pos;
            o.localScale = new Vector3(size, z.Kind == ZoneKind.Meteor || z.Kind == ZoneKind.Snare ? size : 1, size);
            if (z.Kind == ZoneKind.Snare) o.localScale = Vector3.one * size;
        }

        // The last moment of something that has no event of its own.
        void Vanish(Thing t)
        {
            Vector3 p = t.Obj.transform.position;
            if (t.Shot)
            {
                Color c = Tinted(ColorOf(t.Effect), t.Mine);
                if (t.Effect == Effect.FrostBolt) { Dust.Burst(Kind.Shard, p, 14, Ice, 4, 0.22f, 0.5f); Dust.Burst(Kind.Smoke, p, 5, new Color(0.8f, 0.95f, 1f, 0.35f), 1, 0.8f, 0.6f); }
                else if (t.Effect != Effect.Fireball) Dust.Burst(Kind.Spark, p, 5, c, 3, 0.18f, 0.25f);
            }
            else if (t.Kind == ZoneKind.Wall) Dust.Burst(Kind.Smoke, new Vector3(p.x, 0.3f, p.z), 4, new Color(0.7f, 0.68f, 0.75f, 0.4f), 1.2f, 0.9f, 0.7f, 0.7f);
        }

        // ---------------- one-time effects ----------------

        public void Windup(Vector3 pos, Effect e, bool big)
        {
            Color c = ColorOf(e);
            Dust.Circle(Kind.Glow, pos + Vector3.up * 0.9f, big ? 1.7f : 0.9f, big ? 16 : 8, c, 0, big ? 3.2f : 3f, big ? 0.35f : 0.2f, 0.35f);
        }

        public void Cast(Fighter f, Vector3 pos, Vector3 facing, Effect e, bool mine)
        {
            Color c = Tinted(ColorOf(e), mine);
            float turn = Quaternion.LookRotation(facing).eulerAngles.y;
            Vector3 hand = pos + Vector3.up + facing * 0.6f;
            switch (e)
            {
                case Effect.Charge: Decal(Art.Cracks, false, pos, 0.9f, new Color(0, 0, 0, 0.5f), 1.2f); Dust.Burst(Kind.Smoke, pos, 10, new Color(0.75f, 0.7f, 0.6f, 0.5f), 2.5f, 0.9f, 0.6f, 0.8f); break;
                case Effect.Whirl:
                    for (int i = 0; i < 3; i++) Decal(Art.Slash, true, pos + Vector3.up * (0.4f + i * 0.35f), 2.6f - i * 0.25f, i == 0 ? c : Steel * 0.7f, 0.28f + i * 0.05f, 1.5f, turn + i * 120);
                    Dust.Burst(Kind.Spark, pos + Vector3.up * 0.7f, 14, c, 6, 0.22f, 0.3f, 0.9f);
                    break;
                case Effect.ShieldUp: Dust.One(Kind.Ring, pos + Vector3.up * 0.2f, Vector3.up * 2.2f, c, 2.4f, 0.5f); Dust.Burst(Kind.Glow, pos + Vector3.up, 8, c, 1.5f, 0.35f, 0.4f); break;
                case Effect.ShieldBash: Decal(Art.Slash, true, pos + facing * 0.6f + Vector3.up * 0.8f, 1.6f, c, 0.25f, 2, turn); Dust.Burst(Kind.Spark, hand, 16, c, 6, 0.25f, 0.3f); break;
                case Effect.Counterguard: Dust.One(Kind.Ring, pos + Vector3.up, Vector3.zero, c, 2.8f, 0.35f); Dust.Burst(Kind.Spark, pos + Vector3.up, 8, c, 2, 0.25f, 0.4f); break;
                case Effect.Citadel: Decal(Art.Runes, true, pos, 3.4f, c, 1.2f); Dust.Circle(Kind.Glow, pos, 3, 30, c, 3, 0, 0.35f, 0.8f); Flash(pos, c, 2); break;
                case Effect.TripleShot: case Effect.PiercingArrow: Dust.Burst(Kind.Spark, hand, e == Effect.PiercingArrow ? 14 : 7, c, 3, 0.2f, 0.25f); if (e == Effect.PiercingArrow) Dust.One(Kind.Ring, hand, facing * 2, c, 1.3f, 0.3f); break;
                case Effect.Roll: case Effect.Dodge: Dust.Burst(Kind.Smoke, pos, 6, new Color(0.8f, 0.8f, 0.8f, 0.35f), 1.6f, 0.7f, 0.45f, 0.8f); break;
                case Effect.Snare: case Effect.SnareField: Dust.Burst(Kind.Leaf, pos, 10, Leaf, 2.2f, 0.18f, 0.6f, 0.4f); break;
                case Effect.HuntersMark: Dust.One(Kind.Ring, pos + Vector3.up * 0.2f, Vector3.zero, c, 2.4f, 0.5f); Dust.Circle(Kind.Leaf, pos, 1.1f, 12, c, 2, 0.5f, 0.18f, 0.7f); break;
                case Effect.CinderStep: Dust.Burst(Kind.Flame, pos + Vector3.up * 0.4f, 16, c, 2.5f, 0.7f, 0.45f, 0.5f); break;
                case Effect.FlameFan:
                    for (int i = 0; i < Mathf.RoundToInt(34 * Settings.Particles); i++)
                    {
                        Vector3 d = Quaternion.Euler(0, Random.Range(-35, 35), 0) * facing;
                        Dust.One(Random.value < 0.75f ? Kind.Flame : Kind.Spark, hand - Vector3.up * 0.3f, d * Random.Range(5f, 9.5f), Color.Lerp(c, Gold, Random.value * 0.5f), Random.Range(0.5f, 1f), Random.Range(0.25f, 0.5f));
                    }
                    Decal(Art.Scorch, false, pos + facing * 2, 1.5f, new Color(0.05f, 0.03f, 0.02f, 0.5f), 2.5f);
                    Flash(hand, c, 2.5f);
                    break;
                case Effect.Gust:
                    for (int i = 0; i < Mathf.RoundToInt(26 * Settings.Particles); i++)
                    {
                        Vector3 d = Quaternion.Euler(0, Random.Range(-60, 60), 0) * facing;
                        Dust.One(Random.value < 0.5f ? Kind.Smoke : Kind.Leaf, pos + Vector3.up * Random.Range(0.2f, 1.4f), d * Random.Range(7f, 12f), new Color(0.8f, 1f, 0.95f, 0.45f), Random.Range(0.3f, 0.8f), Random.Range(0.25f, 0.45f));
                    }
                    Decal(Art.Slash, true, pos + facing * 1.2f + Vector3.up * 0.5f, 2.2f, new Color(0.7f, 1f, 0.95f, 0.8f), 0.35f, 2, turn);
                    break;
                case Effect.Fireball: Dust.Burst(Kind.Flame, hand, 6, c, 1.5f, 0.5f, 0.3f); break;
                case Effect.FrostBolt: Dust.Burst(Kind.Smoke, hand, 5, new Color(0.8f, 0.95f, 1f, 0.4f), 1.2f, 0.6f, 0.4f); Dust.Burst(Kind.Shard, hand, 5, Ice, 2, 0.14f, 0.3f); break;
                case Effect.Meteor: case Effect.SolarCollapse: case Effect.EmberSeal: Decal(Art.Runes, true, pos, 1.5f, c, 0.6f); break;
                case Effect.StormThread: case Effect.AncestralStorm: Decal(Art.Runes, true, pos, 2, c, 0.7f); Dust.Burst(Kind.Spark, pos + Vector3.up * 0.4f, 12, c, 4, 0.25f, 0.35f); break;
                case Effect.Teleport: case Effect.Ambush: Dust.Burst(Kind.Glow, pos + Vector3.up, 18, c, 3, 0.4f, 0.5f); Dust.Burst(Kind.Smoke, pos + Vector3.up * 0.5f, 8, new Color(c.r * 0.4f, c.g * 0.4f, c.b * 0.5f, 0.6f), 1.2f, 1.1f, 0.6f); break;
                case Effect.Summon: case Effect.IceClones: case Effect.Portal: case Effect.HealingRoots: Decal(Art.Runes, true, pos, 2.2f, c, 0.9f); Dust.Circle(Kind.Glow, pos, 1.8f, 18, c, 2, 0.6f, 0.35f, 0.8f); break;
            }
        }

        public void Blast(DuelEvent e, bool mine)
        {
            Vector3 pos = Pos(e.Pos);
            float r = Mathf.Abs(e.Amount);
            Color c = Tinted(ColorOf(e.Effect), mine);
            switch (e.Effect)
            {
                case Effect.Fireball: case Effect.Meteor: case Effect.MeteorRain: case Effect.EmberSeal: case Effect.SolarCollapse:
                    bool big = e.Effect != Effect.Fireball;
                    Dust.Burst(Kind.Flame, pos + Vector3.up * 0.4f, big ? 34 : 18, c, r * 2.4f, big ? 1.3f : 0.9f, 0.5f, 0.4f, r * 0.3f);
                    Dust.Burst(Kind.Spark, pos + Vector3.up * 0.4f, big ? 22 : 10, Gold, r * 4, 0.28f, 0.55f);
                    Dust.Burst(Kind.Smoke, pos + Vector3.up * 0.5f, big ? 12 : 5, new Color(0.2f, 0.17f, 0.17f, 0.5f), 1.5f, 1.5f, 1f, 0.4f, r * 0.4f);
                    Dust.One(Kind.Ring, pos + Vector3.up * 0.15f, Vector3.zero, c, r * 2.6f, 0.35f);
                    Decal(Art.Scorch, false, pos, r * 0.95f, new Color(0.06f, 0.03f, 0.02f, 0.75f), 4);
                    if (big)
                    {
                        Dust.Burst(Kind.Shard, pos + Vector3.up * 0.3f, 16, new Color(0.4f, 0.32f, 0.3f), r * 3, 0.3f, 0.8f, 0.2f);
                        Decal(Art.Cracks, true, pos, r, new Color(1f, 0.45f, 0.1f, 0.9f), 1.6f);
                        Shake = Mathf.Max(Shake, e.Effect == Effect.SolarCollapse ? 1 : 0.55f);
                    }
                    Flash(pos, c, big ? 4.5f : 2.5f);
                    break;
                case Effect.Grenade:
                    Dust.Burst(Kind.Flame, pos + Vector3.up * 0.4f, 20, c, r * 2.6f, 1f, 0.42f, 0.4f, r * 0.25f);
                    Dust.Burst(Kind.Spark, pos + Vector3.up * 0.4f, 12, Gold, r * 4, 0.26f, 0.45f);
                    Dust.Burst(Kind.Smoke, pos + Vector3.up * 0.4f, 7, new Color(0.2f, 0.17f, 0.17f, 0.45f), 1.4f, 1.4f, 0.8f, 0.4f, r * 0.35f);
                    Dust.One(Kind.Ring, pos + Vector3.up * 0.15f, Vector3.zero, c, r * 2.4f, 0.3f);
                    Decal(Art.Scorch, false, pos, r * 0.9f, new Color(0.06f, 0.03f, 0.02f, 0.7f), 3);
                    Shake = Mathf.Max(Shake, 0.35f);
                    Flash(pos, c, 3);
                    break;
                case Effect.Slam: case Effect.RockFall: case Effect.Citadel:
                    Color stone = new Color(0.55f, 0.52f, 0.5f);
                    Dust.Burst(Kind.Shard, pos + Vector3.up * 0.2f, 20, stone, r * 2.4f, 0.3f, 0.7f, 0.2f, r * 0.4f);
                    Dust.Burst(Kind.Smoke, pos, 12, new Color(0.6f, 0.56f, 0.5f, 0.5f), r * 1.4f, 1.2f, 0.7f, 0.9f, r * 0.3f);
                    Decal(Art.Cracks, false, pos, r, new Color(0, 0, 0, 0.75f), 3);
                    if (e.Effect == Effect.Citadel) { Dust.One(Kind.Ring, pos + Vector3.up * 0.3f, Vector3.zero, c, r * 2.6f, 0.45f); Dust.Circle(Kind.Glow, pos, r * 0.5f, 26, c, 1, -9, 0.4f, 0.35f); Flash(pos, c, 3); }
                    Shake = Mathf.Max(Shake, 0.75f);
                    break;
                case Effect.IceSpikes: case Effect.IceBurst:
                    Thing spike = Take("spike", () => Ground("spike", null, "spike", Glowing(new Color(0.8f, 0.95f, 1f), new Color(0.15f, 0.3f, 0.4f))));
                    spike.Obj.transform.position = pos;
                    spike.Obj.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360), 0);
                    spike.Radius = r;
                    spikes.Add(spike);
                    Dust.Burst(Kind.Shard, pos + Vector3.up * 0.4f, 12, Ice, 4, 0.22f, 0.5f);
                    Dust.Burst(Kind.Smoke, pos, 5, new Color(0.8f, 0.95f, 1f, 0.4f), 1, 1.1f, 0.7f, 0.8f, r * 0.4f);
                    Decal(Art.Scorch, false, pos, r, new Color(0.75f, 0.92f, 1f, 0.6f), 2);
                    break;
                case Effect.ArrowVolley:
                    for (int i = 0; i < 9; i++)
                    {
                        Vector2 at = Random.insideUnitCircle * r;
                        Vector3 p = pos + new Vector3(at.x, 0, at.y);
                        Dust.One(Kind.Glow, p + Vector3.up * 4, Vector3.down * 26, c, 0.45f, 0.16f);
                        Dust.Burst(Kind.Spark, p + Vector3.up * 0.1f, 2, c, 2, 0.2f, 0.3f);
                    }
                    Dust.Burst(Kind.Smoke, pos, 6, new Color(0.7f, 0.7f, 0.6f, 0.35f), 1.5f, 0.8f, 0.5f, 0.9f, r * 0.5f);
                    break;
                case Effect.FalconDive: case Effect.VoidLance:
                    Dust.Burst(Kind.Glow, pos + Vector3.up * 0.6f, 30, c, 6, 0.6f, 0.4f, 0.8f, 2.5f);
                    Dust.Burst(e.Effect == Effect.FalconDive ? Kind.Leaf : Kind.Spark, pos + Vector3.up * 0.6f, 24, c, 5, 0.3f, 0.7f, 0.5f, 3);
                    Flash(pos, c, 3);
                    Shake = Mathf.Max(Shake, 0.5f);
                    break;
                case Effect.StormThread: Bolt(pos + Vector3.up * 0.8f, 1.6f); break;
                case Effect.AncestralStorm:
                    if (e.Amount < 0) { Dust.Circle(Kind.Glow, pos, r * 0.8f, 24, Life, 2, 0.6f, 0.35f, 0.8f); Dust.One(Kind.Ring, pos + Vector3.up * 0.1f, Vector3.zero, Life, r * 2.2f, 0.5f); }
                    else { for (int i = 0; i < 3; i++) { Vector2 at = Random.insideUnitCircle * r * 0.8f; Bolt(pos + new Vector3(at.x, 0, at.y), 7); } Flash(pos, Storm, 3.5f); }
                    break;
                case Effect.ToxicBurst: case Effect.Ambush:
                    Dust.Burst(Kind.Smoke, pos + Vector3.up * 0.4f, 14, new Color(0.45f, 0.75f, 0.2f, 0.6f), r * 1.5f, 1.3f, 0.8f, 0.4f, r * 0.4f);
                    Dust.Burst(Kind.Glow, pos + Vector3.up * 0.4f, 14, Poison, r * 2, 0.35f, 0.5f);
                    break;
                default: Dust.Burst(Kind.Glow, pos + Vector3.up * 0.4f, 14, c, r * 2, 0.5f, 0.4f); break;
            }
        }

        // ---------------- guns ----------------

        void Puff(Vector3 pos, Color c) { Dust.One(Kind.Glow, pos, Vector3.zero, c, 0.4f, 0.1f); if (Random.value < 0.6f) Dust.Burst(Kind.Spark, pos, 2, c, 2.4f, 0.15f, 0.16f); }

        // The flash at the muzzle. Own shots are the strongest; twenty heroes must not cover the screen in light.
        public void Gunshot(GunDef g, Vector3 muzzle, Vector3 ahead, bool own, bool mine)
        {
            Color c = Bullets.ColorOf(g, own, mine);
            float big = g.Kind == GunKind.Pellets || g.Kind == GunKind.Lob || g.Kind == GunKind.Rail ? 1.5f : g.Damage > 12 ? 1.2f : 0.8f;
            Dust.One(Kind.Glow, muzzle, ahead * 1.5f, c, 0.75f * big, 0.07f);
            Dust.One(Kind.Spark, muzzle + ahead * 0.12f, ahead * 2, Color.Lerp(c, Color.white, 0.5f), 0.95f * big, 0.06f);
            if (big > 1.3f)
            {
                Dust.Burst(Kind.Spark, muzzle, own ? 8 : 4, c, 4.5f, 0.2f, 0.18f);
                Dust.One(Kind.Smoke, muzzle, ahead + Vector3.up * 0.5f, new Color(0.75f, 0.75f, 0.8f, 0.35f), 0.8f, 0.5f);
                if (own) { Shake = Mathf.Max(Shake, 0.22f); Flash(muzzle - Vector3.up, c, 1.6f); }
            }
        }

        public void Zap(Vector3 a, Vector3 b, Color c) { Line(a, b, c, 0.16f, 0.2f); Dust.Burst(Kind.Spark, b, 3, c, 3, 0.2f, 0.18f); }

        // The rune trap closes around its victim.
        public void Snap(Vector3 pos, bool mine)
        {
            Color c = mine ? Gold : new Color(1f, 0.4f, 0.3f);
            Decal(Art.Runes, true, pos, 1.7f, c, 0.9f);
            Dust.Circle(Kind.Glow, pos + Vector3.up * 0.2f, 1.5f, 22, c, 0.4f, 7, 0.35f, 0.24f);
            for (int i = 0; i < 6; i++) { Vector3 d = Quaternion.Euler(0, i * 60, 0) * Vector3.forward; Line(pos + d * 1.3f + Vector3.up * 0.1f, pos + d * 0.25f + Vector3.up * 1.5f, c, 0.3f, 0.12f); }
            Dust.One(Kind.Ring, pos + Vector3.up * 0.8f, Vector3.zero, c, 2.6f, 0.3f);
            Flash(pos, c, 2.4f);
            Shake = Mathf.Max(Shake, 0.35f);
        }

        public void Captured(Vector3 pos, Color c) { Decal(Art.Runes, true, pos, 3, c, 1.2f, 1); Dust.Circle(Kind.Glow, pos, 2.6f, 26, c, 3, 0, 0.35f, 0.9f); Dust.One(Kind.Ring, pos + Vector3.up * 0.2f, Vector3.zero, c, 6.5f, 0.5f); }
        public void Return(Vector3 pos, Color c) { Dust.Circle(Kind.Glow, pos, 0.8f, 16, c, 3, 0, 0.35f, 0.7f); Dust.One(Kind.Ring, pos + Vector3.up * 0.15f, Vector3.zero, c, 2.6f, 0.4f); }

        readonly List<Thing> spikes = new List<Thing>();
        int nextBolt;
        readonly List<float> boltTime = new List<float>();

        void Bolt(Vector3 to, float height)
        {
            Line(to + Vector3.up * height + Random.insideUnitSphere, to, new Color(0.75f, 0.85f, 1f), 0.14f, 0.3f);
            Dust.Burst(Kind.Spark, to, 8, Storm, 4, 0.25f, 0.25f);
        }

        // A jagged line that is gone after a moment.
        void Line(Vector3 from, Vector3 to, Color color, float seconds, float width)
        {
            if (bolts.Count < 24)
            {
                LineRenderer l = new GameObject("Bolt").AddComponent<LineRenderer>();
                l.transform.SetParent(root, false);
                l.sharedMaterial = Look.Glow(Color.white, Art.Soft);
                l.positionCount = 7;
                l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bolts.Add(l);
                boltTime.Add(0);
            }
            int n = nextBolt++ % bolts.Count;
            float loose = Mathf.Min(0.35f, (to - from).magnitude * 0.07f);
            for (int i = 0; i < 7; i++) bolts[n].SetPosition(i, Vector3.Lerp(from, to, i / 6f) + (i > 0 && i < 6 ? Random.insideUnitSphere * loose : Vector3.zero));
            bolts[n].widthMultiplier = width;
            bolts[n].startColor = bolts[n].endColor = color;
            bolts[n].enabled = true;
            boltTime[n] = seconds;
        }

        public void Hit(Vector3 pos, float share, bool hero, bool shielded)
        {
            Vector3 at = pos + Vector3.up * 0.95f;
            if (shielded) { Dust.Burst(Kind.Spark, at, 4, Gold, 4, 0.22f, 0.25f); return; }
            Dust.Burst(Kind.Spark, at, 2 + (int)(share * 60), hero ? new Color(1f, 0.45f, 0.35f) : new Color(1f, 0.92f, 0.7f), 4.5f, 0.24f, 0.28f);
            if (share > 0.12f) { Dust.One(Kind.Ring, at, Vector3.zero, Color.white * 0.8f, 1.6f, 0.18f); Shake = Mathf.Max(Shake, hero ? 0.5f : 0.25f); }
        }

        public void Healing(Vector3 pos)
        {
            Decal(Art.Runes, true, pos, 1.3f, Life * 0.8f, 0.8f);
            Dust.Circle(Kind.Glow, pos, 0.8f, 14, Life, 2.2f, 0.2f, 0.3f, 0.9f);
            Dust.Circle(Kind.Leaf, pos, 0.7f, 6, new Color(0.7f, 1f, 0.9f), 1.8f, 0, 0.2f, 0.9f);
        }

        public void WallUp(Vector3 pos) { Dust.Burst(Kind.Smoke, pos, 14, new Color(0.65f, 0.62f, 0.7f, 0.5f), 2, 1, 0.8f, 0.8f, 1.4f); Dust.Burst(Kind.Shard, pos, 12, new Color(0.5f, 0.48f, 0.55f), 4, 0.2f, 0.6f, 0.2f, 1.4f); }
        public void Crash(Vector3 pos) { Dust.Burst(Kind.Shard, pos + Vector3.up * 0.6f, 24, new Color(0.6f, 0.58f, 0.6f), 5, 0.3f, 0.8f); Dust.Burst(Kind.Smoke, pos, 10, new Color(0.7f, 0.68f, 0.65f, 0.5f), 2, 1.2f, 0.8f); Shake = Mathf.Max(Shake, 0.8f); }
        public void Death(Vector3 pos, bool boss, Color c)
        {
            Dust.Burst(Kind.Smoke, pos + Vector3.up * 0.5f, boss ? 30 : 10, new Color(0.35f, 0.32f, 0.4f, 0.5f), boss ? 3 : 1.4f, boss ? 2 : 1, 1, 0.3f, boss ? 1 : 0.3f);
            Dust.Circle(Kind.Glow, pos, boss ? 1.5f : 0.4f, boss ? 60 : 12, c, boss ? 4 : 2.4f, 0, boss ? 0.6f : 0.35f, 1.2f);
            if (boss) { Decal(Art.Cracks, true, pos, 4, c, 3); Decal(Art.Runes, true, pos, 5, Gold, 2.5f, 1); Flash(pos, c, 6); Shake = 1; }
        }
        public void PhaseChange(Vector3 pos, Color c) { Decal(Art.Runes, true, pos, 4, c, 1.4f, 1); Dust.One(Kind.Ring, pos + Vector3.up * 0.3f, Vector3.zero, c, 9, 0.6f); Dust.Circle(Kind.Flame, pos, 1.6f, 40, c, 4, 0, 1, 0.8f); Flash(pos, c, 4); Shake = Mathf.Max(Shake, 0.9f); }
        public void Appear(Vector3 pos, bool boss) { Dust.Circle(Kind.Smoke, pos, 0.6f, 8, new Color(0.35f, 0.3f, 0.45f, 0.6f), 1.2f, 0, 1.1f, 0.8f); Dust.Circle(Kind.Glow, pos, 0.7f, 10, Void, 2, 0, 0.3f, 0.8f); if (boss) Decal(Art.Runes, true, pos, 3.5f, Danger, 2, 1); }

        public void Say(Vector3 pos, string text, Color color, float size = 1)
        {
            if (Numbers.Count > 24) Numbers.RemoveAt(0);
            pos += new Vector3(Random.Range(-0.4f, 0.4f), 2.1f, 0);
            Numbers.Add(new Number { Pos = pos, Text = text, Color = color, Size = size });
        }

        // Quick hits on the same enemy add up in one number.
        public void Damage(int who, Vector3 pos, float amount, Color color, float size)
        {
            for (int i = Numbers.Count - 1; i >= 0; i--)
            {
                Number n = Numbers[i];
                if (n.Who != who || n.Age > 0.4f || n.Color != color) continue;
                n.Sum += amount;
                n.Text = Mathf.CeilToInt(n.Sum).ToString();
                n.Size = Mathf.Min(1.6f, Mathf.Max(n.Size, size) + 0.03f);
                n.Age = Mathf.Min(n.Age, 0.12f);
                return;
            }
            Say(pos, Mathf.CeilToInt(amount).ToString(), color, size);
            Numbers[Numbers.Count - 1].Who = who;
            Numbers[Numbers.Count - 1].Sum = amount;
        }

        // ---------------- every frame ----------------

        public void Draw(bool moving, Vector3 eye)
        {
            float dt = Time.deltaTime;
            bullets.Draw(moving, eye);
            foreach (Thing t in live.Values)
            {
                t.Age += dt;
                Vector3 p = t.Obj.transform.position;
                if (t.Shot)
                {
                    if (moving) t.Obj.transform.position = p += t.Speed * dt;      // smooth between ticks
                    if (t.Effect == Effect.Fireball)
                    {
                        t.Extra.Rotate(400 * dt, 260 * dt, 0);
                        if (Particles.Now(55)) Dust.One(Kind.Flame, p + Random.insideUnitSphere * 0.15f, -t.Speed * 0.1f, Fire, 0.7f, 0.35f);
                        if (Particles.Now(14)) Dust.One(Kind.Smoke, p, Vector3.up * 0.5f, new Color(0.25f, 0.2f, 0.2f, 0.35f), 0.7f, 0.7f);
                    }
                    else if (t.Effect == Effect.FrostBolt)
                    {
                        t.Extra.localRotation = Quaternion.Euler(0, 0, t.Age * 500);
                        if (Particles.Now(35)) Dust.One(Kind.Smoke, p, Random.insideUnitSphere * 0.4f, new Color(0.75f, 0.93f, 1f, 0.3f), 0.5f, 0.5f);
                        if (Particles.Now(20)) Dust.One(Kind.Shard, p, Random.insideUnitSphere, Ice, 0.1f, 0.4f);
                    }
                    continue;
                }
                float r = t.Radius;
                switch (t.Kind)
                {
                    case ZoneKind.Meteor:
                        if (t.Extra == null) break;
                        if (t.Effect == Effect.Grenade) { t.Extra.Rotate(500 * dt, 200 * dt, 0); if (Particles.Now(30)) Dust.One(Kind.Flame, t.Extra.position, Vector3.zero, Fire, 0.4f, 0.25f); break; }
                        t.Extra.Rotate(200 * dt, 90 * dt, 0);
                        if (t.Effect == Effect.SolarCollapse) { if (Particles.Now(80)) Dust.Circle(Kind.Glow, p + Vector3.up * 1.4f, r, 1, Fire, 0.3f, r * 2.2f, 0.4f, 0.45f); }
                        else if (t.Effect != Effect.RockFall && Particles.Now(60)) Dust.One(Kind.Flame, t.Extra.position, Vector3.up * 2, Fire, 1, 0.4f);
                        break;
                    case ZoneKind.Hazard:
                        if (t.Arm > 0) break;
                        if (t.Effect == Effect.PoisonPool) { if (Particles.Now(6 * r)) Dust.One(Kind.Glow, Inside(p, r), Vector3.up * 0.8f, Poison, 0.3f, 0.9f); }
                        else if (t.Effect == Effect.BreakFloor) { if (Particles.Now(5 * r)) Dust.One(Kind.Glow, Inside(p, r), Vector3.up * 1.5f, Void, 0.35f, 1.1f); }
                        else if (Particles.Now(14 * r)) Dust.One(Kind.Flame, Inside(p, r * 0.9f), Vector3.up * 1.2f, Fire, 0.8f, 0.5f);
                        break;
                    case ZoneKind.Sector:
                        if (t.Arm <= 0 && Particles.Now(90))
                        {
                            float a = Random.Range(0, 3) * 120 + Random.Range(4, 48);
                            Dust.One(Kind.Flame, p + t.Obj.transform.rotation * (Quaternion.Euler(0, -a, 0) * Vector3.forward) * Random.Range(1f, r), Vector3.up * 1.5f, Fire, 1.1f, 0.5f);
                        }
                        break;
                    case ZoneKind.Tornado:
                        for (int i = 0; i < 2; i++)
                            if (Particles.Now(50))
                            {
                                float h = Random.value * 3.2f, a = t.Age * 9 + h * 2 + i * Mathf.PI, w = 0.3f + h * 0.3f;
                                Dust.One(Kind.Flame, p + new Vector3(Mathf.Cos(a) * w, h, Mathf.Sin(a) * w), new Vector3(-Mathf.Sin(a), 0.4f, Mathf.Cos(a)) * 3, Fire, 0.9f, 0.4f);
                            }
                        break;
                    case ZoneKind.Storm:
                        if (Particles.Now(30)) Dust.One(Kind.Smoke, Inside(p, r) + Vector3.up * 5.5f, Vector3.right * 0.5f, new Color(0.35f, 0.38f, 0.5f, 0.5f), 2.4f, 0.9f);
                        if (Particles.Now(30)) Dust.One(Kind.Glow, Inside(p, r) + Vector3.up * 5, Vector3.down * 11, new Color(0.5f, 0.75f, 1f, 0.5f), 0.12f, 0.4f);
                        t.Obj.transform.Rotate(0, 25 * dt, 0);
                        break;
                    case ZoneKind.Thread:
                    case ZoneKind.Seal:
                        t.Obj.transform.Rotate(0, 40 * dt, 0);
                        if (Particles.Now(12)) Dust.One(t.Kind == ZoneKind.Seal ? Kind.Flame : Kind.Spark, Inside(p, r * 0.6f), Vector3.up * 0.9f, ColorOf(t.Effect), 0.35f, 0.5f);
                        break;
                }
            }
            for (int i = spikes.Count - 1; i >= 0; i--)
            {
                Thing s = spikes[i];
                s.Age += dt;
                float k = Mathf.Min(1, s.Age * 14) * Mathf.Clamp01((0.9f - s.Age) * 4);
                s.Obj.transform.localScale = new Vector3(s.Radius, k * 1.1f + 0.001f, s.Radius);
                if (s.Age > 0.9f) { Give(s); spikes.RemoveAt(i); }
            }
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                Mark m = marks[i];
                m.Age += dt;
                float t = m.Age / m.Life;
                if (t >= 1) { m.Obj.SetActive(false); oldMarks.Push(m); marks.RemoveAt(i); continue; }
                if (m.Grow > 0) m.Obj.transform.localScale = Vector3.one * (m.Size * Mathf.Lerp(0.2f, 1, Mathf.Min(1, Mathf.Sqrt(t) * m.Grow)));
                Color c = m.Color; c.a *= 1 - t * t; m.Mat.color = c;
            }
            for (int i = 0; i < bolts.Count; i++) if (bolts[i].enabled && (boltTime[i] -= dt) <= 0) bolts[i].enabled = false;
            flashLeft -= dt;
            flash.intensity = Mathf.Max(0, flash.intensity - dt * 14);
            for (int i = Numbers.Count - 1; i >= 0; i--)
            {
                Numbers[i].Age += dt;
                Numbers[i].Pos += Vector3.up * (1.6f * dt * (1 - Numbers[i].Age));
                if (Numbers[i].Age > 0.9f) Numbers.RemoveAt(i);
            }
        }

        static Vector3 Inside(Vector3 p, float r) { Vector2 at = Random.insideUnitCircle * r; return new Vector3(p.x + at.x, 0.1f, p.z + at.y); }

        public void Clear()
        {
            foreach (Thing t in live.Values) Give(t);
            foreach (Thing t in spikes) Give(t);
            foreach (Mark m in marks) { m.Obj.SetActive(false); oldMarks.Push(m); }
            foreach (LineRenderer l in bolts) l.enabled = false;
            live.Clear(); spikes.Clear(); marks.Clear(); Numbers.Clear();
            bullets.Clear();
            Dust.Clear();
            flash.intensity = 0;
            Shake = 0;
        }
    }
}
