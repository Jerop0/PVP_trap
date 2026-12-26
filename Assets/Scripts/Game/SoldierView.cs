using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Shows one soldier: real walking from motion capture, and everything above it calculated, so that the gun always points exactly where the bullets go.
    public class SoldierView
    {
        const int Pelvis = 0, Chest = 3, Neck = 4, Head = 5, LArm = 7, RArm = 11, LLeg = 14, RLeg = 18;
        public readonly Transform Root;
        public readonly PlayerInfo Info;
        readonly ModelFile.Man man;
        readonly Transform[] bones = new Transform[ModelFile.Bones];
        readonly SkinnedMeshRenderer[] bodies = new SkinnedMeshRenderer[2];
        readonly Material skin;
        class Held { public ModelFile.Gun Gun; public GameObject[] Level = new GameObject[2]; public Transform At; public Material Paint; public Weapon Weapon; }
        readonly Held[] arms = new Held[3];

        readonly Quaternion[] turn = new Quaternion[ModelFile.Bones], local = new Quaternion[ModelFile.Bones], other = new Quaternion[ModelFile.Bones];
        readonly Vector3[] joint = new Vector3[ModelFile.Bones];
        float legYaw, phase, speed, idle, kick, flash, ready = 1, cut = 9, thrown = 9, sprint, sway, air, swapped = 9, hitSide, hitTime = 9;
        Vector3 gunAt; Quaternion gunTurn = Quaternion.identity;
        int shown = -1, level = -1;
        public bool Hidden;                 // inside a scope the own soldier is not drawn
        public string Dance;                // a celebration, or null
        float danceTime;
        public Ragdoll Doll { get; private set; }

        public SoldierView(PlayerInfo info, Transform parent = null)
        {
            Info = info;
            Man who = Men.All[info.Man];
            man = ModelFile.OfMan(who.Key);
            Root = new GameObject("Soldier " + who.Key).transform;
            Root.SetParent(parent, false);
            for (int i = 0; i < bones.Length; i++) { bones[i] = new GameObject("b" + i).transform; bones[i].SetParent(Root, false); bones[i].localPosition = man.Rest[i]; }
            bool dark = who.Key == "swat" || who.Key == "commando" || who.Key == "riot" || who.Key == "guard" || who.Key == "agent";
            skin = Look.Paint(man.Skin, Cosmetics.Get(info.Outfit), true, dark ? 0.012f : 0.03f, dark ? 0.2f : 0.42f);
            // Black uniforms get more light, otherwise nobody sees the pockets.
            skin.color = dark ? new Color(1.55f, 1.55f, 1.6f, 1) : new Color(1.06f, 1.06f, 1.06f, 1);
            for (int i = 0; i < 2; i++)
            {
                var g = new GameObject("Body " + i); g.transform.SetParent(Root, false);
                var r = g.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = man.Near[i]; r.bones = bones; r.rootBone = Root; r.sharedMaterial = skin; r.updateWhenOffscreen = false;
                r.localBounds = new Bounds(new Vector3(0, 0.9f, 0), new Vector3(2.6f, 2.6f, 2.6f));
                bodies[i] = r;
            }
            for (int i = 0; i < 3; i++) arms[i] = Make(Weapons.All[info.Arms[i]], Cosmetics.Get(info.Skins[i]));
            for (int i = 0; i < turn.Length; i++) turn[i] = local[i] = Quaternion.identity;
        }

        Held Make(Weapon w, Cosmetic c)
        {
            var h = new Held { Gun = ModelFile.OfGun(w.Key), Weapon = w, At = new GameObject("Weapon " + w.Key).transform };
            h.At.SetParent(Root, false);
            h.Paint = Look.Paint(h.Gun.Skin, c, false);
            for (int i = 0; i < 2; i++) h.Level[i] = Look.Mesh("Level " + i, h.Gun.Near[i], h.Paint, h.At);
            return h;
        }

        public Vector3 Muzzle { get { Held h = arms[Mathf.Max(0, shown)]; return h.At.TransformPoint(h.Gun.Muzzle); } }
        public Vector3 Top { get { return Root.TransformPoint(joint[Head]) + Vector3.up * 0.42f; } }
        public Vector3 Middle { get { return Root.TransformPoint(joint[Chest]); } }

        // ---------------- things that happen ----------------

        public void Fired(Weapon w) { kick = Mathf.Min(1.2f, kick + Mathf.Clamp(w.Kick * 0.35f, 0.18f, 1)); }
        public void Slash() { cut = 0; }
        public void Throw() { thrown = 0; }
        public void Swap() { swapped = 0; }
        public void Hurt(float share, float side) { flash = Mathf.Max(flash, 0.25f + share); hitTime = 0; hitSide = side; }
        public void Die(Vector3 push, Vector3 at) { if (Doll == null) Doll = new Ragdoll(Root, man.Rest, joint, turn, push, at); }
        public void Live() { Doll = null; flash = kick = 0; legYaw = 0; }

        // ---------------- every frame ----------------

        // yaw and pitch in degrees. step: which foot is in front, from the rules. eye: distance to the camera, for the level of detail.
        public void Show(Soldier s, Vector3 pos, float yaw, float pitch, float low, float step, float dt, float eye, World world)
        {
            kick = Mathf.MoveTowards(kick, 0, dt * 7); flash = Mathf.MoveTowards(flash, 0, dt * 4); cut += dt; thrown += dt; swapped += dt; hitTime += dt; idle += dt;
            skin.SetColor("_Flash", new Color(1, 0.25f, 0.2f, Mathf.Clamp01(flash)));
            float ghost = s.Cloak > 0 ? 0.88f : 0;
            skin.SetFloat("_Ghost", ghost);
            int want = eye < 13 ? 0 : 1;
            if (Doll != null)
            {
                Doll.Step(dt, world);
                Doll.Write(joint, turn);
                Apply(want, s.Held, true);
                return;
            }
            Root.position = pos;
            Root.rotation = Quaternion.Euler(0, yaw, 0);
            phase = step;
            Legs(s, yaw, low, dt);
            Body(s, pitch, low, dt);
            Apply(want, s.Held, false);
            arms[s.Held].Paint.SetFloat("_Ghost", ghost);
        }

        // On the pedestal in the menus.
        public void Pose(int held, float dt, string dance)
        {
            idle += dt; swapped += dt; kick = 0;
            var s = new Soldier { Held = held };
            s.Arms[0] = Info.Arms[0]; s.Arms[1] = Info.Arms[1]; s.Arms[2] = Info.Arms[2]; s.Hp = 100;
            if (dance != Dance) { Dance = dance; danceTime = 0; }
            Legs(s, 0, 0, dt);
            if (dance != null)
            {
                ModelFile.Move m = ModelFile.OfMove(dance);
                danceTime += dt;
                float t = m.Loop ? Mathf.Repeat(danceTime / m.Length, 1) : Mathf.Min(1, danceTime / m.Length);
                joint[0] = Sample(m, t, local);
                turn[0] = local[0];
                for (int i = 1; i < turn.Length; i++) { int p = ModelFile.Parent[i]; turn[i] = turn[p] * local[i]; joint[i] = joint[p] + turn[p] * (man.Rest[i] - man.Rest[p]); }
                Back(0);
                Apply(0, -1, false);
                return;
            }
            ready = 0;
            Body(s, 0, 0, dt);
            Apply(0, held, false);
        }

        void Apply(int want, int held, bool dead)
        {
            for (int i = 0; i < bones.Length; i++) { bones[i].localPosition = joint[i]; bones[i].localRotation = turn[i]; }
            for (int i = 0; i < 2; i++) { bool on = i == want && !Hidden; if (bodies[i].gameObject.activeSelf != on) bodies[i].gameObject.SetActive(on); }
            for (int a = 0; a < 3; a++)
            {
                // The rifle hangs on the back while the pistol or the knife is in the hand.
                bool hand = a == held, on = !Hidden && (hand || a == 0) && !(hand && dead && Doll != null && Doll.Age > 6);
                if (arms[a].At.gameObject.activeSelf != on) arms[a].At.gameObject.SetActive(on);
                if (!on) continue;
                for (int i = 0; i < 2; i++) if (arms[a].Level[i].activeSelf != (i == want)) arms[a].Level[i].SetActive(i == want);
                if (hand && !dead) { arms[a].At.localPosition = gunAt; arms[a].At.localRotation = gunTurn; }
                else if (hand) { Quaternion q = turn[13] * Quaternion.Euler(60, 0, 0); arms[a].At.localPosition = joint[13]; arms[a].At.localRotation = q; }
                else Back(a);
            }
            if (held != shown && held >= 0) { shown = held; swapped = Mathf.Min(swapped, 0.05f); }
        }
        void Back(int a) { arms[a].At.localPosition = joint[Chest] + turn[Chest] * new Vector3(0.10f, -0.05f, -0.21f); arms[a].At.localRotation = turn[Chest] * Quaternion.Euler(-68, 90, 0) * Quaternion.Euler(0, 0, 90); }

        // The points that count for hits, seen from the feet: measured by BodyMeasure, compared in the tests.
        public void Points(Vector3[] p)
        {
            p[Core.Body.Head] = joint[Head] + turn[Head] * new Vector3(0, 0.105f, 0.025f); p[Core.Body.Neck] = joint[Neck] + turn[Neck] * new Vector3(0, 0.02f, 0.01f); p[Core.Body.Chest] = joint[Chest] + turn[Chest] * new Vector3(0, 0.02f, 0.02f); p[Core.Body.Belly] = joint[1] + turn[1] * new Vector3(0, 0.03f, 0.02f);
            p[Core.Body.ShoulderR] = joint[RArm]; p[Core.Body.ElbowR] = joint[RArm + 1]; p[Core.Body.HandR] = joint[RArm + 2] + turn[RArm + 2] * RHandDir * 0.07f; p[Core.Body.ShoulderL] = joint[LArm]; p[Core.Body.ElbowL] = joint[LArm + 1]; p[Core.Body.HandL] = joint[LArm + 2] + turn[LArm + 2] * LHandDir * 0.07f;
            p[Core.Body.Hip] = joint[Pelvis]; for (int i = 0; i < 4; i++) { p[Core.Body.HipR + i] = joint[RLeg + i]; p[Core.Body.HipL + i] = joint[LLeg + i]; }
        }

        // ---------------- legs ----------------

        // Takes one moment (0..1) of a movement: rotations against the parent bone, returns the place of the hip.
        static Vector3 Sample(ModelFile.Move m, float t, Quaternion[] q)
        {
            float f = Mathf.Clamp01(t) * (m.Frames - 1); int a = Mathf.Min(m.Frames - 1, (int)f), b = Mathf.Min(m.Frames - 1, a + 1); f -= a;
            for (int i = 0; i < ModelFile.Bones; i++) q[i] = Quaternion.Slerp(m.Turn[a * ModelFile.Bones + i], m.Turn[b * ModelFile.Bones + i], f);
            return Vector3.Lerp(m.Hip[a], m.Hip[b], f);
        }
        static readonly Quaternion[] qa = new Quaternion[ModelFile.Bones], qb = new Quaternion[ModelFile.Bones];

        void Legs(Soldier s, float yaw, float low, float dt)
        {
            Vector3 v = Quaternion.Euler(0, -yaw, 0) * new Vector3(s.Vel.X, 0, s.Vel.Z);
            float now = Mathf.Min(7.5f, v.magnitude);
            speed = Mathf.MoveTowards(speed, now, dt * 28);
            bool back = v.z < -0.3f * now;
            float want = now > 0.35f ? Mathf.Atan2(back ? -v.x : v.x, back ? -v.z : v.z) * Mathf.Rad2Deg : 0;
            legYaw = Mathf.LerpAngle(legYaw, Mathf.Clamp(want, -88, 88), 1 - Mathf.Exp(-12 * dt));
            ModelFile.Move walk = ModelFile.OfMove("walk"), run = ModelFile.OfMove("run"), fast = ModelFile.OfMove("sprint"), a = speed < run.Speed ? walk : run, b = speed < run.Speed ? run : fast;
            float k = Mathf.Clamp01((speed - a.Speed) / (b.Speed - a.Speed));
            Vector3 hip = Vector3.Lerp(Sample(a, Mathf.Repeat(phase + a.Offset, 1), qa), Sample(b, Mathf.Repeat(phase + b.Offset, 1), qb), k);
            ModelFile.Move rest = ModelFile.OfMove("idle");
            float move = Mathf.Clamp01(speed / 1.4f);
            hip = Vector3.Lerp(Sample(rest, Mathf.Repeat(idle / rest.Length, 1), local), hip, move);
            for (int i = 0; i < local.Length; i++) local[i] = Quaternion.Slerp(local[i], Quaternion.Slerp(qa[i], qb[i], k), move);

            // kneeling: still like the motion capture, moving with bent knees
            float kneel = Mathf.Clamp01(low), lie = Mathf.Clamp01(low - 1), still = kneel * (1 - move);
            if (still > 0)
            {
                ModelFile.Move down = ModelFile.OfMove("crouch");
                Vector3 h = Sample(down, Mathf.Repeat(idle / down.Length, 1), other);
                hip = Vector3.Lerp(hip, h, still);
                for (int i = 0; i < local.Length; i++) local[i] = Quaternion.Slerp(local[i], other[i], still);
            }
            air = Mathf.MoveTowards(air, s.Ground ? 0 : 1, dt * (s.Ground ? 7 : 5));
            if (air > 0)
            {
                local[LLeg] = local[LLeg] * Quaternion.Euler(-38 * air, 0, 0); local[LLeg + 1] = local[LLeg + 1] * Quaternion.Euler(52 * air, 0, 0);
                local[RLeg] = local[RLeg] * Quaternion.Euler(-12 * air, 0, 0); local[RLeg + 1] = local[RLeg + 1] * Quaternion.Euler(66 * air, 0, 0);
            }
            Quaternion side = Quaternion.Euler(0, legYaw, 0);
            hip = side * new Vector3(hip.x, 0, hip.z) + Vector3.up * hip.y;
            joint[0] = hip; turn[0] = side * local[0];
            Chain(LLeg); Chain(RLeg);
            float sink = kneel * move * 0.34f * (1 - lie);
            if (sink > 0.01f)
            {
                Vector3 l = joint[LLeg + 2], r = joint[RLeg + 2]; Quaternion lf = turn[LLeg + 2], rf = turn[RLeg + 2];
                joint[0] = hip - Vector3.up * sink;
                joint[LLeg] = joint[0] + turn[0] * (man.Rest[LLeg] - man.Rest[0]); joint[RLeg] = joint[0] + turn[0] * (man.Rest[RLeg] - man.Rest[0]);
                Limb(LLeg, l, side * new Vector3(-0.25f, 0.2f, 1), lf); Limb(RLeg, r, side * new Vector3(0.25f, 0.2f, 1), rf);
            }
            if (lie > 0)
            {
                // flat on the belly, crawling with knees and elbows
                float crawl = Mathf.Clamp01(speed / 0.9f), w = phase * Mathf.PI * 4;
                Quaternion flat = Quaternion.Euler(86, 0, Mathf.Sin(w) * 7 * crawl);
                joint[0] = Vector3.Lerp(joint[0], new Vector3(0, 0.155f, -0.16f), lie);
                turn[0] = Quaternion.Slerp(turn[0], flat, lie);
                for (int i = 0; i < 2; i++)
                {
                    int leg = i == 0 ? LLeg : RLeg; float o = i == 0 ? 1 : -1, bend = Mathf.Max(0, Mathf.Sin(w + i * Mathf.PI)) * crawl;
                    turn[leg] = Quaternion.Slerp(turn[leg], Quaternion.Euler(88 - bend * 12, o * (10 + bend * 34), 0), lie);
                    turn[leg + 1] = Quaternion.Slerp(turn[leg + 1], Quaternion.Euler(90, o * (8 - bend * 40), 0), lie);
                    turn[leg + 2] = Quaternion.Slerp(turn[leg + 2], Quaternion.Euler(150, o * 12, 0), lie); turn[leg + 3] = Quaternion.Slerp(turn[leg + 3], turn[leg + 2], lie);
                    joint[leg] = joint[0] + turn[0] * (man.Rest[leg] - man.Rest[0]);
                    for (int j = 1; j < 4; j++) joint[leg + j] = joint[leg + j - 1] + turn[leg + j - 1] * (man.Rest[leg + j] - man.Rest[leg + j - 1]);
                }
            }
        }

        void Chain(int first)
        {
            for (int i = first; i < first + 4; i++) { int p = ModelFile.Parent[i]; turn[i] = turn[p] * local[i]; joint[i] = joint[p] + turn[p] * (man.Rest[i] - man.Rest[p]); }
        }

        // ---------------- body, head, arms and gun ----------------

        void Body(Soldier s, float pitch, float low, float dt)
        {
            Held h = arms[s.Held];
            Kind kind = h.Weapon.Kind;
            float lie = Mathf.Clamp01(low - 1), kneel = Mathf.Clamp01(low);
            bool running = speed > 5.8f && s.Vel.Len > 0.1f && s.Aiming < 0.1f && low < 0.3f;
            sprint = Mathf.MoveTowards(sprint, running ? 1 : 0, dt * 5);
            if (Dance == null && s.Hp > 0 && Time.time > 0) ready = Mathf.MoveTowards(ready, sprint > 0.5f ? 0 : 1, dt * 6);
            float use = ready, reload = s.Reloading > 0 ? 1 - Mathf.Clamp01(s.Reloading / Mathf.Max(0.1f, s.ReloadTotal)) : -1, heal = s.Healing > 0 ? 1 : 0;
            bool pistol = kind == Kind.Pistol, blade = kind == Kind.Knife;
            sway += dt * (1.6f + speed);
            float breathe = Mathf.Sin(idle * 1.7f) * 0.5f, bob = Mathf.Sin(phase * Mathf.PI * 4) * Mathf.Clamp01(speed / 4) * 1.6f, flinch = hitTime < 0.25f ? Mathf.Sin(hitTime / 0.25f * Mathf.PI) * 9 : 0;

            float twist = Mathf.Lerp(6, pistol ? 14 : blade ? -10 : 34, use) * (1 - lie * 0.6f), lean = Mathf.Lerp(5 + speed * 1.1f, 9 + speed * 0.6f, use) + kneel * 6 * (1 - lie);
            Quaternion chest = Quaternion.Euler(0, twist + hitSide * flinch, 0) * Quaternion.Euler(Mathf.Lerp(lean - pitch * 0.55f, 62 - pitch * 0.35f, lie) + breathe + flinch * 0.6f, 0, bob * 0.6f);
            Quaternion hip = turn[0];
            turn[1] = Quaternion.Slerp(hip, chest, 0.34f); turn[2] = Quaternion.Slerp(hip, chest, 0.67f); turn[3] = chest;
            for (int i = 1; i <= 3; i++) joint[i] = joint[i - 1] + turn[i - 1] * (man.Rest[i] - man.Rest[i - 1]);
            Quaternion head = Quaternion.Euler(Mathf.Lerp(4, 0, use) - pitch * 0.92f, s.Aiming > 0.5f && !pistol && !blade ? 6 * use : 0, s.Aiming > 0.5f && !pistol && !blade ? -9 * use : 0);
            joint[4] = joint[3] + turn[3] * (man.Rest[4] - man.Rest[3]); turn[4] = Quaternion.Slerp(chest, head, 0.55f);
            joint[5] = joint[4] + turn[4] * (man.Rest[5] - man.Rest[4]); turn[5] = head;
            foreach (int c in new[] { 6, 10 }) { joint[c] = joint[3] + turn[3] * (man.Rest[c] - man.Rest[3]); turn[c] = chest * Quaternion.Euler(0, c == 6 ? 8 * use : -6 * use, c == 6 ? -5 * use : 6 * use); joint[c + 1] = joint[c] + turn[c] * (man.Rest[c + 1] - man.Rest[c]); }

            // where the gun is
            Quaternion aim = Quaternion.Euler(-pitch, 0, 0);
            float drop = Mathf.Clamp01(1 - swapped / 0.28f) + (s.Swapping > 0.2f ? 0.4f : 0), up = s.Aiming * 0.035f;
            Vector3 shoulder = joint[RArm], hold, carry; Quaternion along = aim * Quaternion.Euler(-kick * 3.2f, 0, 0), rest;
            if (blade)
            {
                float t = Mathf.Clamp01(cut / 0.34f), swing = cut < 0.34f ? Mathf.Sin(t * Mathf.PI) : 0, sweep = cut < 0.34f ? Mathf.Lerp(65, -75, Mathf.SmoothStep(0, 1, t)) : 22;
                hold = shoulder + aim * new Vector3(-0.02f - (cut < 0.34f ? (t - 0.3f) * 0.45f : 0), -0.16f + swing * 0.10f, 0.30f + swing * 0.26f);
                along = aim * Quaternion.Euler(-18 + swing * 10, sweep, cut < 0.34f ? 70 : 20);
                carry = shoulder + new Vector3(0.04f, -0.34f, 0.18f + Mathf.Sin(phase * Mathf.PI * 2) * 0.16f); rest = Quaternion.Euler(20, 0, 30);
            }
            else if (pistol)
            {
                hold = joint[Neck] + aim * new Vector3(0.04f, -0.05f + up, 0.47f - kick * 0.05f);
                carry = shoulder + new Vector3(-0.05f, -0.33f, 0.20f); rest = Quaternion.Euler(48, -18, 0);
            }
            else
            {
                // the stock rests in the shoulder
                hold = shoulder + chest * new Vector3(-0.02f, 0.01f, 0.05f) + aim * new Vector3(0, -0.01f + up, -h.Gun.Butt * 0.98f - kick * 0.045f);
                // From the hip the gun is carried a little further out, so that the player sees it past the own shoulder.
                hold += aim * new Vector3(0.075f, -0.055f, 0.07f) * ((1 - s.Aiming) * (1 - lie));
                if (h.Weapon.Key == "minigun") { hold = shoulder + aim * new Vector3(-0.02f, -0.42f, 0.10f - kick * 0.02f); }
                carry = shoulder + new Vector3(-0.09f, -0.27f, 0.20f); rest = Quaternion.Euler(-14, -52, 12);
                if (Dance == null && speed < 0.5f && ready < 0.5f && sprint <= 0) { carry = shoulder + new Vector3(-0.10f, -0.30f, 0.17f); rest = Quaternion.Euler(28, -46, 0); }
            }
            if (reload >= 0 && !blade) { float r = Mathf.Sin(Mathf.Clamp01(reload * 1.15f) * Mathf.PI); along = along * Quaternion.Euler(-14 * r, 12 * r, 24 * r); hold += new Vector3(-0.02f, -0.05f, -0.03f) * r; }
            hold += new Vector3(0, -0.30f, -0.05f) * drop; along = along * Quaternion.Euler(35 * drop, 0, 0);
            hold += new Vector3(Mathf.Sin(phase * Mathf.PI * 2), Mathf.Abs(Mathf.Cos(phase * Mathf.PI * 2)), 0) * (0.010f * Mathf.Clamp01(speed / 4) * (1 - s.Aiming * 0.7f));
            gunAt = Vector3.Lerp(carry, hold, use); gunTurn = Quaternion.Slerp(rest, along, use);

            // right hand on the grip
            Vector3 gripAt = gunAt + gunTurn * (blade ? new Vector3(0, 0, -0.01f) : new Vector3(0.004f, -0.048f, -0.014f));
            Quaternion rh = Hand(gunTurn * (blade ? new Vector3(0.05f, -0.15f, 1) : new Vector3(0, -0.34f, 1)), gunTurn * (blade ? new Vector3(0, 1, 0.1f) : new Vector3(0, 1, 0.34f)), false);
            Limb(RArm, gripAt - rh * RHandDir * 0.083f + rh * RPalm * -0.012f, new Vector3(0.62f, -0.8f, -0.25f), rh, true);

            // left hand: on the handguard, around the pistol, at the magazine, at the wound or throwing
            Vector3 lt; Quaternion lh;
            if (blade || kind == Kind.Throw) { lt = joint[LArm] + new Vector3(0.05f, -0.30f, 0.24f - Mathf.Sin(phase * Mathf.PI * 2) * 0.14f); lh = Hand(new Vector3(0.35f, 0.1f, 0.9f), new Vector3(0, 1, 0), true); }
            else if (pistol) { lt = gunAt + gunTurn * new Vector3(-0.030f, -0.060f, 0.006f); lh = Hand(gunTurn * new Vector3(0.62f, -0.20f, 0.76f), gunTurn * new Vector3(0, 1, 0.2f), true); if (use < 0.5f) { lt = joint[LArm] + new Vector3(-0.03f, -0.45f, 0.10f - Mathf.Sin(phase * Mathf.PI * 2) * 0.16f); lh = Hand(new Vector3(0, -1, 0.35f), new Vector3(0, 0.3f, 1), true); } }
            else { lt = gunAt + gunTurn * (h.Gun.Fore + new Vector3(0, -0.012f, 0)); lh = Hand(gunTurn * new Vector3(0.80f, 0.20f, 0.52f), gunTurn * new Vector3(-0.52f, 0.12f, 0.84f), true); if (h.Weapon.Key == "minigun") lh = Hand(gunTurn * new Vector3(0.9f, 0, 0.2f), gunTurn * new Vector3(0, 0, 1), true); }
            if (reload >= 0 && !blade)
            {
                Vector3 mag = gunAt + gunTurn * (h.Gun.Mag + new Vector3(0, -0.05f, 0)), belt = joint[0] + new Vector3(-0.20f, 0.12f, 0.12f);
                float a = Mathf.SmoothStep(0, 1, reload / 0.22f), b = Mathf.SmoothStep(0, 1, (reload - 0.25f) / 0.22f), c = Mathf.SmoothStep(0, 1, (reload - 0.52f) / 0.2f), d = Mathf.SmoothStep(0, 1, (reload - 0.80f) / 0.18f);
                Vector3 at = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(lt, mag, a), belt, b), mag, c); lt = Vector3.Lerp(at, lt, d);
            }
            if (heal > 0) { lt = joint[Chest] + chest * new Vector3(0.05f, -0.02f, 0.22f + Mathf.Sin(idle * 7) * 0.02f); lh = Hand(chest * new Vector3(0.9f, 0, -0.3f), chest * new Vector3(0, 1, 0), true); }
            if (thrown < 0.5f)
            {
                float t = thrown / 0.5f; Vector3 behind = joint[LArm] + new Vector3(-0.12f, 0.22f, -0.22f), front = joint[LArm] + aim * new Vector3(0.05f, 0.25f, 0.50f);
                lt = t < 0.35f ? Vector3.Lerp(lt, behind, t / 0.35f) : t < 0.7f ? Vector3.Lerp(behind, front, (t - 0.35f) / 0.35f) : Vector3.Lerp(front, lt, (t - 0.7f) / 0.3f);
                lh = Hand(new Vector3(0, 1, 0.4f), new Vector3(0, -0.2f, 1), true);
            }
            Limb(LArm, lt - lh * LHandDir * 0.083f, new Vector3(-0.35f, -1, -0.1f), lh, true);
        }

        // Directions of the resting hands: to the knuckles, and to the thumb side.
        static readonly Vector3 RHandDir = new Vector3(0.611f, -0.727f, 0.316f), LHandDir = new Vector3(-0.611f, -0.727f, 0.316f), Thumb = new Vector3(0, 0, 1), RPalm = new Vector3(-0.765f, -0.644f, 0);
        static readonly Quaternion rRest = Quaternion.Inverse(Quaternion.LookRotation(RHandDir, Thumb)), lRest = Quaternion.Inverse(Quaternion.LookRotation(LHandDir, Thumb));
        static Quaternion Hand(Vector3 knuckles, Vector3 thumb, bool left) { return Quaternion.LookRotation(knuckles, thumb) * (left ? lRest : rRest); }

        // Two bones reach for a place. hint: where the elbow or the knee points.
        void Limb(int first, Vector3 goal, Vector3 hint, Quaternion end, bool arm = false)
        {
            Vector3 s = joint[first], ru = man.Rest[first + 1] - man.Rest[first], rf = man.Rest[first + 2] - man.Rest[first + 1], to = goal - s;
            float l1 = ru.magnitude, l2 = rf.magnitude, d = Mathf.Clamp(to.magnitude, Mathf.Abs(l1 - l2) + 0.02f, (l1 + l2) * 0.998f);
            Vector3 n = to.normalized, side = Vector3.ProjectOnPlane(hint, n).normalized;
            float a = (l1 * l1 + d * d - l2 * l2) / (2 * d), h = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - a * a));
            Vector3 e = s + n * a + side * h, w = s + n * d, hinge = Vector3.Cross(e - s, w - e), restHinge = arm ? Vector3.Cross(ru, rf) : new Vector3(1, 0, 0);
            if (hinge.sqrMagnitude < 1e-8f) hinge = Vector3.Cross(n, side);
            turn[first] = Quaternion.LookRotation(e - s, hinge) * Quaternion.Inverse(Quaternion.LookRotation(ru, restHinge));
            turn[first + 1] = Quaternion.LookRotation(w - e, hinge) * Quaternion.Inverse(Quaternion.LookRotation(rf, restHinge));
            joint[first + 1] = e; joint[first + 2] = w; turn[first + 2] = end;
            if (arm)
            {
                // half of the turn of the hand goes into the forearm, so the wrist does not look wrung out
                Quaternion rel = Quaternion.Inverse(turn[first + 1]) * end; Vector3 f = rf.normalized; float t = rel.x * f.x + rel.y * f.y + rel.z * f.z;
                var only = new Quaternion(f.x * t, f.y * t, f.z * t, rel.w);
                turn[first + 1] = turn[first + 1] * Quaternion.Slerp(Quaternion.identity, only.normalized, 0.5f);
            }
            else { joint[first + 3] = w + end * (man.Rest[first + 3] - man.Rest[first + 2]); turn[first + 3] = end; }
        }

        public void Destroy()
        {
            Object.Destroy(skin);
            foreach (Held h in arms) Object.Destroy(h.Paint);
            Object.Destroy(Root.gameObject);
        }
    }

    // A fallen soldier: points connected by sticks, pushed by the last bullet.
    public class Ragdoll
    {
        // head, chest, hip, then elbow, hand, knee, foot on both sides, and the shoulders
        static readonly int[] bone = { 5, 3, 0, 7, 8, 9, 11, 12, 13, 14, 15, 16, 18, 19, 20 };
        static readonly int[,] sticks = { { 0, 1 }, { 1, 2 }, { 1, 3 }, { 1, 6 }, { 3, 6 }, { 3, 4 }, { 4, 5 }, { 6, 7 }, { 7, 8 }, { 2, 9 }, { 2, 12 }, { 9, 12 }, { 9, 10 }, { 10, 11 }, { 12, 13 }, { 13, 14 }, { 0, 3 }, { 0, 6 }, { 2, 3 }, { 2, 6 }, { 1, 9 }, { 1, 12 }, { 0, 2 } };
        readonly Vector3[] p = new Vector3[15], old = new Vector3[15], rest;
        readonly float[] length = new float[sticks.GetLength(0)];
        readonly Transform root;
        readonly Quaternion[] start = new Quaternion[ModelFile.Bones];
        readonly Vector3[] was = new Vector3[ModelFile.Bones];
        public float Age;
        float left;

        public Ragdoll(Transform root, Vector3[] rest, Vector3[] joint, Quaternion[] turn, Vector3 push, Vector3 at)
        {
            this.root = root; this.rest = rest;
            for (int i = 0; i < start.Length; i++) { start[i] = root.rotation * turn[i]; was[i] = root.TransformPoint(joint[i]); }
            for (int i = 0; i < p.Length; i++) { p[i] = was[bone[i]]; if (i == 0) p[i] += start[5] * new Vector3(0, 0.13f, 0.03f); }
            for (int i = 0; i < length.Length; i++) length[i] = Vector3.Distance(p[sticks[i, 0]], p[sticks[i, 1]]);
            for (int i = 0; i < p.Length; i++) { float near = Mathf.Exp(-(p[i] - at).sqrMagnitude * 5); old[i] = p[i] - (push * (0.25f + near) + new Vector3(Random.Range(-0.2f, 0.2f), 0, Random.Range(-0.2f, 0.2f))) / 60f; }
        }

        public void Step(float dt, World world)
        {
            Age += dt;
            if (Age > 4) return;
            left = Mathf.Min(0.1f, left + dt);
            while (left >= 1 / 60f)
            {
                left -= 1 / 60f;
                for (int i = 0; i < p.Length; i++) { Vector3 v = (p[i] - old[i]) * 0.985f; old[i] = p[i]; p[i] += v + Vector3.down * (11f / 3600); }
                for (int n = 0; n < 6; n++)
                {
                    for (int i = 0; i < length.Length; i++)
                    {
                        int a = sticks[i, 0], b = sticks[i, 1]; Vector3 d = p[b] - p[a]; float l = d.magnitude;
                        if (l < 1e-4f || i == 22 && l > length[i] * 0.75f) continue;
                        d *= 0.5f * (l - length[i]) / l; p[a] += d; p[b] -= d;
                    }
                    for (int i = 0; i < p.Length; i++)
                    {
                        float r = i == 0 ? 0.11f : i < 3 ? 0.12f : 0.06f, floor = (world != null ? world.FloorAt(p[i].x, p[i].z, p[i].y + 0.35f, 0.05f) : 0) + r;
                        if (p[i].y >= floor) continue;
                        p[i].y = floor; old[i] = Vector3.Lerp(old[i], new Vector3(p[i].x, old[i].y, p[i].z), 0.35f);
                    }
                }
                if (world != null) for (int i = 0; i < p.Length; i++) { float x = p[i].x, z = p[i].z; world.PushOut(ref x, ref z, p[i].y - 0.05f, p[i].y + 0.05f, 0.07f); p[i].x = x; p[i].z = z; }
            }
        }

        // Turns the bones so that they follow the points.
        public void Write(Vector3[] joint, Quaternion[] turn)
        {
            Quaternion inv = Quaternion.Inverse(root.rotation);
            Vector3 back = p[1] - p[2], wide = p[6] - p[3], hips = p[12] - p[9];
            Quaternion chest = Frame(back, wide), hip = Frame(back, hips), c0 = Frame(was[3] - was[0], was[11] - was[7]), h0 = Frame(was[3] - was[0], was[18] - was[14]);
            Quaternion c = chest * Quaternion.Inverse(c0) * start[3], h = hip * Quaternion.Inverse(h0) * start[0];
            Set(0, p[2], h, joint, turn, inv);
            for (int i = 1; i <= 3; i++) { turn[i] = inv * Quaternion.Slerp(h, c, i / 3f); joint[i] = joint[i - 1] + turn[i - 1] * (rest[i] - rest[i - 1]); }
            joint[4] = joint[3] + turn[3] * (rest[4] - rest[3]); turn[4] = turn[3];
            joint[5] = joint[4] + turn[4] * (rest[5] - rest[4]);
            turn[5] = inv * (Quaternion.FromToRotation(c * Vector3.up, p[0] - root.TransformPoint(joint[5])) * c);
            Arm(6, 3, joint, turn, inv, c); Arm(10, 6, joint, turn, inv, c); Leg(14, 9, joint, turn, inv, h); Leg(18, 12, joint, turn, inv, h);
        }
        static Quaternion Frame(Vector3 up, Vector3 right) { return Quaternion.LookRotation(Vector3.Cross(right, up), up); }
        void Set(int b, Vector3 at, Quaternion q, Vector3[] joint, Quaternion[] turn, Quaternion inv) { joint[b] = root.InverseTransformPoint(at); turn[b] = inv * q; }
        void Arm(int clav, int from, Vector3[] joint, Quaternion[] turn, Quaternion inv, Quaternion chest)
        {
            joint[clav] = joint[3] + turn[3] * (rest[clav] - rest[3]); turn[clav] = turn[3]; joint[clav + 1] = joint[clav] + turn[clav] * (rest[clav + 1] - rest[clav]);
            Pair(clav + 1, p[from], p[from + 1], p[from + 2], joint, turn, inv, chest);
        }
        void Leg(int first, int from, Vector3[] joint, Quaternion[] turn, Quaternion inv, Quaternion hip)
        {
            joint[first] = joint[0] + turn[0] * (rest[first] - rest[0]);
            Pair(first, p[from], p[from + 1], p[from + 2], joint, turn, inv, hip);
            joint[first + 3] = joint[first + 2] + turn[first + 2] * (rest[first + 3] - rest[first + 2]); turn[first + 3] = turn[first + 2];
        }
        void Pair(int b, Vector3 x, Vector3 y, Vector3 z, Vector3[] joint, Quaternion[] turn, Quaternion inv, Quaternion body)
        {
            Quaternion u = Quaternion.FromToRotation(body * (rest[b + 1] - rest[b]), y - x) * body, l = Quaternion.FromToRotation(u * (rest[b + 2] - rest[b + 1]), z - y) * u;
            turn[b] = inv * u; turn[b + 1] = inv * l; turn[b + 2] = turn[b + 1];
            joint[b + 1] = joint[b] + turn[b] * (rest[b + 1] - rest[b]); joint[b + 2] = joint[b + 1] + turn[b + 1] * (rest[b + 2] - rest[b + 1]);
        }
    }
}
