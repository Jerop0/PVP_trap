using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using Kind = RuneTrap.Particles.Kind;

namespace RuneTrap
{
    // Muzzle fire, tracers, bullet holes, blood, explosions, smoke and fire. Everything appears at the exact point the rules calculated.
    public class Effects
    {
        public readonly Particles Dust = new Particles();
        class Mark { public GameObject G; public float Left, Total; public Material M; public bool Grows; public Vector3 Speed; public float Size; }
        readonly List<Mark> marks = new List<Mark>();
        class Tracer { public LineRenderer L; public Vector3 From, To; public float T, Time; }
        readonly List<Tracer> tracers = new List<Tracer>(); readonly Stack<LineRenderer> free = new Stack<LineRenderer>();
        readonly GameObject[] holes = new GameObject[70]; int nextHole;
        readonly Light flash; float flashLeft;
        readonly Dictionary<int, GameObject> flying = new Dictionary<int, GameObject>(), deploys = new Dictionary<int, GameObject>();
        readonly Dictionary<int, GameObject> zones = new Dictionary<int, GameObject>();
        readonly Material hole, blood, tracerMat; readonly List<int> gone = new List<int>();
        public Vector3 Wind;

        public Effects()
        {
            hole = Look.Clear(Color.white, Art.Hole); blood = Look.Clear(new Color(0.30f, 0.015f, 0.01f, 0.85f), Art.Splat); tracerMat = Look.Glow(Color.white, Art.Soft);
            flash = new GameObject("Flash light").AddComponent<Light>(); flash.type = LightType.Point; flash.range = 7; flash.color = new Color(1, 0.8f, 0.5f); flash.intensity = 0; Object.DontDestroyOnLoad(flash.gameObject);
        }

        static Vector3 P(V3 v) { return new Vector3(v.X, v.Y, v.Z); }

        // ---------------- shots ----------------

        public void Fire(Vector3 muzzle, Vector3 dir, Weapon w, bool own)
        {
            float s = w.Kind == Core.Kind.Shotgun || w.Kind == Core.Kind.Sniper ? 1.05f : w.Kind == Core.Kind.Pistol ? 0.5f : 0.75f;
            Dust.One(Kind.Muzzle, muzzle + dir * 0.10f, Vector3.zero, new Color(1, 0.8f, 0.45f, 1), s * Random.Range(0.8f, 1.2f), 0.055f);
            Dust.One(Kind.Glow, muzzle + dir * 0.05f, Vector3.zero, new Color(1, 0.6f, 0.25f, 0.55f), s * 1.6f, 0.05f);
            if (Particles.Now(1000)) Dust.One(Kind.Smoke, muzzle + dir * 0.15f, dir * 0.8f + Vector3.up * 0.3f, new Color(0.75f, 0.75f, 0.75f, 0.16f), 0.3f, 0.6f);
            flash.transform.position = muzzle; flash.intensity = own ? 1.6f : 1; flashLeft = 0.05f;
        }

        // The brass that flies out.
        public void Case(Vector3 at, Vector3 right) { Dust.One(Kind.Shard, at, right * Random.Range(1.6f, 2.6f) + Vector3.up * Random.Range(1, 1.8f), new Color(0.95f, 0.72f, 0.3f, 1), 0.045f, 0.7f); }

        public void Trace(Vector3 from, Vector3 to, bool own)
        {
            float d = Vector3.Distance(from, to);
            if (d < 3) return;
            LineRenderer l = free.Count > 0 ? free.Pop() : Line();
            l.gameObject.SetActive(true); l.startColor = new Color(1, 0.85f, 0.55f, 0); l.endColor = new Color(1, 0.88f, 0.6f, own ? 0.55f : 0.9f); l.widthMultiplier = own ? 0.022f : 0.032f;
            tracers.Add(new Tracer { L = l, From = from, To = to, T = 0, Time = d / 240f + 0.02f });
        }
        LineRenderer Line() { var g = new GameObject("Tracer"); Object.DontDestroyOnLoad(g); LineRenderer l = g.AddComponent<LineRenderer>(); l.positionCount = 2; l.sharedMaterial = tracerMat; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.receiveShadows = false; return l; }

        // Exactly where the bullet ended.
        public void Impact(Struck k, Vector3 dir)
        {
            if (!k.Any) return;
            Vector3 p = P(k.Pos), n = P(k.Normal);
            if (k.Stuff == Stuff.Body) { Bleed(p, dir, 0.4f); return; }
            bool metal = k.Stuff == Stuff.Metal || k.Stuff == Stuff.Container || k.Stuff == Stuff.Rust, wood = k.Stuff == Stuff.Crate || k.Stuff == Stuff.Wood;
            Color c = metal ? new Color(0.5f, 0.5f, 0.5f) : wood ? new Color(0.62f, 0.47f, 0.3f) : k.Stuff == Stuff.Snow ? Color.white : k.Stuff == Stuff.Brick ? new Color(0.6f, 0.42f, 0.35f) : new Color(0.72f, 0.67f, 0.58f);
            for (int i = 0; i < 3; i++) Dust.One(Kind.Smoke, p + n * 0.05f, n * Random.Range(0.6f, 1.7f) + Random.insideUnitSphere * 0.4f, new Color(c.r, c.g, c.b, 0.42f), Random.Range(0.16f, 0.34f), Random.Range(0.35f, 0.7f));
            if (metal) Dust.Burst(Kind.Spark, p, 6, new Color(1, 0.8f, 0.45f), 4.5f, 0.09f, 0.22f, 0, 0.02f);
            else for (int i = 0; i < 4; i++) Dust.One(Kind.Shard, p, n * Random.Range(1, 3f) + Random.insideUnitSphere * 1.2f, new Color(c.r * 0.8f, c.g * 0.8f, c.b * 0.8f, 1), 0.05f, 0.5f);
            GameObject h = holes[nextHole];
            if (h == null) { h = holes[nextHole] = Look.Decal("Decal", hole); Object.DontDestroyOnLoad(h); }
            nextHole = (nextHole + 1) % holes.Length;
            h.SetActive(true); h.transform.position = p + n * 0.006f; h.transform.rotation = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, Random.Range(0, 360), 0); h.transform.localScale = Vector3.one * Random.Range(0.045f, 0.065f);
        }

        // On the body, at the spot that was hit.
        public void Bleed(Vector3 p, Vector3 dir, float much)
        {
            for (int i = 0; i < 5; i++) Dust.One(Kind.Smoke, p, -dir * Random.Range(0.3f, 1.2f) + Random.insideUnitSphere * 0.6f, new Color(0.42f, 0.02f, 0.015f, 0.55f), Random.Range(0.1f, 0.22f) * (0.8f + much), Random.Range(0.2f, 0.42f));
            for (int i = 0; i < 7; i++) Dust.One(Kind.Shard, p, dir * Random.Range(0.5f, 3) + Random.insideUnitSphere * 1.6f + Vector3.up * 0.6f, new Color(0.36f, 0.01f, 0.01f, 1), Random.Range(0.025f, 0.05f), 0.55f);
        }
        public void Pool(Vector3 feet) { Add(blood, feet + Vector3.up * 0.016f, 0.55f, 12, true); }

        void Add(Material shared, Vector3 at, float size, float time, bool grows)
        {
            var m = new Material(shared.shader) { color = shared.color, mainTexture = shared.mainTexture };
            GameObject g = Look.Decal("Mark", m); Object.DontDestroyOnLoad(g); g.transform.position = at; g.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360), 0); g.transform.localScale = Vector3.one * (grows ? 0.1f : size);
            marks.Add(new Mark { G = g, M = m, Left = time, Total = time, Grows = grows, Size = size });
        }

        // ---------------- explosions ----------------

        public void Blast(Vector3 p, float radius, string kind)
        {
            if (kind == "flash") { Dust.One(Kind.Glow, p, Vector3.zero, new Color(1, 1, 1, 1), 9, 0.18f); Dust.Burst(Kind.Spark, p, 18, Color.white, 7, 0.16f, 0.3f, 0); flash.transform.position = p + Vector3.up * 0.5f; flash.intensity = 6; flashLeft = 0.12f; return; }
            if (kind == "smoke") { for (int i = 0; i < 26; i++) Dust.One(Kind.Smoke, p + Vector3.up * 0.3f, Random.onUnitSphere * Random.Range(1, 3.4f), new Color(0.82f, 0.83f, 0.84f, 0.8f), Random.Range(1.2f, 2.4f), Random.Range(1.2f, 2.4f)); return; }
            if (kind == "molotov") { Dust.Burst(Kind.Flame, p, 40, new Color(1, 0.55f, 0.15f), 3.5f, 0.9f, 0.7f, 0.6f, 0.4f); flash.transform.position = p + Vector3.up; flash.intensity = 4; flashLeft = 0.2f; return; }
            Dust.One(Kind.Glow, p + Vector3.up * 0.5f, Vector3.zero, new Color(1, 0.75f, 0.4f, 1), radius * 2.1f, 0.12f);
            Dust.Burst(Kind.Flame, p + Vector3.up * 0.4f, 26, new Color(1, 0.55f, 0.18f), 7, 1.5f, 0.42f, 0.2f, 0.5f);
            for (int i = 0; i < 20; i++) Dust.One(Kind.Smoke, p + Vector3.up * 0.4f + Random.insideUnitSphere * 0.8f, Random.onUnitSphere * Random.Range(1, 5f) + Vector3.up * 1.6f, new Color(0.17f, 0.16f, 0.15f, 0.8f), Random.Range(1.1f, 2.3f), Random.Range(0.9f, 2));
            Dust.Burst(Kind.Spark, p + Vector3.up * 0.3f, 26, new Color(1, 0.7f, 0.3f), 13, 0.18f, 0.6f, 0.1f);
            for (int i = 0; i < 16; i++) Dust.One(Kind.Shard, p + Vector3.up * 0.2f, Random.onUnitSphere * 7 + Vector3.up * 5, new Color(0.25f, 0.22f, 0.19f, 1), Random.Range(0.06f, 0.16f), 1.2f);
            flash.transform.position = p + Vector3.up; flash.intensity = 7; flashLeft = 0.16f;
            var m = Look.Clear(new Color(0.05f, 0.045f, 0.04f, 0.75f), Art.Scorch); Add(m, p + Vector3.up * 0.018f, radius * 0.45f, 14, false); Object.Destroy(m);
        }

        // ---------------- things that stay for a while ----------------

        public void Sync(Fight f, int own, float dt)
        {
            Set(flying, f.Flying, x => x.Id, x => { ModelFile.Gun g = ModelFile.OfGun(Weapons.All[x.Kind].Key); return Look.Mesh("Model", g.Near[0], Look.Paint(g.Skin, null, false)); }, (g, x) => { g.transform.position = Vector3.Lerp(g.transform.position, P(x.Pos), 1 - Mathf.Exp(-30 * dt)); if (!x.Rest) g.transform.Rotate(520 * dt, 260 * dt, 0); if (Weapons.All[x.Kind].Key == "molotov") Dust.One(Kind.Flame, g.transform.position + Vector3.up * 0.1f, Vector3.up * 0.5f, new Color(1, 0.6f, 0.2f, 1), 0.22f, 0.2f); });
            Set(deploys, f.Deploys, x => x.Id, x =>
            {
                ModelFile.Gun g = ModelFile.OfGun(x.Kind == DeployKind.Shield ? "shield" : x.Kind == DeployKind.Station ? "medkit" : "bomb"); GameObject o = Look.Mesh("Model", g.Near[0], Look.Paint(g.Skin, null, false));
                if (x.Kind == DeployKind.Mine) o.transform.localScale = Vector3.one * 0.7f; if (x.Kind == DeployKind.Station) o.transform.localScale = Vector3.one * 1.8f;
                return o;
            }, (g, x) =>
            {
                g.transform.position = P(x.Pos) + Vector3.up * (x.Kind == DeployKind.Shield ? 0.66f : x.Kind == DeployKind.Station ? 0.17f : 0.03f); g.transform.rotation = Quaternion.Euler(0, x.Yaw * Mathf.Rad2Deg + (x.Kind == DeployKind.Shield ? 90 : 0), 0);
                if (x.Kind == DeployKind.Station && Particles.Now(9)) Dust.Circle(Kind.Glow, P(x.Pos) + Vector3.up * 0.1f, 1.6f, 1, new Color(0.35f, 1, 0.55f, 0.7f), 1.1f, 0, 0.14f, 1);
                g.SetActive(x.Kind != DeployKind.Mine || x.Owner == own || f.Find(own) != null && !f.Solo && x.Team == f.Find(own).Team || (P(x.Pos) - Wind).sqrMagnitude < 49);
            });
            Set(zones, f.Zones, x => x.Id, x =>
            {
                if (x.Kind != ZoneKind.Strike) return new GameObject("Zone");
                GameObject g = Look.Decal("Decal", Look.Telegraph(new Color(1, 0.3f, 0.2f, 0.9f))); g.GetComponent<Renderer>().sharedMaterial.SetFloat("_Shape", 1); g.GetComponent<Renderer>().sharedMaterial.SetFloat("_Aspect", 2.4f); return g;
            }, (g, x) =>
            {
                Vector3 p = P(x.Pos);
                if (x.Kind == ZoneKind.Smoke) { for (int i = 0; i < 2; i++) if (Particles.Now(26)) { Vector2 o = Random.insideUnitCircle * x.Radius * 0.82f; float k = Mathf.Clamp01(x.Time / 2); Dust.One(Kind.Smoke, p + new Vector3(o.x, Random.Range(0.3f, 2.2f), o.y), new Vector3(Random.Range(-0.3f, 0.3f), 0.12f, Random.Range(-0.3f, 0.3f)), new Color(0.80f, 0.81f, 0.83f, 0.85f * k), Random.Range(2.4f, 3.8f), Random.Range(1.4f, 2.4f)); } }
                else if (x.Kind == ZoneKind.Burn) { for (int i = 0; i < 2; i++) if (Particles.Now(30)) { Vector2 o = Random.insideUnitCircle * x.Radius * 0.95f; Dust.One(Kind.Flame, p + new Vector3(o.x, 0.2f, o.y), Vector3.up * Random.Range(0.8f, 1.9f), new Color(1, 0.52f, 0.14f, 1), Random.Range(0.5f, 1), Random.Range(0.35f, 0.7f)); } if (Particles.Now(6)) Dust.One(Kind.Smoke, p + Vector3.up * 1.2f, Vector3.up * 1.4f, new Color(0.2f, 0.19f, 0.18f, 0.5f), 1.4f, 1.6f); }
                else { g.transform.position = p + Vector3.up * 0.05f; g.transform.rotation = Quaternion.LookRotation(P(x.Dir)); g.transform.localScale = new Vector3(4, 1, 9.6f); g.GetComponent<Renderer>().sharedMaterial.SetFloat("_Fill", Mathf.Clamp01(1 - (x.Time - 1.5f) / 2.2f)); }
            });
        }

        void Set<T>(Dictionary<int, GameObject> have, List<T> want, System.Func<T, int> id, System.Func<T, GameObject> make, System.Action<GameObject, T> move)
        {
            gone.Clear(); gone.AddRange(have.Keys);
            foreach (T x in want)
            {
                int i = id(x); GameObject g;
                if (!have.TryGetValue(i, out g)) { have[i] = g = make(x); if (x is Flying) g.transform.position = P((x as Flying).Pos); }
                gone.Remove(i); move(g, x);
            }
            foreach (int i in gone) { Look.Remove(have[i], true); have.Remove(i); }
        }

        public void Draw(float dt)
        {
            flashLeft -= dt; if (flashLeft <= 0 && flash.intensity > 0) flash.intensity = Mathf.MoveTowards(flash.intensity, 0, dt * 60);
            flash.enabled = flash.intensity > 0 && Settings.Quality >= Settings.Level.High;        // this light draws all it touches once more, too much for weak phones
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                Mark m = marks[i]; m.Left -= dt;
                if (m.Left <= 0) { Object.Destroy(m.M); Object.Destroy(m.G); marks.RemoveAt(i); continue; }
                if (m.Grows) m.G.transform.localScale = Vector3.one * Mathf.Lerp(0.1f, m.Size, 1 - Mathf.Exp(-(m.Total - m.Left) * 1.3f));
                Color c = m.M.color; c.a = Mathf.Min(c.a, m.Left * 0.4f); m.M.color = c;
            }
            for (int i = tracers.Count - 1; i >= 0; i--)
            {
                Tracer t = tracers[i]; t.T += dt; float k = t.T / t.Time, len = 7 / Mathf.Max(7, Vector3.Distance(t.From, t.To));
                if (k > 1 + len) { t.L.gameObject.SetActive(false); free.Push(t.L); tracers.RemoveAt(i); continue; }
                t.L.SetPosition(0, Vector3.Lerp(t.From, t.To, k - len)); t.L.SetPosition(1, Vector3.Lerp(t.From, t.To, k));
            }
        }

        public void Clear()
        {
            Dust.Clear(); foreach (Mark m in marks) { Object.Destroy(m.M); Object.Destroy(m.G); } marks.Clear();
            foreach (Tracer t in tracers) { t.L.gameObject.SetActive(false); free.Push(t.L); } tracers.Clear();
            foreach (GameObject h in holes) if (h != null) h.SetActive(false);
            foreach (Dictionary<int, GameObject> d in new[] { flying, deploys, zones }) { foreach (GameObject g in d.Values) Look.Remove(g, true); d.Clear(); }
            flash.intensity = 0;
        }
    }
}
