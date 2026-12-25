using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using Kind = RuneTrap.Particles.Kind;

namespace RuneTrap
{
    // Everything that is only about looks.
    public struct HeroLook
    {
        public int Weapon, Outfit, Wings, Aura, Evolution, Gun, Side, Skin;
        public static HeroLook Of(PlayerInfo p) { return new HeroLook { Weapon = p.Weapon, Outfit = p.Outfit, Wings = p.Wings, Aura = p.Aura, Evolution = Classes.Evolution(p.Level), Gun = p.Loadout.Gun, Side = p.Loadout.Side, Skin = p.Skin }; }
    }

    // Shows one fighter: 3D model, animation, gun, status signs and the ring under the feet.
    public class FighterView
    {
        public readonly Transform Root;
        public readonly ClassInfo Info;
        readonly Transform scaler;
        readonly Animation anim;
        readonly Dictionary<string, string> clips = new Dictionary<string, string>();
        readonly Material body, ring;
        readonly GameObject shield, reflect, fortress, frost, stun, silence, mark, link, wingL, wingR;
        readonly List<Material> glows = new List<Material>();
        readonly Color tint;
        readonly HeroLook look;
        readonly Color ringColor;
        readonly bool friend;
        // Heroes only: two weapons, and the bones that aim them.
        readonly GameObject[] guns = new GameObject[2];
        readonly GunArt.Model[] models = new GunArt.Model[2];
        readonly List<Renderer> blades = new List<Renderer>();      // the old weapon of the vocation, shown as the Runeblade
        readonly GameObject trap;
        readonly Material trapMat;
        Transform spine, chest, armR, foreR, handR, armL, foreL, handL;
        int held = -1;
        float gunYaw, raised, hot, kick, hold, dip, loading, acting;
        Transform hand;
        TrailRenderer swingTrail;
        string playing = "", upper = "";
        float busy, flash, squash, lean, sink, age, recoil;
        Vector3 from, to, hitFrom;
        bool dead;

        // Clothing that is always visible. The weapon comes from the item list.
        static readonly string[] Always = { "Knight_Helmet", "Knight_Cape", "Rogue_Cape", "Mage_Hat", "Mage_Cape", "Barbarian_Hat", "Barbarian_Cape" };
        static readonly string[] UpperClips = { "1H_Melee_Attack_Slice_Horizontal", "2H_Ranged_Shoot", "Spellcast_Shoot", "Spellcast_Raise", "Unarmed_Melee_Attack_Punch_A", "Hit_A" };

        public FighterView(ClassInfo info, bool friend, HeroLook look)
        {
            Info = info;
            this.look = look;
            this.friend = friend;
            Cosmetic outfit = Cosmetics.Get(look.Outfit) ?? Cosmetics.All[0];
            tint = Look.Rgb(info.Monster ? info.Tint : outfit.Tint);
            string file = info.Monster ? info.Model : info.Id.ToString();
            Root = new GameObject(info.Name).transform;
            scaler = new GameObject("Scaler").transform;
            scaler.SetParent(Root, false);
            body = Look.Lit(tint, string.IsNullOrEmpty(file) ? null : Look.Tex(info.Monster ? info.Texture : file + "_tex"));
            body.SetColor("_RimColor", info.Boss ? new Color(1f, 0.45f, 0.3f, 1) : info.Elite ? new Color(1f, 0.75f, 0.3f, 1) : info.Monster && !friend ? new Color(0.8f, 0.4f, 0.4f, 0.8f) : new Color(0.5f, 0.7f, 1f, 0.9f));
            float size = info.Height / 1.75f;
            GameObject model = Look.Model(file, body, scaler);
            if (model != null)
            {
                bool person = !info.Monster || info.Brain == Brain.Walker;
                if (person)
                {
                    string[] weapon = info.Monster ? new string[0] : info.Id == ClassId.Hunter ? (look.Weapon >= 3 ? new[] { "Knife", "Knife_Offhand" } : new[] { "Knife" }) : Items.All[Items.IdOf(ItemSlot.Weapon, look.Weapon, info.Id)].Show;
                    foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        bool held = System.Array.IndexOf(weapon, r.name) >= 0;
                        r.enabled = !held && System.Array.IndexOf(Always, r.name) >= 0;
                        if (held) blades.Add(r);
                        // From Rare up, weapons shine in the colour of their rarity.
                        if (held && look.Weapon >= 2) { Material m = Look.Lit(Color.white, Look.Tex(file + "_tex")); Color c = Look.Rgb(Items.RarityColor[look.Weapon]); m.SetColor("_RimColor", c * 1.6f); m.SetFloat("_RimPower", 1.6f); m.SetColor("_Emission", c * (0.12f * (look.Weapon - 1))); r.sharedMaterial = m; glows.Add(m); }
                    }
                }
                scaler.localScale = Vector3.one * FitScale(model, info.Height);
                BodyMesh.Join(model, file, body, r => r.enabled);
                anim = model.GetComponentInChildren<Animation>();
                hand = Find(model.transform, "handslot.r");
                if (anim != null) PrepareClips(model.transform);
                if (!info.Monster) TakeGuns(model.transform);
            }
            else
            {
                scaler.localScale = Vector3.one * (info.Prop != "" ? size : size * 0.9f);
                if (info.Prop != "") Look.Mesh(info.Prop, Shapes.Get(info.Prop), body, scaler);
                else Look.Shape(PrimitiveType.Capsule, Vector3.up * 0.95f, new Vector3(0.8f, 0.9f, 0.8f), body, scaler);
                body.SetColor("_Emission", tint * 0.18f);
            }

            if (info.Boss && hand != null) Hold(info.Prop, hand, size);
            if (info.Prop == "crown" || info.Prop == "regent") Hold("crown", Find(Root, "head"), size * 1.6f, 0.62f * size);
            if (info.Prop == "portal")
            {
                GameObject swirl = Look.Decal("Swirl", Look.Flow(new Color(0.12f, 0.02f, 0.25f, 0.95f), new Color(0.75f, 0.45f, 1f), 0.25f), scaler);
                swirl.transform.localPosition = new Vector3(0, 1.45f, 0); swirl.transform.localRotation = Quaternion.Euler(90, 0, 0); swirl.transform.localScale = new Vector3(1.05f, 1, 1.3f);
            }

            float foot = info.Body * 1.5f;
            GameObject shadow = Look.Decal("Shadow", Look.Clear(new Color(0, 0, 0.05f, 0.55f), Art.Soft), Root);
            shadow.transform.localPosition = Vector3.up * 0.03f; shadow.transform.localScale = Vector3.one * (info.Body * 2.1f);
            ringColor = friend ? new Color(0.25f, 0.62f, 1f, 0.95f) : new Color(1f, 0.24f, 0.2f, 0.95f);
            ring = Look.Clear(ringColor, Art.RingTex);
            GameObject team = Look.Decal("Team", ring, Root);
            team.transform.localPosition = Vector3.up * 0.07f; team.transform.localScale = Vector3.one * foot;

            shield = Sign("Shield", Look.Shape(PrimitiveType.Sphere, Vector3.zero, Vector3.one * (2.2f * size), Look.Glow(new Color(1f, 0.8f, 0.3f, 0.22f), Art.RingTex), Root), 0.9f * size);
            reflect = Sign("Reflect", Look.Shape(PrimitiveType.Sphere, Vector3.zero, Vector3.one * (1.9f * size), Look.Glow(new Color(0.8f, 0.9f, 1f, 0.35f)), Root), 0.9f * size);
            fortress = new GameObject("Fortress");
            fortress.transform.SetParent(Root, false);
            Material wall = Look.Glow(info.Monster ? new Color(0.6f, 0.35f, 1f, 0.5f) : new Color(1f, 0.82f, 0.4f, 0.5f));
            for (int i = 0; i < 8; i++)
            {
                GameObject p = Look.Mesh("Panel", Shapes.Get("shield"), wall, fortress.transform);
                p.transform.localRotation = Quaternion.Euler(0, i * 45, 0); p.transform.localPosition = p.transform.localRotation * Vector3.forward * (1.25f * size); p.transform.localScale = Vector3.one * size;
            }
            frost = Sign("Frost", Look.Decal("Frost", Look.Glow(new Color(0.45f, 0.85f, 1f, 0.8f), Art.Cracks), Root), 0.08f, foot * 1.3f);
            stun = Orbit("Stun", new Color(1f, 0.92f, 0.3f), Art.Spark, 3);
            silence = Orbit("Silence", new Color(0.75f, 0.45f, 1f), Art.RingTex, 2);
            mark = Sign("Mark", Look.Decal("Mark", Look.Glow(Effects.Leaf, Art.Runes), Root), 0.1f, foot * 1.25f);
            link = Sign("Link", Look.Decal("Link", Look.Glow(Effects.Life, Art.Runes), Root), 0.1f, foot * 1.15f);
            trapMat = Look.Clear(friend ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.8f, 0.2f), Art.Trap);
            trap = Sign("Trap", Look.Decal("Trap", trapMat, Root), 0.12f, Mathf.Max(1.25f, foot * 1.75f));
            foreach (GameObject g in new[] { shield, reflect, fortress, frost, stun, silence, mark, link, trap }) g.SetActive(false);

            if (!info.Monster) Dress(out wingL, out wingR);
            Play("Idle", 0);
        }

        // ---------------- building ----------------

        GameObject Sign(string name, GameObject g, float height, float size = 0)
        {
            g.name = name;
            g.transform.localPosition = Vector3.up * height;
            if (size > 0) g.transform.localScale = Vector3.one * size;
            var r = g.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        GameObject Orbit(string name, Color c, Texture2D tex, int count)
        {
            var g = new GameObject(name);
            g.transform.SetParent(Root, false);
            g.transform.localPosition = Vector3.up * (Info.Height + 0.25f);
            Material m = Look.Glow(c, tex);
            for (int i = 0; i < count; i++)
            {
                GameObject s = Look.Decal("Star", m, g.transform);
                s.transform.localPosition = Quaternion.Euler(0, i * 360f / count, 0) * Vector3.forward * 0.42f;
                s.transform.localScale = Vector3.one * 0.22f;
            }
            return g;
        }

        void Hold(string shape, Transform bone, float size, float up = 0)
        {
            if (bone == null) return;
            Material m = Look.Lit(Color.white);
            m.SetColor("_Emission", Color.white * 0.12f);
            Transform t = Look.Mesh(shape, Shapes.Get(shape), m, bone).transform;
            float k = size / Mathf.Max(0.0001f, bone.lossyScale.x);
            t.localScale = Vector3.one * k;
            if (up != 0) t.position = bone.position + Vector3.up * up;
        }

        void Dress(out GameObject left, out GameObject right)
        {
            left = right = null;
            Cosmetic wings = Cosmetics.Get(look.Wings);
            if (wings != null && wings.Style > 0)
            {
                Material m = wings.Style == 3 ? Look.Lit(Look.Rgb(wings.Tint)) : Look.Glow(Look.Rgb(wings.Tint, 0.85f));
                left = Look.Mesh("WingL", Shapes.Get("wing" + wings.Style), m, Root);
                right = Look.Mesh("WingR", Shapes.Get("wing" + wings.Style), m, Root);
                left.transform.localPosition = new Vector3(-0.1f, 1.05f, -0.32f);
                right.transform.localPosition = new Vector3(0.1f, 1.05f, -0.32f);
            }
            if (hand == null) return;
            swingTrail = new GameObject("Trail").AddComponent<TrailRenderer>();
            swingTrail.transform.SetParent(hand, false);
            swingTrail.transform.localPosition = Vector3.up * (0.9f / Mathf.Max(0.0001f, hand.lossyScale.x));
            swingTrail.sharedMaterial = Look.Glow(Color.white, Art.Soft);
            Color c = look.Weapon >= 2 ? Look.Rgb(Items.RarityColor[look.Weapon]) : new Color(0.8f, 0.9f, 1f);
            swingTrail.startColor = new Color(c.r, c.g, c.b, 0.7f); swingTrail.endColor = new Color(c.r, c.g, c.b, 0);
            swingTrail.startWidth = 0.4f; swingTrail.endWidth = 0; swingTrail.time = 0.16f;
            swingTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            swingTrail.emitting = false;
        }

        static Transform Find(Transform t, string name)
        {
            foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
            return null;
        }

        void PrepareClips(Transform model)
        {
            anim.playAutomatically = false;
            // The torso of a hero is turned after the animation, so the animation must run every frame.
            anim.cullingType = Info.Monster ? AnimationCullingType.BasedOnRenderers : AnimationCullingType.AlwaysAnimate;
            var found = new List<AnimationState>();
            foreach (AnimationState s in anim) found.Add(s);
            Transform spine = Find(model, "spine");
            foreach (AnimationState s in found)
            {
                string key = s.name.Substring(s.name.LastIndexOf('|') + 1);
                clips[key] = s.name;
                s.wrapMode = key == "Idle" || key == "Running_A" || key == "Blocking" ? WrapMode.Loop : WrapMode.ClampForever;
                if (spine == null || System.Array.IndexOf(UpperClips, key) < 0) continue;
                // The same swing for the upper body only, so the legs keep running.
                string copy = "up." + key;
                anim.AddClip(s.clip, copy);
                AnimationState u = anim[copy];
                if (u == null) continue;
                u.layer = 2;
                u.wrapMode = WrapMode.Once;
                u.AddMixingTransform(spine, true);
                clips[copy] = copy;
            }
        }

        void TakeGuns(Transform model)
        {
            spine = Find(model, "spine"); chest = Find(model, "chest");
            armR = Find(model, "upperarm.r"); foreR = Find(model, "lowerarm.r"); handR = Find(model, "hand.r");
            armL = Find(model, "upperarm.l"); foreL = Find(model, "lowerarm.l"); handL = Find(model, "hand.l");
            if (hand == null || spine == null || chest == null || armR == null || foreR == null || handR == null || armL == null || foreL == null || handL == null) return;
            Cosmetic skin = Cosmetics.Get(look.Skin);
            for (int i = 0; i < 2; i++)
            {
                int id = i == 0 ? look.Gun : look.Side;
                if (Guns.Get(id).Kind == GunKind.Blade) continue;
                models[i] = GunArt.Get(id);
                Material m = Look.Lit(skin != null ? Look.Rgb(skin.Tint) : Color.white);
                Color rim = skin != null && skin.Style == 2 ? Look.Rgb(skin.Tint) * 1.5f : new Color(0.55f, 0.65f, 0.85f, 0.6f);
                m.SetColor("_RimColor", rim);
                m.SetFloat("_RimPower", skin != null && skin.Style == 2 ? 1.8f : 3.5f);
                if (skin != null && skin.Style == 2) m.SetColor("_Emission", Look.Rgb(skin.Tint) * 0.22f);
                guns[i] = Look.Mesh("Gun", models[i].Mesh, m, Root);
                guns[i].transform.localScale = Vector3.one * 1.2f;
            }
            Take(0);
        }

        // Shows the weapon of this hand: 0 the main gun, 1 the light one.
        void Take(int slot)
        {
            if (held == slot) return;
            if (held >= 0) dip = 1;
            held = slot;
            for (int i = 0; i < 2; i++) if (guns[i] != null) guns[i].SetActive(i == slot);
            foreach (Renderer r in blades) r.enabled = models[slot] == null;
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

        // ---------------- every tick and frame ----------------

        public static Vector3 Pos(V2 p) { return new Vector3(p.X, 0, p.Z); }
        public float Height { get { return Info.Height; } }
        public void Snap(Fighter f)
        {
            from = to = Root.position = Pos(f.Pos);
            if (f.Facing.Len > 0.1f) Root.rotation = Quaternion.LookRotation(Pos(f.Facing));
        }
        public void AfterTick(Fighter f)
        {
            Vector3 p = Pos(f.Pos);
            from = (p - to).sqrMagnitude > 6 ? p : to;        // a teleport does not slide
            to = p;
        }

        public void Draw(Fighter f, float alpha, Particles dust)
        {
            float dt = Time.deltaTime;
            age += dt;
            Vector3 before = Root.position;
            Root.position = Vector3.Lerp(from, to, alpha);
            float speed = dt > 0 ? (Root.position - before).magnitude / dt : 0;
            if (dead && f.Alive) Revive(f);
            else if (!dead && !f.Alive && !Info.Monster) Die();
            Turn(f, dt);
            busy -= dt;
            flash = Mathf.Max(0, flash - dt * 6);
            squash = Mathf.MoveTowards(squash, 0, dt * 4);
            recoil = Mathf.Max(0, recoil - dt * 5);
            ShowStatus(f, dust, dt);

            // Weight: lean into the run, sink before a heavy cast, shake when hit.
            bool rush = f.DashTime > 0;
            lean = Mathf.Lerp(lean, rush ? 22 : f.Moving ? (backwards ? -5 : 7) : 0, 1 - Mathf.Exp(-12 * dt));
            float gather = f.CastSlot >= 0 && f.CastTotal > 0 ? 1 - f.CastTime / f.CastTotal : 0;
            float breathe = Info.Fixed ? Mathf.Sin(age * 2) * 0.015f : 0;
            scaler.localRotation = Quaternion.Euler(lean, 0, 0);
            scaler.localPosition = Root.InverseTransformDirection(hitFrom) * (recoil * 0.14f) - Vector3.up * sink;
            if (baseScale == Vector3.zero) baseScale = scaler.localScale;
            float low = 1 - gather * 0.08f - squash * 0.12f + breathe;
            scaler.localScale = Vector3.Scale(baseScale, new Vector3(2 - low, low, 2 - low));

            if (wingL != null)
            {
                float flap = Mathf.Sin(age * (f.Moving ? 9 : 2.4f)) * (f.Moving ? 24 : 12) + 28;
                wingR.transform.localRotation = Quaternion.Euler(0, flap, 0);
                wingL.transform.localRotation = Quaternion.Euler(0, 180 - flap, 0);
            }
            if (swingTrail != null && busy <= 0) swingTrail.emitting = false;
            if (rush && dust != null && Particles.Now(50)) dust.One(Kind.Smoke, Root.position + Vector3.up * 0.2f, Vector3.up * 0.3f, new Color(0.8f, 0.78f, 0.7f, 0.35f), 0.7f, 0.45f);
            else if (f.Moving && speed > 2 && dust != null && Particles.Now(5)) dust.One(Kind.Smoke, Root.position + Vector3.up * 0.05f, Vector3.up * 0.3f, new Color(0.7f, 0.7f, 0.7f, 0.2f), 0.4f, 0.5f);
            if (f.Hidden && f.Team != 0) Root.position = new Vector3(0, -60, 0);         // in tall grass: nobody of this team sees it
            if (dead)
            {
                if (age - diedAt > 1 && !Info.Boss) sink += dt * 0.9f;
                return;
            }
            if (busy > 0) return;
            if (f.Moving && !Info.Fixed)
            {
                Loop("Running_A");
                string run;
                // Feet follow the real speed, and walk backwards when the hero faces the enemy.
                if (anim != null && clips.TryGetValue("Running_A", out run)) anim[run].speed = Mathf.Clamp(speed / (3.6f * Mathf.Max(1, Info.Height / 1.75f)), 0.4f, 1.7f) * (backwards || Vector3.Dot(Root.forward, (to - from).normalized) < -0.3f ? -1 : 1);
            }
            else Loop(f.Shield > 0 || f.Has(Status.Reflect) ? "Blocking" : "Idle");
        }
        Vector3 baseScale;
        float diedAt;
        bool backwards;

        static float Yaw(Vector3 v) { return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; }

        // Monsters look where they strike. Heroes run where they run and turn only the torso to the target.
        void Turn(Fighter f, float dt)
        {
            backwards = false;
            if (f.Facing.Len < 0.1f || Info.Fixed) return;
            float face = Yaw(Pos(f.Facing)), legs = face;
            Vector3 step = to - from;
            if (held >= 0 && f.Alive && f.Moving && f.DashTime <= 0 && step.sqrMagnitude > 0.0004f)
            {
                float walk = Yaw(step);
                backwards = Mathf.Abs(Mathf.DeltaAngle(face, walk)) > 105;
                legs = face + Mathf.Clamp(Mathf.DeltaAngle(face, backwards ? walk + 180 : walk), -70, 70);
            }
            Root.rotation = Quaternion.Slerp(Root.rotation, Quaternion.Euler(0, legs, 0), 1 - Mathf.Exp(-15 * dt));
            gunYaw = Mathf.LerpAngle(gunYaw, face, 1 - Mathf.Exp(-24 * dt));
            if (f.Trigger > 0 || f.Aiming > 0) hot = 1.1f;
            hot -= dt;
            loading = Mathf.MoveTowards(loading, f.Reloading > 0 ? 1 : 0, dt * 6);
            if (f.Armed && held >= 0) Take(f.Held);
        }

        // ---------------- after the animation: torso, gun and arms ----------------

        static readonly Quaternion GripR = Quaternion.LookRotation(Vector3.right, Vector3.forward), GripL = Quaternion.LookRotation(Vector3.up, Vector3.right), InSlot = Quaternion.LookRotation(Vector3.left, Vector3.up);

        public Vector3 Muzzle { get { return held >= 0 && models[held] != null && hold > 0.3f ? guns[held].transform.TransformPoint(models[held].Muzzle) : Root.position + Vector3.up * 0.95f + Quaternion.Euler(0, gunYaw, 0) * Vector3.forward * 0.6f; } }

        // Call from LateUpdate.
        public void Late()
        {
            if (held < 0) return;
            float dt = Time.deltaTime;
            acting -= dt;
            kick = Mathf.Max(0, kick - dt * 9);
            dip = Mathf.Max(0, dip - dt * 4.5f);
            GunArt.Model m = models[held];
            hold = Mathf.MoveTowards(hold, m == null || dead || acting > 0 ? 0 : 1, dt * 7);
            raised = Mathf.MoveTowards(raised, hot > 0 ? 1 : 0, dt * 7);
            if (dead) { if (m != null) { guns[held].transform.position = hand.position; guns[held].transform.rotation = hand.rotation * InSlot; } return; }

            float twist = Mathf.DeltaAngle(Root.eulerAngles.y, gunYaw);
            spine.rotation = Quaternion.AngleAxis(twist * 0.55f, Vector3.up) * spine.rotation;
            chest.rotation = Quaternion.AngleAxis(twist * 0.45f, Vector3.up) * chest.rotation;
            if (m == null) return;

            float k = scaler.lossyScale.x, low = 1 - raised;
            // Resting guns point to the ground, a reload tips them, a swap pulls them up from the hip.
            Quaternion aim = Quaternion.Euler(low * 30 + dip * 65 - loading * 16 - kick * 8, gunYaw - low * 32, loading * 28);
            Quaternion level = Quaternion.Euler(0, gunYaw, 0);
            Vector3 right = level * Vector3.right, ahead = level * Vector3.forward;
            Vector3 at = chest.position + Vector3.up * ((0.04f - 0.05f * low) * k) + right * ((m.OneHand ? 0.1f : 0.15f) * k) + ahead * ((m.OneHand ? 0.38f : 0.23f) * k - kick * 0.09f);
            Transform gun = guns[held].transform;
            if (hold < 1) { at = Vector3.Lerp(hand.position, at, hold); aim = Quaternion.Slerp(hand.rotation * InSlot, aim, hold); }
            gun.position = at;
            gun.rotation = aim;
            if (hold <= 0.01f) return;

            Vector3 up = aim * Vector3.up, side = aim * Vector3.right, front = aim * Vector3.forward;
            Reach(armR, foreR, handR, at - front * (0.09f * k) + side * (0.07f * k), right * 0.7f + Vector3.down - ahead * 0.3f, hold);
            handR.rotation = Quaternion.Slerp(handR.rotation, aim * GripR, hold);
            Vector3 fore = gun.TransformPoint(m.Fore) - side * (0.07f * k) - up * (0.02f * k);
            if (loading > 0) fore -= (up * (0.1f + 0.07f * Mathf.Sin(age * 11)) + front * 0.12f) * loading;       // the left hand works at the magazine
            Reach(armL, foreL, handL, fore, Vector3.down - right * 0.7f, hold);
            handL.rotation = Quaternion.Slerp(handL.rotation, aim * GripL, hold);
        }

        // Bends one arm so that the hand reaches a point. "pole" is the side where the elbow goes.
        static void Reach(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole, float weight)
        {
            Vector3 root = upper.position, dir = target - root;
            float a = (lower.position - root).magnitude, b = (end.position - lower.position).magnitude, d = Mathf.Clamp(dir.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.002f);
            dir = dir.normalized;
            Vector3 side = Vector3.ProjectOnPlane(pole, dir).normalized;
            float cos = Mathf.Clamp((a * a + d * d - b * b) / (2 * a * d), -1, 1);
            Vector3 elbow = root + dir * (a * cos) + side * (a * Mathf.Sqrt(1 - cos * cos));
            upper.rotation = Quaternion.Slerp(upper.rotation, Quaternion.FromToRotation(lower.position - root, elbow - root) * upper.rotation, weight);
            lower.rotation = Quaternion.Slerp(lower.rotation, Quaternion.FromToRotation(end.position - lower.position, root + dir * d - lower.position) * lower.rotation, weight);
        }

        // One shot leaves the gun.
        public void Recoil(GunDef g) { hot = 1.1f; kick = Mathf.Min(1.4f, kick + (g.Rate * g.Burst > 6 ? 0.45f : g.Kind == GunKind.Rail || g.Kind == GunKind.Pellets || g.Kind == GunKind.Lob ? 1.4f : 0.9f)); }

        public void Revive(Fighter f)
        {
            dead = false;
            sink = busy = acting = 0;
            playing = upper = "";
            ring.color = ringColor;
            Snap(f);
            gunYaw = Root.eulerAngles.y;
            Loop("Idle");
        }

        void ShowStatus(Fighter f, Particles dust, float dt)
        {
            Color c = f.Slow > 0 ? tint * new Color(0.6f, 0.85f, 1.1f) : f.Has(Status.Poison) ? tint * new Color(0.75f, 1f, 0.6f) : tint;
            if (Info.Boss && f.Phase >= 3) c = Color.Lerp(c, new Color(1f, 0.6f, 0.5f), 0.25f + 0.2f * Mathf.Sin(age * 5));
            body.color = c;
            body.SetColor("_Flash", new Color(1f, 0.92f, 0.85f, flash * (Info.Monster ? 0.75f : 0.5f)));
            if (!Info.Monster) body.SetColor("_RimColor", f.Hidden ? new Color(0.3f, 1f, 0.7f, 1.6f) : f.Has(Status.Immune) ? new Color(1f, 0.95f, 0.7f, 2) : new Color(0.5f, 0.7f, 1f, 0.9f));
            bool marked = f.Alive && f.MarkTime > 0;
            trap.SetActive(marked);
            if (marked)
            {
                // Shoot from the open side of this ring to close the rune trap.
                trap.transform.rotation = Quaternion.LookRotation(Pos(f.MarkSide));
                Color t = trapMat.color; t.a = Mathf.Clamp01(f.MarkTime * 2.5f) * (0.75f + 0.25f * Mathf.Sin(age * 14)); trapMat.color = t;
            }
            bool up = f.Alive;
            shield.SetActive(up && f.Shield > 0);
            reflect.SetActive(up && f.Has(Status.Reflect));
            fortress.SetActive(up && f.Has(Status.Fortress));
            frost.SetActive(up && (f.Slow > 0 || f.Root > 0));
            stun.SetActive(up && (f.Stun > 0 || f.Has(Status.Fear)));
            silence.SetActive(up && f.Has(Status.Silence));
            mark.SetActive(up && (f.Has(Status.Marked) || f.Has(Status.Vulnerable)));
            link.SetActive(up && f.Has(Status.Link));
            if (stun.activeSelf) stun.transform.Rotate(0, 260 * dt, 0);
            if (silence.activeSelf) silence.transform.Rotate(0, -160 * dt, 0);
            if (mark.activeSelf) mark.transform.Rotate(0, 90 * dt, 0);
            if (link.activeSelf) link.transform.Rotate(0, -60 * dt, 0);
            if (fortress.activeSelf) fortress.transform.Rotate(0, 50 * dt, 0);
            if (dust == null || !up) return;
            Vector3 mid = Root.position + Vector3.up * (Info.Height * 0.5f) + Random.insideUnitSphere * Info.Body;
            if (f.Has(Status.Burn) && Particles.Now(16)) dust.One(Kind.Flame, mid, Vector3.up * 1.2f, Effects.Fire, 0.6f, 0.4f);
            if (f.Has(Status.Poison) && Particles.Now(9)) dust.One(Kind.Glow, mid, Vector3.up * 0.8f, Effects.Poison, 0.25f, 0.7f);
            if (f.Has(Status.Haste) && Particles.Now(20)) dust.One(Kind.Leaf, mid, Vector3.up * 0.3f, Effects.Leaf, 0.18f, 0.4f);
            Ambient(dust);
        }

        // Bought auras, high levels and boss presence. Quiet on purpose, so warnings stay easy to see.
        public void Ambient(Particles dust)
        {
            Vector3 p = Root.position;
            if (Info.Boss && Particles.Now(8)) dust.One(Kind.Glow, p + Random.insideUnitSphere * Info.Height * 0.4f + Vector3.up, Vector3.up * 0.9f, Look.Rgb(Info.Tint == 0xFFFFFF ? 0xFFB070 : Info.Tint) * 0.8f, 0.35f, 0.9f);
            if (Info.Fixed && Info.Prop != "cart" && Particles.Now(5)) dust.One(Kind.Glow, p + Random.insideUnitSphere * 0.6f + Vector3.up, Vector3.up * 0.7f, Look.Rgb(Info.Tint), 0.28f, 0.9f);
            if (Info.Monster) return;
            Cosmetic aura = Cosmetics.Get(look.Aura);
            if (aura != null && aura.Style > 0 && Particles.Now(aura.Style == 1 ? 2.5f : 9))
            {
                Color c = Look.Rgb(aura.Tint);
                if (aura.Style == 1) dust.One(Kind.Ring, p + Vector3.up * 0.1f, Vector3.zero, c * 0.7f, 2.1f, 1);
                else dust.Circle(aura.Style == 2 ? Kind.Flame : Kind.Glow, p + Vector3.up * 0.1f, 0.7f, 1, c, 1.1f, 0, aura.Style == 2 ? 0.35f : 0.22f, 1);
            }
            if (look.Evolution >= 1 && Particles.Now(1.5f * look.Evolution)) dust.One(Kind.Glow, p + Random.insideUnitSphere * 0.5f + Vector3.up, Vector3.up * 0.5f, look.Evolution >= 3 ? Effects.Gold : new Color(0.5f, 0.75f, 1f), 0.16f, 1.1f);
        }

        // Standing on the pedestal.
        public void Idle(Particles dust)
        {
            float dt = Time.deltaTime;
            age += dt;
            busy -= dt;
            gunYaw = Root.eulerAngles.y;
            if (busy <= 0) Loop("Idle");
            if (wingL != null)
            {
                float flap = Mathf.Sin(age * 2.4f) * 12 + 28;
                wingR.transform.localRotation = Quaternion.Euler(0, flap, 0);
                wingL.transform.localRotation = Quaternion.Euler(0, 180 - flap, 0);
            }
            if (swingTrail != null && busy <= 0) swingTrail.emitting = false;
            Ambient(dust);
        }

        // ---------------- actions ----------------

        public void Hurt(Vector3 push, float share)
        {
            // Many small hits per second: only a strong one lights up the whole body.
            flash = Mathf.Max(flash, Mathf.Clamp01(0.22f + share * 7));
            recoil = Mathf.Max(recoil, Mathf.Min(1, 0.15f + share * 6));
            squash = Mathf.Max(squash, Mathf.Min(1, 0.1f + share * 7));
            hitFrom = push;
            if (share > 0.1f && !Info.Boss && held < 0 && busy <= 0) Act("Hit_A", 0.25f, 1.6f, true);
        }

        public void Die() { if (dead) return; Play("Death_A", 99, 1.2f); dead = true; diedAt = age; ring.color = Color.clear; }
        public void Cheer() { if (!dead) { Play("Cheer", 99); acting = 99; } }
        public void Preview(string clip) { Play(clip, 0.9f, 1.4f); }

        public void Swing(bool shot, bool moving)
        {
            string clip = shot ? (Info.Id == ClassId.Hunter && !Info.Monster || Info.Brain == Brain.Ranged ? "2H_Ranged_Shoot" : "Spellcast_Shoot")
                               : Info.Monster && !Info.Boss ? "Unarmed_Melee_Attack_Punch_A" : "1H_Melee_Attack_Slice_Horizontal";
            Act(clip, 0.4f, 1.9f, moving);
            if (!shot && swingTrail != null) { swingTrail.Clear(); swingTrail.emitting = true; }
        }

        public void Windup(Effect e, float time)
        {
            string clip = Raised(e) ? "Spellcast_Raise" : e == Effect.PiercingArrow || e == Effect.TripleShot ? "2H_Ranged_Shoot" : e == Effect.ShieldUp || e == Effect.Charge ? "Blocking" : e == Effect.Whirl ? "2H_Melee_Attack_Spin" : "Spellcast_Raise";
            Play(clip, time, Mathf.Clamp(0.55f / Mathf.Max(0.1f, time), 0.3f, 2.4f));
        }

        static bool Raised(Effect e)
        {
            switch (e)
            {
                case Effect.Slam: case Effect.Shockwave: case Effect.RockFall: case Effect.Heal: case Effect.Meteor: case Effect.RuneWall: case Effect.MeteorRain: case Effect.SnareField: case Effect.SolarCollapse:
                case Effect.AncestralStorm: case Effect.SpiritTotem: case Effect.Citadel: case Effect.Summon: case Effect.Portal: case Effect.HealingRoots: case Effect.IceBurst: case Effect.FlameSectors:
                case Effect.FireBarrier: case Effect.EmberSeal: case Effect.StormThread: case Effect.MendAlly: case Effect.BreakFloor: case Effect.ToxicBurst: case Effect.HuntersMark: return true;
                default: return false;
            }
        }

        public void Cast(Effect e, bool moving)
        {
            switch (e)
            {
                case Effect.Whirl: Play("2H_Melee_Attack_Spin", 0.5f, 2.4f); break;
                case Effect.TripleShot: case Effect.PiercingArrow: case Effect.ArrowVolley: case Effect.FalconDive: Act("2H_Ranged_Shoot", 0.4f, 1.8f, moving); break;
                case Effect.Roll: case Effect.Dodge: case Effect.CinderStep: Play("Dodge_Forward", 0.28f, 1.7f); break;
                case Effect.Charge: Play("Running_A", 0.4f, 2.2f); break;
                case Effect.ShieldUp: case Effect.Counterguard: Play("Blocking", 0.4f); break;
                case Effect.ShieldBash: case Effect.IronHook: case Effect.Ambush: Act("1H_Melee_Attack_Slice_Horizontal", 0.4f, 2f, moving); break;
                default: if (Raised(e)) Act("Spellcast_Raise", 0.55f, 2.2f, moving); else Act("Spellcast_Shoot", 0.45f, 1.7f, moving); break;
            }
        }

        // While running, only the upper body swings.
        void Act(string clip, float lockTime, float speed, bool moving)
        {
            acting = lockTime + 0.05f;
            string name;
            if (!moving || !clips.TryGetValue("up." + clip, out name)) { Play(clip, lockTime, speed); return; }
            if (dead) return;
            AnimationState s = anim[name];
            s.speed = speed;
            s.time = 0;
            upper = name;
            anim.CrossFade(name, 0.06f);
        }

        void Loop(string clip) { if (playing != clip) Play(clip, 0); }

        void Play(string clip, float lockTime, float speed = 1f)
        {
            if (dead) return;
            playing = clip;
            busy = lockTime;
            if (lockTime > 0) acting = Mathf.Max(acting, lockTime);
            string name;
            if (anim == null || !clips.TryGetValue(clip, out name)) return;
            if (lockTime > 0 && upper != "") { anim.Blend(upper, 0, 0.05f); upper = ""; }
            AnimationState s = anim[name];
            s.speed = speed;
            if (lockTime > 0) s.time = 0;
            anim.CrossFade(name, 0.1f);
        }

        public void Destroy() { Look.Remove(Root.gameObject, true); }
    }

    // Joins the parts of a character into one skinned mesh, once per model: twenty heroes then cost twenty draw calls and not two hundred.
    static class BodyMesh
    {
        class Joined { public Mesh Mesh; public string[] Bones; }
        static readonly Dictionary<string, Joined> made = new Dictionary<string, Joined>();

        public static void Join(GameObject model, string file, Material mat, System.Predicate<MeshRenderer> wanted)
        {
            SkinnedMeshRenderer[] parts = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (parts.Length == 0) return;
            var hard = new List<MeshRenderer>();
            foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true)) if (wanted(r)) hard.Add(r);
            Joined j;
            if (!made.TryGetValue(file, out j)) made[file] = j = Make(parts, hard);
            if (j == null) return;                  // the meshes cannot be read: keep the separate parts
            var at = new Dictionary<string, Transform>();
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) at[t.name] = t;
            var bones = new Transform[j.Bones.Length];
            for (int i = 0; i < bones.Length; i++) if (!at.TryGetValue(j.Bones[i], out bones[i])) return;
            SkinnedMeshRenderer s = new GameObject("Body").AddComponent<SkinnedMeshRenderer>();
            s.transform.SetParent(model.transform, false);
            s.sharedMesh = j.Mesh;
            s.bones = bones;
            s.sharedMaterial = mat;
            s.localBounds = new Bounds(new Vector3(0, 1.1f, 0), new Vector3(3, 3, 3));
            foreach (SkinnedMeshRenderer r in parts) r.enabled = false;
            foreach (MeshRenderer r in hard) r.enabled = false;
        }

        static Joined Make(SkinnedMeshRenderer[] parts, List<MeshRenderer> hard)
        {
            var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            var weights = new List<BoneWeight>(); var bones = new List<string>(); var binds = new List<Matrix4x4>();
            System.Func<string, Matrix4x4, int> bone = (name, bind) =>
            {
                for (int i = 0; i < bones.Count; i++)
                {
                    if (bones[i] != name) continue;
                    float off = 0;
                    for (int k = 0; k < 16; k++) off = Mathf.Max(off, Mathf.Abs(binds[i][k] - bind[k]));
                    if (off < 0.0005f) return i;
                }
                bones.Add(name); binds.Add(bind);
                return bones.Count - 1;
            };
            System.Func<Mesh, int[], bool> add = (m, map) =>
            {
                int first = pos.Count, n = m.vertexCount;
                Vector2[] u = m.uv;
                BoneWeight[] w = m.boneWeights;
                pos.AddRange(m.vertices); nrm.AddRange(m.normals);
                for (int i = 0; i < n; i++)
                {
                    uv.Add(i < u.Length ? u[i] : Vector2.zero);
                    var b = new BoneWeight { boneIndex0 = map[0], weight0 = 1 };
                    if (w.Length == n) b = new BoneWeight { boneIndex0 = map[w[i].boneIndex0], boneIndex1 = map[w[i].boneIndex1], boneIndex2 = map[w[i].boneIndex2], boneIndex3 = map[w[i].boneIndex3], weight0 = w[i].weight0, weight1 = w[i].weight1, weight2 = w[i].weight2, weight3 = w[i].weight3 };
                    weights.Add(b);
                }
                foreach (int t in m.triangles) tris.Add(first + t);
                return true;
            };
            foreach (SkinnedMeshRenderer r in parts)
            {
                Mesh m = r.sharedMesh;
                if (m == null || !m.isReadable) return null;
                Matrix4x4[] own = m.bindposes;
                var map = new int[own.Length];
                for (int i = 0; i < map.Length; i++) map[i] = bone(r.bones[i].name, own[i]);
                add(m, map);
            }
            foreach (MeshRenderer r in hard)
            {
                Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
                if (m == null || !m.isReadable) return null;
                add(m, new[] { bone(r.name, Matrix4x4.identity) });
            }
            var all = new Mesh { name = "Body" };
            all.SetVertices(pos); all.SetNormals(nrm); all.SetUVs(0, uv); all.SetTriangles(tris, 0);
            all.boneWeights = weights.ToArray();
            all.bindposes = binds.ToArray();
            all.RecalculateBounds();
            return new Joined { Mesh = all, Bones = bones.ToArray() };
        }
    }
}
