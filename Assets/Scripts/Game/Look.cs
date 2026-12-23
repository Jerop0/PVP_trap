using UnityEngine;

namespace RuneTrap
{
    // Small helpers for materials, shapes and models.
    public static class Look
    {
        static Material lit, glow;

        static Material Base(ref Material cache, string file, string shader)
        {
            if (cache == null) cache = Resources.Load<Material>("Materials/" + file);
            if (cache == null) cache = new Material(Shader.Find(shader));
            return cache;
        }

        public static Material Lit(Color color, Texture texture = null)
        {
            var m = new Material(Base(ref lit, "Lit", "Standard"));
            m.color = color;
            m.mainTexture = texture;
            return m;
        }

        public static Material Glow(Color color)
        {
            var m = new Material(Base(ref glow, "Glow", "Sprites/Default"));
            m.color = color;
            return m;
        }

        public static GameObject Shape(PrimitiveType type, Vector3 pos, Vector3 size, Material mat, Transform parent = null)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        // Loads Assets/Resources/Models/<name>.fbx and paints it with one texture. Returns null if missing.
        public static GameObject Model(string name, Material mat, Transform parent)
        {
            var prefab = Resources.Load<GameObject>("Models/" + name);
            if (prefab == null) return null;
            GameObject g = Object.Instantiate(prefab, parent, false);
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = mat;
            return g;
        }

        public static Color Rgb(uint c) { return new Color(((c >> 16) & 255) / 255f, ((c >> 8) & 255) / 255f, (c & 255) / 255f); }

        public static Texture2D Tex(string name) { return Resources.Load<Texture2D>("Models/" + name); }
    }
}
