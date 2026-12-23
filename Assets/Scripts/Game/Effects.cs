using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Shots, traps, walls, blasts and floating numbers.
    public class Effects
    {
        class Puff { public GameObject Obj; public Material Mat; public float Age, Life, Size; public Color Color; }
        public class Number { public Vector3 Pos; public string Text; public Color Color; public float Age; }

        readonly Dictionary<int, GameObject> live = new Dictionary<int, GameObject>();
        readonly Dictionary<int, Vector3> speed = new Dictionary<int, Vector3>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        readonly List<Puff> puffs = new List<Puff>();
        public readonly List<Number> Numbers = new List<Number>();

        public static Color ColorOf(Effect e)
        {
            switch (e)
            {
                case Effect.Fireball: case Effect.Meteor: case Effect.MeteorRain: case Effect.Slam: return new Color(1f, 0.45f, 0.1f);
                case Effect.FrostBolt: return new Color(0.4f, 0.85f, 1f);
                case Effect.Heal: return new Color(0.35f, 1f, 0.45f);
                case Effect.RuneWall: return new Color(0.6f, 0.4f, 1f);
                case Effect.Gust: return new Color(0.75f, 1f, 0.9f);
                case Effect.Snare: case Effect.SnareField: return new Color(0.5f, 0.85f, 0.3f);
                case Effect.ShieldUp: return new Color(1f, 0.85f, 0.3f);
                case Effect.Charge: case Effect.Whirl: return new Color(1f, 0.4f, 0.4f);
                default: return new Color(1f, 0.9f, 0.6f);
            }
        }

        public void Sync(Duel d)
        {
            seen.Clear();
            foreach (Shot s in d.Shots)
            {
                seen.Add(s.Id);
                GameObject g;
                Vector3 pos = FighterView.Pos(s.Pos) + Vector3.up;
                if (!live.TryGetValue(s.Id, out g))
                {
                    bool arrow = d.Fighters[s.Owner].Class.Id == ClassId.Hunter && !d.Fighters[s.Owner].Class.Monster;
                    float r = s.Effect == Effect.Fireball ? 0.6f : 0.35f;
                    g = Look.Shape(arrow ? PrimitiveType.Cube : PrimitiveType.Sphere, pos,
                        arrow ? new Vector3(0.09f, 0.09f, 0.8f) : Vector3.one * r, Look.Glow(ColorOf(s.Effect)));
                    g.transform.rotation = Quaternion.LookRotation(FighterView.Pos(s.Vel));
                    live[s.Id] = g;
                }
                g.transform.position = pos;
                speed[s.Id] = FighterView.Pos(s.Vel);
            }
            foreach (Zone z in d.Zones)
            {
                seen.Add(z.Id);
                GameObject g;
                Vector3 pos = FighterView.Pos(z.Pos);
                if (!live.TryGetValue(z.Id, out g))
                {
                    if (z.Kind == ZoneKind.Wall)
                    {
                        g = Look.Shape(PrimitiveType.Cylinder, pos + Vector3.up * 0.8f, new Vector3(1f, 0.8f, 1f), Look.Lit(new Color(0.45f, 0.32f, 0.8f)));
                    }
                    else
                    {
                        // Your own snare is easy to see; the enemy's is faint, so look at the floor.
                        Color c = ColorOf(z.Kind == ZoneKind.Meteor ? Effect.Meteor : Effect.Snare);
                        c.a = z.Kind == ZoneKind.Meteor ? 0.55f : z.Owner == 0 ? 0.5f : 0.18f;
                        g = Look.Shape(PrimitiveType.Cylinder, pos + Vector3.up * 0.08f, new Vector3(z.Radius * 2, 0.005f, z.Radius * 2), Look.Glow(c));
                    }
                    live[z.Id] = g;
                }
                if (z.Kind == ZoneKind.Meteor)
                {
                    float pulse = 1 + 0.06f * Mathf.Sin(z.Time * 30);
                    g.transform.localScale = new Vector3(z.Radius * 2 * pulse, 0.005f, z.Radius * 2 * pulse);
                }
            }
            gone.Clear();
            foreach (KeyValuePair<int, GameObject> p in live) if (!seen.Contains(p.Key)) gone.Add(p.Key);
            foreach (int id in gone) { Object.Destroy(live[id]); live.Remove(id); speed.Remove(id); }
        }

        public void Burst(Vector3 pos, float size, Color color, float life = 0.35f)
        {
            color.a = 0.7f;
            Material m = Look.Glow(color);
            puffs.Add(new Puff { Obj = Look.Shape(PrimitiveType.Sphere, pos, Vector3.one * 0.1f, m), Mat = m, Life = life, Size = size, Color = color });
        }

        public void Say(Vector3 pos, string text, Color color)
        {
            pos += new Vector3(Random.Range(-0.4f, 0.4f), 2.1f, 0);
            Numbers.Add(new Number { Pos = pos, Text = text, Color = color });
        }

        public void Draw(bool moving)
        {
            if (moving) foreach (KeyValuePair<int, Vector3> p in speed)
                live[p.Key].transform.position += p.Value * Time.deltaTime;     // smooth between ticks
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                Puff p = puffs[i];
                p.Age += Time.deltaTime;
                float t = p.Age / p.Life;
                if (t >= 1) { Object.Destroy(p.Obj); Object.Destroy(p.Mat); puffs.RemoveAt(i); continue; }
                p.Obj.transform.localScale = Vector3.one * (p.Size * Mathf.Sqrt(t));
                Color c = p.Color; c.a *= 1 - t; p.Mat.color = c;
            }
            for (int i = Numbers.Count - 1; i >= 0; i--)
            {
                Numbers[i].Age += Time.deltaTime;
                Numbers[i].Pos += Vector3.up * (1.6f * Time.deltaTime);
                if (Numbers[i].Age > 0.8f) Numbers.RemoveAt(i);
            }
        }

        public void Clear()
        {
            foreach (GameObject g in live.Values) Object.Destroy(g);
            foreach (Puff p in puffs) Object.Destroy(p.Obj);
            live.Clear(); speed.Clear(); puffs.Clear(); Numbers.Clear();
        }
    }
}
