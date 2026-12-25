using System.Collections.Generic;
using UnityEngine;

namespace RuneTrap
{
    // Builds chunky low-poly scenery and props in code. Everything in one builder becomes one mesh, so a whole arena is a single draw call.
    public class MeshBuilder
    {
        readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();
        public Matrix4x4 At = Matrix4x4.identity;
        public Color Color = Color.white;
        public bool FlatUv;                 // flowing water: the same texture point everywhere, so the shader draws no round edge
        public bool Any { get { return tris.Count > 0; } }
        System.Random rng = new System.Random(1);

        public MeshBuilder Seed(int s) { rng = new System.Random(s); return this; }
        public float Rand(float a, float b) { return a + (b - a) * (float)rng.NextDouble(); }
        public void Move(Vector3 pos, float turn = 0, float size = 1) { At = Matrix4x4.TRS(pos, Quaternion.Euler(0, turn, 0), Vector3.one * size); }
        public void Move(Vector3 pos, Quaternion turn, Vector3 size) { At = Matrix4x4.TRS(pos, turn, size); }

        public void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            a = At.MultiplyPoint3x4(a); b = At.MultiplyPoint3x4(b); c = At.MultiplyPoint3x4(c);
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i = points.Count;
            points.Add(a); points.Add(b); points.Add(c);
            for (int k = 0; k < 3; k++) { normals.Add(n); colors.Add(Color); tris.Add(i + k); }
            if (FlatUv) { for (int k = 0; k < 3; k++) uvs.Add(new Vector2(0.5f, 0.5f)); return; }
            uvs.Add(new Vector2(a.x, a.z + a.y)); uvs.Add(new Vector2(b.x, b.z + b.y)); uvs.Add(new Vector2(c.x, c.z + c.y));
        }

        public bool SheetUv;                // every quad shows the whole texture, "up" from a to b
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Tri(a, b, c); Tri(a, c, d);
            if (!SheetUv) return;
            int n = uvs.Count - 6;
            uvs[n] = uvs[n + 3] = new Vector2(0, 0); uvs[n + 1] = new Vector2(0, 1); uvs[n + 2] = uvs[n + 4] = new Vector2(1, 1); uvs[n + 5] = new Vector2(1, 0);
        }
        public void Both(Vector3 a, Vector3 b, Vector3 c) { Tri(a, b, c); Tri(a, c, b); }

        // taper: size of the top compared to the bottom
        public void Box(Vector3 c, Vector3 s, float taper = 1)
        {
            float x = s.x / 2, y = s.y / 2, z = s.z / 2, tx = x * taper, tz = z * taper;
            Vector3 p0 = c + new Vector3(-x, -y, -z), p1 = c + new Vector3(x, -y, -z), p2 = c + new Vector3(x, -y, z), p3 = c + new Vector3(-x, -y, z);
            Vector3 q0 = c + new Vector3(-tx, y, -tz), q1 = c + new Vector3(tx, y, -tz), q2 = c + new Vector3(tx, y, tz), q3 = c + new Vector3(-tx, y, tz);
            Quad(q0, q3, q2, q1); Quad(p0, p1, p2, p3); Quad(p0, q0, q1, p1); Quad(p1, q1, q2, p2); Quad(p2, q2, q3, p3); Quad(p3, q3, q0, p0);
        }

        // A tube along y with any number of sides. r1 = 0 makes a cone.
        public void Tube(Vector3 bottom, float height, float r0, float r1, int sides = 7, float wobble = 0)
        {
            var a = new Vector3[sides]; var b = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float t = i * Mathf.PI * 2 / sides, k = 1 + Rand(-wobble, wobble);
                var d = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t));
                a[i] = bottom + d * (r0 * k);
                b[i] = bottom + Vector3.up * height + d * (r1 * k);
            }
            Vector3 top = bottom + Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                if (r1 > 0) { Quad(a[i], b[i], b[j], a[j]); Tri(top, b[j], b[i]); }
                else Tri(a[i], top, a[j]);
                Tri(bottom, a[i], a[j]);
            }
        }

        public void Crystal(Vector3 pos, float height, float radius, Vector3 lean)
        {
            const int n = 6;
            for (int i = 0; i < n; i++)
            {
                float t0 = i * Mathf.PI * 2 / n, t1 = (i + 1) * Mathf.PI * 2 / n;
                Vector3 a = pos + new Vector3(Mathf.Cos(t0), 0, Mathf.Sin(t0)) * radius * 0.7f, b = pos + new Vector3(Mathf.Cos(t1), 0, Mathf.Sin(t1)) * radius * 0.7f;
                Vector3 mid = lean * 0.65f + Vector3.up * height * 0.65f;
                Vector3 c = pos + mid + (a - pos) * 1.4f, d = pos + mid + (b - pos) * 1.4f, top = pos + lean + Vector3.up * height;
                Quad(a, c, d, b); Tri(c, top, d);
            }
        }

        // An uneven stone.
        public void Rock(Vector3 pos, Vector3 size, float rough = 0.25f)
        {
            const int rings = 4, sides = 7;
            var p = new Vector3[rings + 1, sides];
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    float v = Mathf.PI * r / rings, u = Mathf.PI * 2 * s / sides, k = r == 0 || r == rings ? 1 : 1 + Rand(-rough, rough);
                    p[r, s] = pos + Vector3.Scale(new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u)) * k, size * 0.5f);
                }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int n = (s + 1) % sides;
                    if (r > 0) Tri(p[r, s], p[r, n], p[r + 1, n]);
                    if (r < rings - 1) Tri(p[r, s], p[r + 1, n], p[r + 1, s]);
                }
        }

        public void Disc(Vector3 c, float radius, int sides = 40)
        {
            for (int i = 0; i < sides; i++)
            {
                float t0 = i * Mathf.PI * 2 / sides, t1 = (i + 1) * Mathf.PI * 2 / sides;
                Tri(c, c + new Vector3(Mathf.Cos(t1), 0, Mathf.Sin(t1)) * radius, c + new Vector3(Mathf.Cos(t0), 0, Mathf.Sin(t0)) * radius);
            }
        }

        public void Blade(Vector3 pos, float height, float width, float turn, float lean)
        {
            Vector3 side = Quaternion.Euler(0, turn, 0) * Vector3.right * width, top = pos + Vector3.up * height + Quaternion.Euler(0, turn, 0) * Vector3.forward * lean;
            Both(pos - side, top, pos + side);
        }

        // A ring lying on the ground plane.
        public void Hoop(Vector3 c, float radius, float width, float height, int sides = 28)
        {
            for (int i = 0; i < sides; i++)
            {
                float t0 = i * Mathf.PI * 2 / sides, t1 = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 a = new Vector3(Mathf.Cos(t0), 0, Mathf.Sin(t0)), b = new Vector3(Mathf.Cos(t1), 0, Mathf.Sin(t1)), up = Vector3.up * height;
                Vector3 a0 = c + a * radius, a1 = c + a * (radius + width), b0 = c + b * radius, b1 = c + b * (radius + width);
                Quad(a0 + up, b0 + up, b1 + up, a1 + up); Quad(a1, a1 + up, b1 + up, b1); Quad(b0, b0 + up, a0 + up, a0);
            }
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name, indexFormat = points.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            if (Look.Linear) for (int i = 0; i < colors.Count; i++) colors[i] = colors[i].linear;       // Unity converts material colours, but not these
            m.SetVertices(points); m.SetNormals(normals); m.SetColors(colors); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    // Meshes that are used again and again.
    public static class Shapes
    {
        static readonly Dictionary<string, Mesh> made = new Dictionary<string, Mesh>();

        public static Mesh Get(string name)
        {
            Mesh m;
            if (made.TryGetValue(name, out m) && m != null) return m;
            var b = new MeshBuilder().Seed(name.Length * 31 + name[0]);
            Make(name, b);
            return made[name] = b.Build(name);
        }

        static readonly Color Wood = new Color(0.45f, 0.3f, 0.18f), Steel = new Color(0.75f, 0.8f, 0.9f), Bone = new Color(0.9f, 0.86f, 0.74f), Gold = new Color(0.96f, 0.76f, 0.36f), Dark = new Color(0.22f, 0.2f, 0.26f);

        static void Make(string name, MeshBuilder b)
        {
            Quaternion ahead = Quaternion.Euler(90, 0, 0);      // turns "up" into "forward"
            switch (name)
            {
                case "arrow":
                    b.Move(Vector3.zero, ahead, Vector3.one);
                    b.Color = Wood; b.Tube(new Vector3(0, -0.45f, 0), 0.8f, 0.022f, 0.022f, 5);
                    b.Color = Steel; b.Tube(new Vector3(0, 0.33f, 0), 0.2f, 0.07f, 0, 4);
                    b.Color = Color.white;
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 d = Quaternion.Euler(0, i * 120, 0) * Vector3.right * 0.1f;
                        b.Both(new Vector3(0, -0.45f, 0), new Vector3(0, -0.22f, 0), new Vector3(0, -0.5f, 0) + d);
                    }
                    break;
                case "hook":
                    b.Move(Vector3.zero, ahead, Vector3.one);
                    b.Color = Steel; b.Tube(new Vector3(0, -0.3f, 0), 0.5f, 0.05f, 0.05f, 6);
                    for (int i = 0; i < 3; i++) { Vector3 d = Quaternion.Euler(0, i * 120, 0) * Vector3.right; b.Both(new Vector3(0, 0.25f, 0), d * 0.3f, new Vector3(0, 0.1f, 0)); b.Both(d * 0.3f, d * 0.34f - Vector3.up * 0.15f, new Vector3(0, 0.1f, 0)); }
                    break;
                case "ice":
                    b.Move(Vector3.zero, ahead, Vector3.one);
                    b.Color = new Color(0.75f, 0.95f, 1f);
                    b.Crystal(new Vector3(0, -0.35f, 0), 0.9f, 0.16f, Vector3.zero);
                    b.Crystal(new Vector3(0.1f, -0.35f, 0), 0.5f, 0.1f, new Vector3(0.12f, 0, 0));
                    b.Crystal(new Vector3(-0.1f, -0.35f, 0.05f), 0.45f, 0.1f, new Vector3(-0.12f, 0, 0.05f));
                    break;
                case "spike":
                    b.Color = new Color(0.7f, 0.92f, 1f);
                    for (int i = 0; i < 5; i++) { Vector3 d = Quaternion.Euler(0, i * 72, 0) * Vector3.forward; b.Crystal(d * 0.25f, i == 0 ? 1.6f : b.Rand(0.8f, 1.3f), 0.2f, d * 0.25f); }
                    break;
                case "rock": b.Color = new Color(0.36f, 0.28f, 0.26f); b.Rock(Vector3.zero, Vector3.one, 0.3f); break;
                case "ember": b.Color = Color.white; b.Rock(Vector3.zero, Vector3.one, 0.18f); break;
                case "wall":
                    b.Color = new Color(0.42f, 0.4f, 0.5f);
                    b.Box(new Vector3(0, 0.75f, 0), new Vector3(0.92f, 1.5f, 0.62f), 0.86f);
                    b.Color = new Color(0.52f, 0.5f, 0.62f); b.Box(new Vector3(0, 1.58f, 0), new Vector3(0.88f, 0.18f, 0.62f), 0.9f);
                    b.Color = new Color(0.32f, 0.3f, 0.4f); b.Box(new Vector3(0, 0.1f, 0), new Vector3(1.02f, 0.2f, 0.76f));
                    break;
                case "shield":          // one panel of the Citadel
                    b.Color = Color.white;
                    b.Quad(new Vector3(-0.35f, 0.3f, 0), new Vector3(-0.42f, 1.5f, 0), new Vector3(0.42f, 1.5f, 0), new Vector3(0.35f, 0.3f, 0));
                    b.Tri(new Vector3(-0.35f, 0.3f, 0), new Vector3(0.35f, 0.3f, 0), new Vector3(0, -0.05f, 0));
                    break;
                case "jaws":
                    b.Color = Steel;
                    for (int i = 0; i < 10; i++) { Vector3 d = Quaternion.Euler(0, i * 36, 0) * Vector3.forward; b.Move(d * 0.55f, i * 36); b.Tube(Vector3.zero, 0.28f, 0.07f, 0, 4); }
                    b.At = Matrix4x4.identity; b.Color = Dark; b.Hoop(Vector3.zero, 0.5f, 0.12f, 0.07f, 16);
                    break;
                case "totem":
                    b.Color = Wood; b.Tube(Vector3.zero, 1.5f, 0.26f, 0.2f, 6);
                    b.Color = new Color(0.62f, 0.42f, 0.24f); b.Box(new Vector3(0, 0.55f, 0.06f), new Vector3(0.62f, 0.42f, 0.5f), 0.85f); b.Box(new Vector3(0, 1.12f, 0.06f), new Vector3(0.54f, 0.4f, 0.46f), 0.8f);
                    b.Color = new Color(0.4f, 1f, 0.85f);
                    foreach (float y in new[] { 0.6f, 1.17f }) { b.Box(new Vector3(-0.13f, y, 0.3f), new Vector3(0.1f, 0.1f, 0.06f)); b.Box(new Vector3(0.13f, y, 0.3f), new Vector3(0.1f, 0.1f, 0.06f)); }
                    b.Color = Bone; b.Both(new Vector3(-0.2f, 1.2f, 0), new Vector3(-0.75f, 1.65f, 0), new Vector3(-0.2f, 1.42f, 0)); b.Both(new Vector3(0.2f, 1.2f, 0), new Vector3(0.75f, 1.65f, 0), new Vector3(0.2f, 1.42f, 0));
                    break;
                case "crystal":
                    b.Color = new Color(0.6f, 0.88f, 1f); b.Crystal(new Vector3(0, 0.35f, 0), 2.1f, 0.42f, Vector3.zero);
                    for (int i = 0; i < 4; i++) { Vector3 d = Quaternion.Euler(0, 45 + i * 90, 0) * Vector3.forward; b.Crystal(d * 0.42f + Vector3.up * 0.2f, 0.9f, 0.18f, d * 0.3f); }
                    b.Color = new Color(0.4f, 0.42f, 0.5f); b.Tube(Vector3.zero, 0.35f, 0.85f, 0.7f, 8);
                    break;
                case "cart":
                    b.Color = Wood; b.Box(new Vector3(0, 0.6f, 0), new Vector3(1.1f, 0.35f, 1.6f), 1.1f);
                    b.Color = new Color(0.35f, 0.55f, 0.8f); b.Tube(new Vector3(-0.22f, 0.75f, 0.35f), 0.7f, 0.27f, 0.27f, 8); b.Tube(new Vector3(0.22f, 0.75f, -0.3f), 0.7f, 0.27f, 0.27f, 8);
                    b.Color = Dark;
                    foreach (float x in new[] { -0.62f, 0.62f }) { b.Move(new Vector3(x, 0.38f, 0), Quaternion.Euler(0, 0, 90), Vector3.one); b.Hoop(Vector3.zero, 0.26f, 0.1f, 0.08f, 12); }
                    break;
                case "root":
                    b.Color = new Color(0.36f, 0.42f, 0.2f);
                    for (int i = 0; i < 6; i++) { b.Move(Vector3.zero, Quaternion.Euler(b.Rand(12, 34), i * 60, 0), Vector3.one); b.Tube(Vector3.zero, b.Rand(1f, 1.7f), 0.17f, 0.02f, 5, 0.2f); }
                    b.Move(Vector3.zero); b.Color = new Color(0.6f, 1f, 0.4f); b.Rock(new Vector3(0, 0.75f, 0), Vector3.one * 0.55f, 0.15f);
                    break;
                case "portal":
                    b.Color = Dark;
                    for (int i = 0; i < 14; i++)
                    {
                        float t = i * Mathf.PI * 2 / 14;
                        b.Move(new Vector3(Mathf.Cos(t) * 1.15f, 1.45f + Mathf.Sin(t) * 1.4f, 0), Quaternion.Euler(0, 0, t * Mathf.Rad2Deg), Vector3.one);
                        b.Box(Vector3.zero, new Vector3(b.Rand(0.3f, 0.45f), 0.62f, 0.45f), 0.9f);
                    }
                    break;
                case "hammer":
                    b.Color = Wood; b.Tube(new Vector3(0, -0.5f, 0), 1.6f, 0.05f, 0.05f, 6);
                    b.Color = new Color(0.5f, 0.52f, 0.6f); b.Box(new Vector3(0, 1.1f, 0), new Vector3(0.42f, 0.42f, 0.85f)); b.Color = Gold; b.Box(new Vector3(0, 1.1f, 0), new Vector3(0.46f, 0.46f, 0.16f));
                    break;
                case "staff":
                    b.Color = Wood; b.Tube(new Vector3(0, -0.7f, 0), 1.7f, 0.04f, 0.045f, 6);
                    b.Color = Dark; for (int i = 0; i < 3; i++) { b.Move(new Vector3(0, 1f, 0), Quaternion.Euler(22, i * 120, 0), Vector3.one); b.Tube(Vector3.zero, 0.4f, 0.045f, 0, 4); }
                    b.Move(Vector3.zero); b.Color = new Color(1f, 0.6f, 0.2f); b.Rock(new Vector3(0, 1.22f, 0), Vector3.one * 0.26f, 0.1f);
                    break;
                case "daggers": b.Color = Steel; b.Box(new Vector3(0, 0.4f, 0), new Vector3(0.05f, 0.6f, 0.14f), 0.15f); b.Color = Gold; b.Box(new Vector3(0, 0.1f, 0), new Vector3(0.08f, 0.06f, 0.26f)); break;
                case "crown":
                    b.Color = Gold; b.Hoop(Vector3.zero, 0.2f, 0.04f, 0.1f, 14);
                    for (int i = 0; i < 7; i++) { Vector3 d = Quaternion.Euler(0, i * 51.4f, 0) * Vector3.forward * 0.22f; b.Move(d + Vector3.up * 0.1f); b.Tube(Vector3.zero, i % 2 == 0 ? 0.2f : 0.12f, 0.045f, 0, 4); }
                    break;
                case "regent":
                    b.Color = new Color(0.4f, 0.3f, 0.6f); b.Box(new Vector3(0, 0.95f, 0), new Vector3(0.07f, 1.6f, 0.26f), 0.4f);
                    b.Color = new Color(0.8f, 0.6f, 1f); b.Box(new Vector3(0, 0.95f, 0), new Vector3(0.1f, 1.4f, 0.06f), 0.5f); b.Color = Gold; b.Box(new Vector3(0, 0.13f, 0), new Vector3(0.12f, 0.1f, 0.6f)); b.Tube(new Vector3(0, -0.25f, 0), 0.4f, 0.04f, 0.04f, 6);
                    break;
                case "wing1":           // spirit: long feathers
                case "wing2":           // ember: ragged flames
                case "wing3":           // raven: layered
                    int feathers = name == "wing1" ? 6 : 7;
                    for (int i = 0; i < feathers; i++)
                    {
                        float t = i / (feathers - 1f), len = Mathf.Lerp(1.05f, 0.4f, t) * (name == "wing2" ? b.Rand(0.8f, 1.15f) : 1), up = Mathf.Lerp(70, -35, t) * Mathf.Deg2Rad;
                        Vector3 dir = new Vector3(Mathf.Cos(up), Mathf.Sin(up), 0), side = new Vector3(-dir.y, dir.x, 0) * (name == "wing3" ? 0.13f : 0.1f);
                        b.Color = Color.Lerp(Color.white, new Color(0.6f, 0.6f, 0.7f), t);
                        b.Both(dir * 0.1f - side * 0.4f, dir * (len * 0.6f) + side, dir * len); b.Both(dir * 0.1f - side * 0.4f, dir * len, dir * (len * 0.55f) - side);
                    }
                    break;
                case "pedestal":
                    b.Color = new Color(0.34f, 0.38f, 0.5f); b.Tube(Vector3.zero, 0.18f, 1.75f, 1.6f, 12); b.Color = new Color(0.44f, 0.48f, 0.62f); b.Tube(new Vector3(0, 0.18f, 0), 0.12f, 1.45f, 1.35f, 12);
                    b.Color = Gold; b.Hoop(new Vector3(0, 0.3f, 0), 1.12f, 0.07f, 0.02f, 32);
                    break;
                case "warbell":
                    b.Color = Gold; b.Tube(new Vector3(0, -0.55f, 0), 0.22f, 0.66f, 0.5f, 12); b.Tube(new Vector3(0, -0.33f, 0), 0.62f, 0.5f, 0.3f, 12); b.Tube(new Vector3(0, 0.29f, 0), 0.16f, 0.3f, 0.12f, 12); b.Hoop(new Vector3(0, -0.4f, 0), 0.56f, 0.06f, 0.07f, 12);
                    b.Color = Dark; b.Tube(new Vector3(0, 0.44f, 0), 0.2f, 0.06f, 0.06f, 6); b.Rock(new Vector3(0, -0.62f, 0), Vector3.one * 0.24f, 0.05f);
                    b.Color = new Color(1f, 0.95f, 0.8f, 0); b.Hoop(new Vector3(0, -0.12f, 0), 0.42f, 0.05f, 0.09f, 12);
                    break;
                case "runestone":
                    b.Color = new Color(0.92f, 0.95f, 1f, 0); b.Crystal(new Vector3(0, -0.6f, 0), 1.3f, 0.36f, Vector3.zero);
                    b.Color = Dark; for (int i = 0; i < 3; i++) { b.Move(Vector3.zero, Quaternion.Euler(0, i * 120, 16), Vector3.one); b.Hoop(new Vector3(0, -0.04f, 0), 0.62f, 0.07f, 0.08f, 18); }
                    break;
                case "beam":            // a column of light made of two crossed sheets
                    b.Color = Color.white; b.SheetUv = true;
                    b.Quad(new Vector3(-0.45f, 0, 0), new Vector3(-0.45f, 8, 0), new Vector3(0.45f, 8, 0), new Vector3(0.45f, 0, 0));
                    b.Quad(new Vector3(0, 0, -0.45f), new Vector3(0, 8, -0.45f), new Vector3(0, 8, 0.45f), new Vector3(0, 0, 0.45f));
                    break;
                case "health":
                    b.Color = new Color(0.4f, 1f, 0.62f, 0); b.Box(Vector3.zero, new Vector3(0.62f, 0.2f, 0.18f)); b.Box(Vector3.zero, new Vector3(0.2f, 0.62f, 0.18f));
                    b.Color = new Color(0.9f, 0.96f, 1f); b.Box(new Vector3(0, 0, 0), new Vector3(0.7f, 0.27f, 0.1f)); b.Box(new Vector3(0, 0, 0), new Vector3(0.27f, 0.7f, 0.1f));
                    break;
                default: b.Rock(Vector3.zero, Vector3.one); break;
            }
        }
    }
}
