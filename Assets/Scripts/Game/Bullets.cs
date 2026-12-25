using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // All flying bullets in one mesh, so two hundred of them cost one draw call and no objects.
    public class Bullets
    {
        struct One { public int Id; public Vector3 Pos, Speed; public Color Color; public float Long, Wide, Life; }
        const int Most = 400;
        readonly Mesh mesh = new Mesh { name = "Bullets" };
        // Two sheets per bullet: a coloured body and a bright core, readable on snow and in the dark.
        readonly Vector3[] points = new Vector3[Most * 8];
        readonly Color[] colors = new Color[Most * 8];
        readonly GameObject view;
        List<One> now = new List<One>(), before = new List<One>();
        readonly HashSet<int> alive = new HashSet<int>();
        float since;
        int drawn;

        public Bullets(Transform parent)
        {
            mesh.MarkDynamic();
            var uv = new Vector2[Most * 8];
            var tris = new int[Most * 12];
            for (int i = 0; i < Most * 2; i++)
            {
                int v = i * 4, k = i * 6;
                uv[v] = new Vector2(0, 0); uv[v + 1] = new Vector2(1, 0); uv[v + 2] = new Vector2(0, 1); uv[v + 3] = new Vector2(1, 1);
                tris[k] = v; tris[k + 1] = v + 2; tris[k + 2] = v + 1; tris[k + 3] = v + 1; tris[k + 4] = v + 2; tris[k + 5] = v + 3;
            }
            mesh.vertices = points; mesh.uv = uv; mesh.colors = colors; mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 300);
            view = Look.Mesh("Bullets", mesh, Look.Clear(Color.white, Art.Streak), parent);
            var r = view.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // Your own bullets are bright, friends shoot blue, enemies red. The gun adds a little of its own colour.
        public static Color ColorOf(GunDef g, bool own, bool mine)
        {
            Color c = Color.Lerp(own ? new Color(0.9f, 0.97f, 1f) : mine ? new Color(0.25f, 0.62f, 1f) : new Color(1f, 0.3f, 0.16f), GunArt.Glow(g.Id), own ? 0.45f : 0.2f);
            c.a = own ? 1 : 0.9f;
            return c;
        }

        static Color Shown(Color c) { return Look.Linear ? c.linear : c; }

        // After every tick. Calls puff for bullets that ended.
        public void Sync(Duel d, System.Action<Vector3, Color> puff)
        {
            List<One> old = before; before = now; now = old;
            now.Clear();
            alive.Clear();
            since = 0;
            foreach (Shot s in d.Shots)
            {
                if (s.Gun == null) continue;
                alive.Add(s.Id);
                if (now.Count >= Most) continue;
                Fighter f = d.Find(s.Owner);
                float speed = s.Vel.Len;
                now.Add(new One
                {
                    Id = s.Id, Pos = new Vector3(s.Pos.X, 1.0f, s.Pos.Z), Speed = new Vector3(s.Vel.X, 0, s.Vel.Z), Life = s.Life, Color = Shown(ColorOf(s.Gun, s.Owner == 0, f != null && f.Team == 0)),
                    Long = s.Gun.Kind == GunKind.Rail ? 3.4f : Mathf.Clamp(speed * 0.035f, 0.6f, 1.5f), Wide = s.Gun.Kind == GunKind.Rail ? 0.24f : 0.08f + s.Gun.Size * (s.Gun.Kind == GunKind.Pellets ? 0.7f : 0.9f)
                });
            }
            int shown = 0;
            foreach (One b in before) if (!alive.Contains(b.Id) && b.Life > 0.05f && shown++ < 14) puff(b.Pos + b.Speed * (Duel.Tick * 0.6f), Look.Linear ? b.Color.gamma : b.Color);
        }

        public void Draw(bool moving, Vector3 eye)
        {
            if (moving) since = Mathf.Min(since + Time.deltaTime, Duel.Tick * 1.5f);
            int n = now.Count;
            for (int i = 0; i < n; i++)
            {
                One b = now[i];
                Vector3 head = b.Pos + b.Speed * since, dir = b.Speed.normalized, side = Vector3.Cross(dir, eye).normalized * b.Wide, tail = head - dir * b.Long;
                int v = i * 8;
                points[v] = tail - side; points[v + 1] = tail + side; points[v + 2] = head - side; points[v + 3] = head + side;
                side *= 0.45f; tail = Vector3.Lerp(tail, head, 0.35f);
                points[v + 4] = tail - side; points[v + 5] = tail + side; points[v + 6] = head - side; points[v + 7] = head + side;
                Color core = Color.Lerp(b.Color, Color.white, 0.75f);
                for (int k = 0; k < 4; k++) { colors[v + k] = b.Color; colors[v + 4 + k] = core; }
            }
            for (int i = n; i < drawn; i++) for (int k = 0; k < 8; k++) points[i * 8 + k] = Vector3.zero;
            if (n == 0 && drawn == 0) return;
            drawn = n;
            mesh.vertices = points;
            mesh.colors = colors;
        }

        public void Clear() { now.Clear(); before.Clear(); Draw(false, Vector3.up); }
    }
}
