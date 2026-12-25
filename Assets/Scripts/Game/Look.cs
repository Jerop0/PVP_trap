using System.Collections.Generic;
using UnityEngine;

namespace RuneTrap
{
    // Materials, simple shapes and models.
    public static class Look
    {
        static readonly Dictionary<string, Shader> shaders = new Dictionary<string, Shader>();

        public static bool Linear { get { return QualitySettings.activeColorSpace == ColorSpace.Linear; } }

        static Shader Get(string file, string fallback)
        {
            Shader s;
            if (shaders.TryGetValue(file, out s) && s != null) return s;
            s = Resources.Load<Shader>("Shaders/" + file);
            if (s == null || !s.isSupported) s = Shader.Find(fallback);
            shaders[file] = s;
            return s;
        }

        public static Material Lit(Color color, Texture texture = null)
        {
            return new Material(Get("Toon", "Standard")) { color = color, mainTexture = texture };
        }

        public static Material Grass() { return new Material(Get("Grass", "Standard")); }

        // Adds light: fire, magic, sparks.
        public static Material Glow(Color color, Texture texture = null) { return new Material(Get("FxAdd", "Sprites/Default")) { color = color, mainTexture = texture }; }
        // Normal see-through: smoke, dust, shadows, marks on the ground.
        public static Material Clear(Color color, Texture texture = null) { return new Material(Get("FxAlpha", "Sprites/Default")) { color = color, mainTexture = texture }; }
        public static Material Telegraph(Color color) { return new Material(Get("Telegraph", "Sprites/Default")) { color = color }; }
        public static Material Flow(Color dark, Color hot, float speed)
        {
            var m = new Material(Get("Flow", "Sprites/Default")) { color = dark, mainTexture = Art.Noise };
            m.SetColor("_Hot", hot);
            m.SetFloat("_Speed", speed);
            return m;
        }

        public static GameObject Shape(PrimitiveType type, Vector3 pos, Vector3 size, Material mat, Transform parent = null)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            Object.Destroy(g.GetComponent<Collider>());
            return Place(g, pos, size, mat, parent);
        }

        public static GameObject Mesh(string name, Mesh mesh, Material mat, Transform parent = null)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            g.GetComponent<MeshFilter>().sharedMesh = mesh;
            return Place(g, Vector3.zero, Vector3.one, mat, parent);
        }

        static GameObject Place(GameObject g, Vector3 pos, Vector3 size, Material mat, Transform parent)
        {
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        // A flat square on the ground. Its texture "up" is the forward direction.
        public static GameObject Decal(string name, Material mat, Transform parent = null)
        {
            GameObject g = Mesh(name, Flat, mat, parent);
            var r = g.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g;
        }

        static Mesh flat;
        static Mesh Flat
        {
            get
            {
                if (flat != null) return flat;
                flat = new Mesh { name = "Flat" };
                flat.vertices = new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1) };
                flat.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
                flat.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                flat.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                flat.triangles = new[] { 0, 2, 1, 1, 2, 3 };
                flat.RecalculateBounds();
                return flat;
            }
        }

        // Loads Assets/Resources/Models/<name>.fbx and paints it with one texture. Returns null if missing.
        public static GameObject Model(string name, Material mat, Transform parent)
        {
            var prefab = string.IsNullOrEmpty(name) ? null : Resources.Load<GameObject>("Models/" + name);
            if (prefab == null) return null;
            GameObject g = Object.Instantiate(prefab, parent, false);
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = mat;
            return g;
        }

        public static Color Rgb(uint c, float a = 1) { return new Color(((c >> 16) & 255) / 255f, ((c >> 8) & 255) / 255f, (c & 255) / 255f, a); }

        public static Texture2D Tex(string name) { return Resources.Load<Texture2D>("Models/" + name); }

        // Objects made in code keep their meshes and materials until told otherwise.
        public static void Remove(GameObject g, bool materials)
        {
            if (g == null) return;
            if (materials) foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true)) foreach (Material m in r.sharedMaterials) if (m != null) Object.Destroy(m);
            Object.Destroy(g);
        }
    }
}
