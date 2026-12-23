using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Shows one fighter: 3D model, animation and the ring under the feet.
    public class FighterView
    {
        public readonly Transform Root;
        readonly Animation anim;
        readonly Dictionary<string, string> clips = new Dictionary<string, string>();
        readonly GameObject shield, frost, stun;
        readonly Material body;
        string playing = "";
        float busy, flash;
        bool dead;
        Vector3 from, to;

        // Clothing that is always visible. Weapons come from the shop list in Profile.cs.
        static readonly string[] Always = { "Knight_Helmet", "Knight_Cape", "Rogue_Cape", "Mage_Hat", "Mage_Cape", "Barbarian_Hat", "Barbarian_Cape" };
        readonly Color tint;
        readonly ClassInfo info;

        public FighterView(ClassInfo info, Color team, string[] weapon, uint outfit)
        {
            this.info = info;
            tint = Look.Rgb(info.Monster ? info.Tint : outfit);
            string file = info.Monster ? info.Model : info.Id.ToString();
            Root = new GameObject(info.Name).transform;
            Transform scaler = new GameObject("Scaler").transform;
            scaler.SetParent(Root, false);
            body = Look.Lit(tint, Look.Tex(info.Monster ? info.Texture : file + "_tex"));
            GameObject model = Look.Model(file, body, scaler);
            float size = info.Height / 1.75f;
            if (model != null)
            {
                if (!info.Monster)
                    foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
                        r.enabled = System.Array.IndexOf(Always, r.name) >= 0 || System.Array.IndexOf(weapon, r.name) >= 0;
                scaler.localScale = Vector3.one * FitScale(model, info.Height);
                anim = model.GetComponentInChildren<Animation>();
                if (anim != null)
                {
                    anim.playAutomatically = false;
                    foreach (AnimationState s in anim)
                    {
                        string key = s.name.Substring(s.name.LastIndexOf('|') + 1);
                        clips[key] = s.name;
                        bool loop = key == "Idle" || key == "Running_A" || key == "Blocking";
                        s.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
                    }
                }
            }
            else
            {
                tint = team;
                scaler.localScale = Vector3.one * size;
                Look.Shape(PrimitiveType.Capsule, Vector3.up * 0.9f, new Vector3(0.8f, 0.85f, 0.8f), body, scaler);
                Look.Shape(PrimitiveType.Cube, new Vector3(0, 1.2f, 0.4f), new Vector3(0.5f, 0.2f, 0.3f), Look.Lit(Color.black), scaler);
            }

            Color soft = team; soft.a = 0.5f;
            Look.Shape(PrimitiveType.Cylinder, Vector3.up * 0.07f, new Vector3(1.25f * size, 0.005f, 1.25f * size), Look.Glow(soft), Root);
            shield = Look.Shape(PrimitiveType.Sphere, Vector3.up * (0.9f * size), Vector3.one * (2.3f * size), Look.Glow(new Color(1f, 0.85f, 0.3f, 0.3f)), Root);
            frost = Look.Shape(PrimitiveType.Cylinder, Vector3.up * 0.09f, new Vector3(1.7f * size, 0.005f, 1.7f * size), Look.Glow(new Color(0.4f, 0.8f, 1f, 0.6f)), Root);
            stun = Look.Shape(PrimitiveType.Cube, Vector3.up * (info.Height + 0.65f), Vector3.one * 0.25f, Look.Glow(new Color(1f, 0.95f, 0.2f)), Root);
            shield.SetActive(false); frost.SetActive(false); stun.SetActive(false);
            Play("Idle", 0);
        }

        static float FitScale(GameObject model, float height)
        {
            bool any = false;
            Bounds b = new Bounds();
            foreach (SkinnedMeshRenderer r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return any && b.size.y > 0.001f ? height / b.size.y : 0.75f;
        }

        public void Snap(Fighter f) { from = to = Pos(f.Pos); }
        public void AfterTick(Fighter f) { from = to; to = Pos(f.Pos); }
        public static Vector3 Pos(V2 p) { return new Vector3(p.X, 0, p.Z); }

        public void Draw(Fighter f, float alpha)
        {
            Root.position = Vector3.Lerp(from, to, alpha);
            if (f.Facing.Len > 0.1f)
                Root.rotation = Quaternion.Slerp(Root.rotation, Quaternion.LookRotation(Pos(f.Facing)), Time.deltaTime * 16f);
            busy -= Time.deltaTime;
            flash = Mathf.Max(0, flash - Time.deltaTime * 5f);
            body.color = Color.Lerp(f.Slow > 0 ? tint * new Color(0.6f, 0.85f, 1f) : tint, new Color(1f, 0.35f, 0.35f), flash);
            shield.SetActive(f.Alive && f.Shield > 0);
            frost.SetActive(f.Alive && (f.Slow > 0 || f.Root > 0));
            stun.SetActive(f.Alive && f.Stun > 0);
            stun.transform.Rotate(0, 300 * Time.deltaTime, 0);
            if (dead) return;
            if (busy <= 0) Loop(f.Moving ? "Running_A" : f.Shield > 0 ? "Blocking" : "Idle");
        }

        public void Hurt() { flash = 1; }
        public float Height { get { return info.Height; } }
        public void Die() { Play("Death_A", 99); dead = true; }
        public void Cheer() { if (!dead) Play("Cheer", 99); }

        public void Swing(bool shot)
        {
            string clip = shot ? (info.Id == ClassId.Hunter && !info.Monster ? "2H_Ranged_Shoot" : "Spellcast_Shoot")
                               : info.Monster ? "Unarmed_Melee_Attack_Punch_A" : "1H_Melee_Attack_Slice_Horizontal";
            Play(clip, 0.4f, 1.9f);
         }

        public void Cast(Effect e)
        {
            switch (e)
            {
                case Effect.Whirl: Play("2H_Melee_Attack_Spin", 0.6f, 2.4f); break;
                case Effect.Slam: Play("Spellcast_Raise", 0.85f, 1.8f); break;
                case Effect.TripleShot: Play("2H_Ranged_Shoot", 0.45f, 1.6f); break;
                case Effect.Roll: case Effect.Charge: Play("Dodge_Forward", 0.3f, 1.4f); break;
                case Effect.ShieldUp: Play("Blocking", 0.4f); break;
                case Effect.Heal: case Effect.Meteor: case Effect.RuneWall: case Effect.MeteorRain: case Effect.SnareField: Play("Spellcast_Raise", 0.6f, 2.2f); break;
                default: Play("Spellcast_Shoot", 0.45f, 1.7f); break;
            }
        }

        void Loop(string clip) { if (playing != clip) Play(clip, 0); }

        void Play(string clip, float lockTime, float speed = 1f)
        {
            if (dead) return;
            playing = clip;
            busy = lockTime;
            string name;
            if (anim == null || !clips.TryGetValue(clip, out name)) return;
            AnimationState s = anim[name];
            s.speed = speed;
            if (lockTime > 0) s.time = 0;
            anim.CrossFade(name, 0.1f);
        }

        public void Destroy() { Object.Destroy(Root.gameObject); }
    }
}
