using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Gun models, built in code. The barrel points along +Z and the right hand holds the origin. Alpha 0 shines by itself.
    public static class GunArt
    {
        public class Model { public Mesh Mesh; public Vector3 Muzzle, Fore; public bool OneHand; }

        static readonly Model[] made = new Model[Guns.All.Length];
        static readonly Dictionary<int, Sprite> pictures = new Dictionary<int, Sprite>();
        static readonly Color Steel = new Color(0.66f, 0.71f, 0.8f), Dark = new Color(0.25f, 0.27f, 0.34f), Wood = new Color(0.5f, 0.32f, 0.19f), Brass = new Color(0.9f, 0.7f, 0.34f), Bone = new Color(0.86f, 0.82f, 0.72f);

        static readonly uint[] glows = { 0x66C8FF, 0xFFD84A, 0xFF9A3C, 0x7CF29A, 0xC08BFF, 0x5CF0FF, 0xFF6E50, 0xFF7A24, 0x58F0C8, 0xFFCF5A, 0xBFE0FF };
        public static Color Glow(int id) { return Look.Rgb(id >= 0 && id < glows.Length ? glows[id] : 0xFFFFFF); }
        static Color Shine(int id) { return Look.Rgb(glows[id], 0); }

        // A tube that points forward.
        static void Pipe(MeshBuilder b, float x, float y, float z, float length, float r0, float r1, int sides = 8)
        {
            b.Move(new Vector3(x, y, z), Quaternion.Euler(90, 0, 0), Vector3.one);
            b.Tube(Vector3.zero, length, r0, r1, sides);
            b.Move(Vector3.zero);
        }
        static void Grip(MeshBuilder b, Color c, float z = 0, float size = 1)
        {
            b.Move(new Vector3(0, -0.01f, z), Quaternion.Euler(-14, 0, 0), Vector3.one * size);
            b.Color = c;
            b.Box(new Vector3(0, -0.08f, 0), new Vector3(0.05f, 0.17f, 0.075f), 1.12f);
            b.Move(Vector3.zero);
        }

        public static Model Get(int id)
        {
            if (id < 0 || id >= made.Length) id = 0;
            if (made[id] != null && made[id].Mesh != null) return made[id];
            var m = new Model { Muzzle = new Vector3(0, 0.07f, 0.7f), Fore = new Vector3(-0.01f, 0.02f, 0.27f) };
            var b = new MeshBuilder().Seed(id + 5);
            Color shine = Shine(id);
            switch (id)
            {
                case Guns.Warden:
                    Grip(b, Wood);
                    b.Color = Wood; b.Box(new Vector3(0, 0.0f, -0.24f), new Vector3(0.06f, 0.13f, 0.24f), 0.95f);
                    b.Color = Dark; b.Box(new Vector3(0, 0.06f, -0.02f), new Vector3(0.08f, 0.12f, 0.36f)); b.Box(new Vector3(0, -0.08f, 0.12f), new Vector3(0.05f, 0.18f, 0.08f), 1.1f);
                    b.Color = Steel; b.Box(new Vector3(0, 0.07f, 0.26f), new Vector3(0.075f, 0.085f, 0.24f)); Pipe(b, 0, 0.07f, 0.36f, 0.3f, 0.026f, 0.026f);
                    b.Color = Brass; Pipe(b, 0, 0.07f, 0.6f, 0.06f, 0.04f, 0.046f); b.Box(new Vector3(0, 0.14f, 0.32f), new Vector3(0.02f, 0.05f, 0.03f));
                    b.Color = shine; b.Box(new Vector3(0, 0.075f, 0.16f), new Vector3(0.086f, 0.022f, 0.26f)); b.Box(new Vector3(0, 0.135f, -0.04f), new Vector3(0.03f, 0.03f, 0.12f));
                    break;
                case Guns.Wasp:
                    Grip(b, Dark); m.Muzzle.z = 0.5f; m.Fore = new Vector3(-0.01f, 0f, 0.22f);
                    b.Color = new Color(0.86f, 0.68f, 0.2f); b.Box(new Vector3(0, 0.065f, 0.04f), new Vector3(0.09f, 0.13f, 0.32f), 0.9f);
                    b.Color = Dark; b.Box(new Vector3(0, 0.05f, -0.2f), new Vector3(0.03f, 0.03f, 0.2f)); b.Box(new Vector3(0, 0.02f, -0.3f), new Vector3(0.05f, 0.12f, 0.03f));
                    b.Move(new Vector3(0, -0.02f, 0.12f), Quaternion.Euler(18, 0, 0), Vector3.one); b.Box(new Vector3(0, -0.11f, 0), new Vector3(0.045f, 0.24f, 0.07f)); b.Move(Vector3.zero);
                    b.Color = Steel; Pipe(b, -0.022f, 0.08f, 0.2f, 0.28f, 0.018f, 0.014f, 6); Pipe(b, 0.022f, 0.08f, 0.2f, 0.28f, 0.018f, 0.014f, 6);
                    b.Color = shine; for (int i = 0; i < 3; i++) b.Box(new Vector3(0, 0.07f, -0.05f + i * 0.09f), new Vector3(0.096f, 0.08f, 0.022f));
                    break;
                case Guns.Thunderjaw:
                    Grip(b, Wood); m.Muzzle.z = 0.62f;
                    b.Color = Wood; b.Box(new Vector3(0, -0.01f, -0.22f), new Vector3(0.07f, 0.13f, 0.26f), 0.9f); b.Box(new Vector3(0, 0.0f, 0.27f), new Vector3(0.09f, 0.08f, 0.18f));
                    b.Color = Dark; b.Box(new Vector3(0, 0.06f, 0), new Vector3(0.12f, 0.12f, 0.24f));
                    b.Color = Steel; Pipe(b, -0.045f, 0.085f, 0.1f, 0.46f, 0.043f, 0.043f); Pipe(b, 0.045f, 0.085f, 0.1f, 0.46f, 0.043f, 0.043f);
                    b.Color = Bone; for (int i = 0; i < 4; i++) { float x = -0.075f + i * 0.05f; b.Move(new Vector3(x, 0.15f, 0.56f), Quaternion.Euler(155, 0, 0), Vector3.one); b.Tube(Vector3.zero, 0.07f, 0.018f, 0, 4); b.Move(new Vector3(x, 0.02f, 0.56f), Quaternion.Euler(25, 0, 0), Vector3.one); b.Tube(Vector3.zero, 0.07f, 0.018f, 0, 4); }
                    b.Move(Vector3.zero); b.Color = shine; b.Box(new Vector3(0, 0.125f, 0.02f), new Vector3(0.05f, 0.03f, 0.16f)); b.Box(new Vector3(0, 0.085f, 0.3f), new Vector3(0.19f, 0.02f, 0.03f));
                    break;
                case Guns.Trine:
                    Grip(b, Dark); m.Muzzle.z = 0.76f; m.Fore.z = 0.28f;
                    b.Color = Steel; b.Box(new Vector3(0, 0.0f, -0.23f), new Vector3(0.05f, 0.1f, 0.22f), 0.8f); b.Box(new Vector3(0, 0.06f, 0.04f), new Vector3(0.08f, 0.11f, 0.4f), 0.85f);
                    b.Color = Dark; b.Box(new Vector3(0, -0.07f, 0.13f), new Vector3(0.05f, 0.15f, 0.09f)); b.Box(new Vector3(0, 0.05f, 0.34f), new Vector3(0.09f, 0.07f, 0.16f));
                    b.Color = Steel; for (int i = 0; i < 3; i++) { Vector3 d = Quaternion.Euler(0, 0, i * 120) * Vector3.up * 0.032f; Pipe(b, d.x, 0.065f + d.y, 0.4f, 0.34f, 0.017f, 0.017f, 6); }
                    b.Color = Brass; Pipe(b, 0, 0.065f, 0.56f, 0.05f, 0.062f, 0.062f, 9);
                    b.Color = shine; Pipe(b, 0, 0.065f, 0.68f, 0.025f, 0.058f, 0.058f, 9); b.Box(new Vector3(0, 0.12f, 0.02f), new Vector3(0.03f, 0.02f, 0.28f));
                    break;
                case Guns.Longwatch:
                    Grip(b, Wood); m.Muzzle.z = 1.08f; m.Fore.z = 0.3f;
                    b.Color = Wood; b.Box(new Vector3(0, -0.01f, -0.25f), new Vector3(0.06f, 0.14f, 0.28f), 0.85f); b.Box(new Vector3(0, 0.03f, 0.22f), new Vector3(0.07f, 0.06f, 0.34f), 0.9f);
                    b.Color = Dark; b.Box(new Vector3(0, 0.07f, 0.02f), new Vector3(0.075f, 0.1f, 0.3f)); Pipe(b, 0, 0.165f, -0.08f, 0.26f, 0.034f, 0.034f); Pipe(b, 0, 0.165f, 0.17f, 0.05f, 0.034f, 0.05f);
                    b.Color = Steel; Pipe(b, 0, 0.085f, 0.16f, 0.86f, 0.026f, 0.02f); Pipe(b, 0, 0.085f, 1.0f, 0.08f, 0.036f, 0.036f, 6);
                    b.Color = Brass; Pipe(b, 0, 0.085f, 0.38f, 0.04f, 0.036f, 0.036f); Pipe(b, 0, 0.085f, 0.62f, 0.04f, 0.034f, 0.034f);
                    b.Color = shine; Pipe(b, 0, 0.165f, 0.215f, 0.012f, 0.044f, 0.044f); b.Box(new Vector3(0, 0.03f, 0.2f), new Vector3(0.078f, 0.02f, 0.22f));
                    break;
                case Guns.Stormcoil:
                    Grip(b, Dark); m.Muzzle.z = 0.66f;
                    b.Color = Dark; b.Box(new Vector3(0, 0.05f, 0), new Vector3(0.11f, 0.13f, 0.26f), 0.9f); b.Box(new Vector3(0, 0.03f, -0.2f), new Vector3(0.05f, 0.08f, 0.16f));
                    b.Color = Brass; for (int i = 0; i < 5; i++) Pipe(b, 0, 0.07f, 0.15f + i * 0.085f, 0.028f, 0.075f - i * 0.006f, 0.075f - i * 0.006f, 10);
                    b.Color = Steel; b.Box(new Vector3(-0.05f, 0.07f, 0.6f), new Vector3(0.02f, 0.03f, 0.14f)); b.Box(new Vector3(0.05f, 0.07f, 0.6f), new Vector3(0.02f, 0.03f, 0.14f));
                    b.Color = shine; Pipe(b, 0, 0.07f, 0.12f, 0.46f, 0.032f, 0.026f); b.Rock(new Vector3(0, 0.14f, 0), new Vector3(0.09f, 0.09f, 0.12f), 0.08f); b.Rock(new Vector3(0, 0.07f, 0.62f), new Vector3(0.05f, 0.05f, 0.05f), 0.05f);
                    break;
                case Guns.Bellbreaker:
                    Grip(b, Dark); m.Muzzle.z = 0.82f; m.Fore = new Vector3(-0.01f, 0.03f, 0.25f);
                    b.Color = Dark; b.Box(new Vector3(0, 0.05f, -0.02f), new Vector3(0.14f, 0.17f, 0.38f), 0.92f); b.Move(new Vector3(0.1f, -0.06f, 0.06f), Quaternion.Euler(0, 0, 90), Vector3.one); b.Tube(new Vector3(0, -0.02f, 0), 0.13f, 0.12f, 0.12f, 10); b.Move(Vector3.zero);
                    b.Color = Steel; for (int i = 0; i < 6; i++) { Vector3 d = Quaternion.Euler(0, 0, i * 60) * Vector3.up * 0.052f; Pipe(b, d.x, 0.07f + d.y, 0.17f, 0.56f, 0.019f, 0.019f, 6); }
                    b.Color = Brass; Pipe(b, 0, 0.07f, 0.36f, 0.04f, 0.085f, 0.085f, 10); Pipe(b, 0, 0.07f, 0.7f, 0.12f, 0.075f, 0.12f, 12); b.Box(new Vector3(0, 0.17f, 0.0f), new Vector3(0.03f, 0.06f, 0.2f));
                    b.Color = shine; Pipe(b, 0, 0.07f, 0.55f, 0.03f, 0.082f, 0.082f, 10); b.Box(new Vector3(0, 0.05f, -0.05f), new Vector3(0.146f, 0.03f, 0.2f));
                    break;
                case Guns.Cinderlob:
                    Grip(b, Wood); m.Muzzle.z = 0.56f; m.Fore.z = 0.24f;
                    b.Color = Wood; b.Box(new Vector3(0, 0, -0.2f), new Vector3(0.07f, 0.13f, 0.22f), 0.9f);
                    b.Color = new Color(0.36f, 0.27f, 0.26f); Pipe(b, 0, 0.09f, 0.0f, 0.18f, 0.1f, 0.1f, 9); Pipe(b, 0, 0.09f, 0.16f, 0.36f, 0.075f, 0.085f, 9);
                    b.Color = Brass; Pipe(b, 0, 0.09f, 0.48f, 0.07f, 0.09f, 0.11f, 9); Pipe(b, 0, 0.09f, 0.2f, 0.03f, 0.09f, 0.09f, 9);
                    b.Color = shine; for (int i = 0; i < 5; i++) { Vector3 d = Quaternion.Euler(0, 0, i * 72) * Vector3.up * 0.095f; b.Rock(new Vector3(d.x, 0.09f + d.y, 0.09f), Vector3.one * 0.055f, 0.08f); } Pipe(b, 0, 0.09f, 0.545f, 0.01f, 0.07f, 0.07f, 9);
                    break;
                case Guns.Sidewinder:
                    m.OneHand = true; m.Muzzle = new Vector3(0, 0.075f, 0.36f); m.Fore = new Vector3(-0.02f, -0.06f, 0.03f); Grip(b, Wood, 0, 0.95f);
                    b.Color = Steel; b.Box(new Vector3(0, 0.07f, 0.12f), new Vector3(0.065f, 0.085f, 0.36f), 0.85f);
                    b.Color = Dark; b.Box(new Vector3(0, 0.02f, 0.08f), new Vector3(0.05f, 0.04f, 0.2f)); Pipe(b, 0, 0.075f, 0.28f, 0.08f, 0.022f, 0.022f, 6);
                    b.Color = shine; b.Box(new Vector3(0, 0.075f, 0.1f), new Vector3(0.072f, 0.02f, 0.24f)); b.Box(new Vector3(0, 0.12f, 0.02f), new Vector3(0.025f, 0.02f, 0.08f));
                    break;
                case Guns.Judge:
                    m.OneHand = true; m.Muzzle = new Vector3(0, 0.095f, 0.5f); m.Fore = new Vector3(-0.02f, -0.07f, 0.03f); Grip(b, new Color(0.36f, 0.2f, 0.14f), -0.01f, 1.1f);
                    b.Color = Steel; b.Box(new Vector3(0, 0.07f, 0.03f), new Vector3(0.05f, 0.1f, 0.16f)); Pipe(b, 0, 0.095f, 0.12f, 0.36f, 0.03f, 0.028f); b.Box(new Vector3(0, 0.055f, 0.24f), new Vector3(0.03f, 0.03f, 0.2f));
                    b.Color = Brass; Pipe(b, 0, 0.075f, 0.02f, 0.12f, 0.055f, 0.055f, 6); Pipe(b, 0, 0.095f, 0.46f, 0.035f, 0.037f, 0.037f);
                    b.Color = Dark; b.Box(new Vector3(0, 0.14f, 0.45f), new Vector3(0.014f, 0.04f, 0.03f)); b.Box(new Vector3(0, 0.14f, -0.04f), new Vector3(0.02f, 0.05f, 0.04f));
                    b.Color = shine; for (int i = 0; i < 6; i++) { Vector3 d = Quaternion.Euler(0, 0, i * 60 + 30) * Vector3.up * 0.052f; b.Box(new Vector3(d.x, 0.075f + d.y, 0.08f), new Vector3(0.016f, 0.016f, 0.09f)); }
                    break;
                default:        // the Runeblade: only a picture, in the hand it is the weapon of the vocation
                    m.OneHand = true; m.Muzzle = new Vector3(0, 0.05f, 0.7f);
                    b.Color = Wood; Pipe(b, 0, 0, -0.16f, 0.18f, 0.026f, 0.026f, 6); b.Color = Brass; b.Box(new Vector3(0, 0, 0.03f), new Vector3(0.05f, 0.24f, 0.05f)); b.Rock(new Vector3(0, 0, -0.18f), Vector3.one * 0.07f, 0.05f);
                    b.Color = Steel; b.Move(Vector3.zero, Quaternion.Euler(90, 0, 0), Vector3.one); b.Box(new Vector3(0, 0.36f, 0), new Vector3(0.03f, 0.62f, 0.13f), 0.55f); b.Move(new Vector3(0, 0, 0.67f), Quaternion.Euler(90, 0, 0), new Vector3(0.6f, 1, 1.9f)); b.Tube(Vector3.zero, 0.12f, 0.026f, 0, 4);
                    b.Move(Vector3.zero); b.Color = shine; b.Box(new Vector3(0, 0, 0.32f), new Vector3(0.036f, 0.025f, 0.46f));
                    break;
            }
            m.Mesh = b.Build("Gun " + id);
            return made[id] = m;
        }

        // ---------------- pictures for menus ----------------

        // The same model from the side, with a dark outline. Drawn once, triangle by triangle.
        public static Sprite Picture(int id)
        {
            Sprite s;
            if (pictures.TryGetValue(id, out s) && s != null) return s;
            const int w = 256, h = 128;
            Mesh mesh = Get(id).Mesh;
            Vector3[] p = mesh.vertices, n = mesh.normals;
            Color[] c = mesh.colors;
            int[] t = mesh.triangles;
            Bounds box = mesh.bounds;
            float k = Mathf.Min((w - 20) / box.size.z, (h - 16) / box.size.y);
            var px = new Color[w * h];
            var depth = new float[w * h];
            for (int i = 0; i < depth.Length; i++) depth[i] = -99;
            Vector3 light = new Vector3(0.75f, 0.6f, -0.25f).normalized;
            for (int i = 0; i < t.Length; i += 3)
            {
                if (n[t[i]].x < -0.15f) continue;
                Vector2 a = Flat(p[t[i]], box, k, w, h), b = Flat(p[t[i + 1]], box, k, w, h), d = Flat(p[t[i + 2]], box, k, w, h);
                float area = (b.x - a.x) * (d.y - a.y) - (b.y - a.y) * (d.x - a.x);
                if (Mathf.Abs(area) < 0.01f) continue;
                Color col = Look.Linear ? c[t[i]].gamma : c[t[i]];
                float shade = col.a < 0.5f ? 1.15f : 0.55f + 0.6f * Mathf.Max(0, Vector3.Dot(n[t[i]], light));
                col = new Color(col.r * shade, col.g * shade, col.b * shade, 1);
                int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, d.x))), x1 = Mathf.Min(w - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, d.x)) + 1), y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, d.y))), y1 = Mathf.Min(h - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, d.y)) + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float u = ((b.x - x) * (d.y - y) - (b.y - y) * (d.x - x)) / area, v = ((d.x - x) * (a.y - y) - (d.y - y) * (a.x - x)) / area, q = 1 - u - v;
                        if (u < 0 || v < 0 || q < 0) continue;
                        float z = p[t[i]].x * u + p[t[i + 1]].x * v + p[t[i + 2]].x * q;
                        if (z <= depth[y * w + x]) continue;
                        depth[y * w + x] = z;
                        px[y * w + x] = col;
                    }
            }
            var done = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    done[i] = px[i];
                    if (px[i].a > 0) continue;
                    float near = 9;
                    for (int dy = -3; dy <= 3; dy++) for (int dx = -3; dx <= 3; dx++) { int xx = x + dx, yy = y + dy; if (xx >= 0 && yy >= 0 && xx < w && yy < h && px[yy * w + xx].a > 0) near = Mathf.Min(near, Mathf.Sqrt(dx * dx + dy * dy)); }
                    done[i] = new Color(0.04f, 0.05f, 0.09f, Mathf.Clamp01(3.4f - near));
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Gun " + id, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(done);
            tex.Apply(true, true);
            return pictures[id] = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }

        static Vector2 Flat(Vector3 p, Bounds b, float k, int w, int h) { return new Vector2((p.z - b.center.z) * k + w / 2f, (p.y - b.center.y) * k + h / 2f); }
    }
}
