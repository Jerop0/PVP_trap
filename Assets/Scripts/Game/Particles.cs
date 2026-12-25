using UnityEngine;

namespace RuneTrap
{
    // One particle system per kind of particle, used by the whole game. A burst only adds particles to it,
    // so fights never create or destroy objects for sparks and smoke.
    public class Particles
    {
        public enum Kind { Glow, Flame, Spark, Smoke, Shard, Leaf, Ring, Muzzle }
        readonly ParticleSystem[] systems = new ParticleSystem[8];
        readonly GameObject root;

        public Particles()
        {
            root = new GameObject("Particles");
            Object.DontDestroyOnLoad(root);
            Add(Kind.Glow, Look.Glow(Color.white, Art.Soft), 700, 0, 0.98f, false);
            Add(Kind.Flame, Look.Glow(Color.white, Art.Flame), 700, -0.14f, 0.96f, true);
            Add(Kind.Spark, Look.Glow(Color.white, Art.Spark), 500, 0.9f, 0.98f, false);
            Add(Kind.Smoke, Look.Clear(Color.white, Art.Smoke), 600, -0.05f, 0.94f, true);
            Add(Kind.Shard, Look.Clear(Color.white, Art.Shard), 450, 1.3f, 0.99f, false);
            Add(Kind.Leaf, Look.Clear(Color.white, Art.Leaf), 300, 0.12f, 0.97f, false);
            Add(Kind.Ring, Look.Glow(Color.white, Art.RingTex), 60, 0, 1, true);
            Add(Kind.Muzzle, Look.Glow(Color.white, Art.Muzzle), 80, 0, 1, false);
        }

        void Add(Kind kind, Material mat, int max, float gravity, float drag, bool grows)
        {
            var g = new GameObject(kind.ToString());
            g.transform.SetParent(root.transform, false);
            ParticleSystem p = g.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = p.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.playOnAwake = true;
            main.loop = true;
            ParticleSystem.EmissionModule emission = p.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = p.shape;
            shape.enabled = false;
            ParticleSystem.LimitVelocityOverLifetimeModule slow = p.limitVelocityOverLifetime;
            slow.enabled = drag < 1;
            slow.limit = 100;
            slow.drag = (1 - drag) * 60;
            ParticleSystem.SizeOverLifetimeModule size = p.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, grows ? AnimationCurve.EaseInOut(0, 0.45f, 1, 1.2f) : AnimationCurve.EaseInOut(0, 1, 1, 0.15f));
            ParticleSystem.ColorOverLifetimeModule color = p.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.08f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0, 1) });
            color.color = fade;
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (kind == Kind.Ring) { r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; }
            systems[(int)kind] = p;
            p.Play();
        }

        public void One(Kind kind, Vector3 pos, Vector3 velocity, Color color, float size, float life)
        {
            var e = new ParticleSystem.EmitParams { position = pos, velocity = velocity, startColor = color, startSize = size, startLifetime = life, rotation = kind == Kind.Flame ? Random.Range(-25, 25) : kind == Kind.Ring ? 0 : Random.Range(0, 360) };
            systems[(int)kind].Emit(e, 1);
        }

        // flat 0 = in all directions, 1 = only along the ground
        public void Burst(Kind kind, Vector3 pos, int count, Color color, float speed, float size, float life, float flat = 0.3f, float spread = 0.2f)
        {
            count = Mathf.Max(1, Mathf.RoundToInt(count * Settings.Particles));
            for (int i = 0; i < count; i++)
            {
                Vector3 d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y) * (1 - flat);
                One(kind, pos + Random.insideUnitSphere * spread, d * (speed * Random.Range(0.5f, 1.15f)), Color.Lerp(color, Color.white, Random.value * 0.25f), size * Random.Range(0.6f, 1.25f), life * Random.Range(0.7f, 1.2f));
            }
        }

        // Particles that appear on a circle and rise or fly inwards.
        public void Circle(Kind kind, Vector3 pos, float radius, int count, Color color, float up, float inward, float size, float life)
        {
            count = Mathf.Max(1, Mathf.RoundToInt(count * Settings.Particles));
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                One(kind, pos + d * radius * Random.Range(0.85f, 1.05f), Vector3.up * (up * Random.Range(0.6f, 1.2f)) - d * inward, color, size * Random.Range(0.7f, 1.2f), life * Random.Range(0.7f, 1.2f));
            }
        }

        // For things that happen all the time: about this many per second.
        public static bool Now(float perSecond) { return Random.value < perSecond * Settings.Particles * Time.deltaTime; }

        public void Clear() { foreach (ParticleSystem p in systems) p.Clear(); }
        public void Destroy() { Look.Remove(root, true); }
    }
}
