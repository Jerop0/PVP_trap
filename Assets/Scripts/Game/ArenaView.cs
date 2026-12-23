using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Floor, walls, pillars and the shrinking danger zone.
    public class ArenaView
    {
        const int Segments = 72;
        const float Outer = 20f;
        readonly Mesh danger = new Mesh();
        readonly Vector3[] points = new Vector3[Segments * 2 + 2];
        readonly LineRenderer edge;

        public ArenaView(Duel sample)
        {
            Transform root = new GameObject("Arena").transform;
            Material stone = Look.Lit(Color.white, Look.Tex("dungeon_tex"));
            Material grey = Look.Lit(new Color(0.36f, 0.38f, 0.45f));

            bool tiles = false;
            for (int x = -5; x <= 4; x++)
                for (int z = -4; z <= 4; z++)
                {
                    GameObject t = Look.Model("floor_tile_large", stone, root);
                    if (t == null) continue;
                    tiles = true;
                    t.transform.localPosition = new Vector3(x * 4 + 2, -0.15f, z * 4);
                }
            if (!tiles) Look.Shape(PrimitiveType.Cube, new Vector3(0, -0.5f, 0), new Vector3(40, 1, 36), grey, root);

            // Back and side walls only, so nothing hides the fight from the camera.
            for (int i = 0; i < 20; i++)
            {
                float a = i * Mathf.PI * 2 / 20;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                if (dir.z < -0.1f) continue;
                GameObject w = Look.Model("wall", stone, root);
                if (w == null) w = Look.Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(4, 4, 1), grey, root);
                Place(w, dir * 12.8f, Quaternion.LookRotation(-dir));
                if (i % 2 != 0) continue;
                GameObject b = Look.Model(dir.x < 0 ? "banner_patternA_blue" : "banner_patternA_red", stone, root);
                if (b != null) Place(b, dir * 12.2f, Quaternion.LookRotation(-dir));
            }

            foreach (Zone p in sample.Pillars)
            {
                Vector3 pos = new Vector3(p.Pos.X, 0, p.Pos.Z);
                GameObject g = Look.Model("pillar", stone, root);
                if (g != null) { Place(g, pos, Quaternion.identity); g.transform.localScale = Vector3.Scale(g.transform.localScale, Vector3.one * 0.72f); }
                else Look.Shape(PrimitiveType.Cylinder, pos + Vector3.up, new Vector3(1.1f, 1.2f, 1.1f), grey, root);
            }

            var go = new GameObject("Danger", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0, 0.05f, 0);
            go.GetComponent<MeshFilter>().sharedMesh = danger;
            go.GetComponent<MeshRenderer>().sharedMaterial = Look.Glow(new Color(0.85f, 0.1f, 0.15f, 0.4f));

            edge = new GameObject("Edge").AddComponent<LineRenderer>();
            edge.transform.SetParent(root, false);
            edge.sharedMaterial = Look.Glow(new Color(1f, 0.35f, 0.25f, 0.95f));
            edge.loop = true;
            edge.positionCount = Segments;
            edge.widthMultiplier = 0.14f;
            SetRing(Duel.StartRadius);
        }

        static void Place(GameObject g, Vector3 pos, Quaternion turn)
        {
            g.transform.localPosition = pos;
            g.transform.localRotation = turn * g.transform.localRotation;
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
                danger.bounds = new Bounds(Vector3.zero, new Vector3(60, 2, 60));
            }
        }
    }
}
