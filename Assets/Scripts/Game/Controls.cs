using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Left thumb: walk. Right thumb: the gun stick. Drag it to aim and fire, or just hold it and the gun finds the nearest enemy.
    // Heavy guns (Longwatch, Cinderlob) fire when the thumb lets go. Around the stick: three spells, ultimate, dodge, reload and the weapon card.
    // Spells: tap to cast at the nearest enemy, or hold and drag to aim, release to cast, drag to the cross to cancel.
    // On a computer: WASD, mouse to aim, left button to fire, R reload, Q or wheel to swap, 1 2 3 4 and space for spells.
    public class Controls
    {
        public const int Buttons = 5;       // spell 1-3, ultimate, dodge
        public Vector2 StickCentre, StickKnob, CancelPos;      // in screen pixels, y up
        public bool StickOn;
        public readonly Vector2[] ButtonPos = new Vector2[Buttons];
        public readonly float[] ButtonRadius = new float[Buttons];
        public float StickRadius, CancelRadius;

        // The gun stick.
        public Vector2 FireCentre, FireKnob, ReloadPos, SwapPos;
        public float FireRadius, ReloadRadius, SwapRadius;
        public bool FireOn, FireDrag;
        public V2 GunLook;                  // metres from the hero while the player aims by hand
        public Camera Cam;                  // for the mouse

        // The spell being aimed, or -1. Screens read these to draw the preview.
        public int Aiming = -1;
        public bool Dragging, Cancelling;
        public V2 AimPoint;
        public float Held { get { return Time.unscaledTime - heldSince; } }
        const float TapTime = 0.22f;

        int stickFinger = -1, aimFinger = -1, fireFinger = -1;
        Vector2 aimStart, aimNow, fireHome;
        float heldSince, castUntil, fireSince, fireUntil, shotUntil;
        Command cast;
        V2 shot;                            // a heavy shot that was let go
        bool reload, swap, mouseAim;

        float Unit { get { return View.Height / 720f; } }
        static bool Desk { get { return !Application.isMobilePlatform; } }

        public void Layout()
        {
            Rect s = View.Safe;
            float u = Unit, k = Settings.ButtonSize;
            bool left = Settings.LeftHanded;
            StickRadius = 92 * u * k;
            CancelRadius = 46 * u;
            Place(0, 326, 76, 47, s, u, k, left);
            Place(1, 306, 190, 47, s, u, k, left);
            Place(2, 220, 292, 47, s, u, k, left);
            Place(3, 98, 298, 52, s, u, k, left);
            Place(4, 432, 118, 42, s, u, k, left);
            FireRadius = 84 * u * k;
            fireHome = Spot(152, 142, s, u, k, left);
            SwapPos = Spot(206, 406, s, u, k, left); SwapRadius = 46 * u * k;
            ReloadPos = Spot(100, 392, s, u, k, left); ReloadRadius = 34 * u * k;
            CancelPos = new Vector2(left ? s.xMin + 330 * u : s.xMax - 330 * u, s.yMin + 470 * u);
            if (!StickOn) StickCentre = StickKnob = new Vector2(left ? s.xMax - 165 * u : s.xMin + 165 * u, s.yMin + 155 * u);
            if (!FireOn) FireCentre = FireKnob = fireHome;
        }

        static Vector2 Spot(float x, float y, Rect s, float u, float k, bool left) { return new Vector2(left ? s.xMin + x * u * k : s.xMax - x * u * k, s.yMin + y * u * k); }
        void Place(int i, float x, float y, float radius, Rect s, float u, float k, bool left) { ButtonPos[i] = Spot(x, y, s, u, k, left); ButtonRadius[i] = radius * u * k; }

        // Forget every finger: pause, lost focus, death, new fight.
        public void Reset()
        {
            StickOn = FireOn = FireDrag = false;
            stickFinger = aimFinger = fireFinger = -1;
            Aiming = -1;
            Dragging = Cancelling = reload = swap = mouseAim = false;
            cast = new Command();
            GunLook = shot = new V2(0, 0);
            fireUntil = shotUntil = 0;
        }

        public void Read(Duel d)
        {
            Layout();
            bool stickAlive = false, aimAlive = false, fireAlive = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                bool end = t.phase == TouchPhase.Ended, lost = t.phase == TouchPhase.Canceled;
                if (t.phase == TouchPhase.Began)
                {
                    int b = ButtonAt(t.position);
                    if (Near(t.position, SwapPos, SwapRadius)) swap = true;
                    else if (Near(t.position, ReloadPos, ReloadRadius)) reload = true;
                    else if (b >= 0) { if (aimFinger < 0) { aimFinger = t.fingerId; Begin(b, t.position, d); aimAlive = true; } }
                    else if (!StickOn && OnStickSide(t.position))
                    {
                        StickOn = stickAlive = true;
                        stickFinger = t.fingerId;
                        StickCentre = StickKnob = t.position;
                    }
                    else if (!FireOn && OnGunSide(t.position)) { fireFinger = t.fingerId; fireAlive = true; Pull(t.position); }
                }
                else if (StickOn && t.fingerId == stickFinger)
                {
                    if (end || lost) { StickOn = false; stickFinger = -1; }
                    else
                    {
                        stickAlive = true;
                        // The stick follows a thumb that slides too far, so turning back is always instant.
                        Vector2 off = t.position - StickCentre;
                        if (off.magnitude > StickRadius * 1.25f) StickCentre = t.position - off.normalized * (StickRadius * 1.25f);
                        StickKnob = StickCentre + Vector2.ClampMagnitude(t.position - StickCentre, StickRadius);
                    }
                }
                else if (FireOn && t.fingerId == fireFinger)
                {
                    if (lost) { FireOn = FireDrag = false; fireFinger = -1; }
                    else { Steer(t.position, d.Fighters[0].Gun); fireAlive = true; if (end) { fireFinger = -1; LetGo(d.Fighters[0].Gun); } }
                }
                else if (t.fingerId == aimFinger)
                {
                    if (lost) { aimFinger = -1; Aiming = -1; }
                    else { Drag(t.position, d); aimAlive = true; if (end) { aimFinger = -1; Release(); } }
                }
            }
            if (StickOn && !stickAlive) { StickOn = false; stickFinger = -1; }
            if (FireOn && !fireAlive) { FireOn = FireDrag = false; fireFinger = -1; }
            if (aimFinger >= 0 && !aimAlive) { aimFinger = -1; Aiming = -1; }
            if (Input.touchCount == 0 && Desk) Mouse(d);
        }

        static bool Near(Vector2 p, Vector2 at, float r) { return (p - at).magnitude < r * 1.12f; }
        bool OnStickSide(Vector2 p) { return (Settings.LeftHanded ? p.x > View.Width * 0.5f : p.x < View.Width * 0.5f) && p.y < View.Height * 0.8f; }
        bool OnGunSide(Vector2 p) { return (Settings.LeftHanded ? p.x < View.Width * 0.45f : p.x > View.Width * 0.55f) && p.y < View.Height * 0.62f; }

        // ---------------- the gun stick ----------------

        // These fire when the thumb lets go, so there is time to aim.
        public static bool Heavy(GunDef g) { return g.Kind == GunKind.Rail || g.Kind == GunKind.Lob; }

        void Pull(Vector2 p)
        {
            FireOn = true;
            FireDrag = false;
            fireSince = Time.unscaledTime;
            // The stick comes to the thumb, but never far from its place.
            FireCentre = fireHome + Vector2.ClampMagnitude(p - fireHome, FireRadius * 1.6f);
            FireKnob = FireCentre;
        }

        void Steer(Vector2 p, GunDef g)
        {
            Vector2 off = p - FireCentre;
            if (off.magnitude > 16 * Unit) FireDrag = true;
            FireKnob = FireCentre + Vector2.ClampMagnitude(off, FireRadius);
            if (!FireDrag) return;
            float far = Mathf.Clamp01(off.magnitude / FireRadius);
            Vector2 v = off.sqrMagnitude > 1 ? off.normalized : Vector2.up;
            GunLook = new V2(v.x, v.y) * (g.Kind == GunKind.Lob ? Mathf.Lerp(2, g.Range, Mathf.InverseLerp(0.2f, 1, far)) : g.Range);
        }

        void LetGo(GunDef g)
        {
            if (FireDrag && Heavy(g)) { shot = GunLook; shotUntil = Time.time + 0.45f; }
            else if (!FireDrag) fireUntil = Time.time + 0.12f;          // a quick tap is one shot at the nearest enemy
            FireOn = FireDrag = false;
        }

        // ---------------- keyboard and mouse ----------------

        static readonly KeyCode[] Keys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Space };
        KeyCode heldKey;
        void Mouse(Duel d)
        {
            Vector2 at = Input.mousePosition;
            for (int i = 0; i < Buttons; i++) if (Input.GetKeyDown(Keys[i])) { heldKey = Keys[i]; Begin(i, at, d); }
            if (Input.GetKeyDown(KeyCode.R)) reload = true;
            if (Input.GetKeyDown(KeyCode.Q) || Mathf.Abs(Input.mouseScrollDelta.y) > 0.1f) swap = true;
            if (Input.GetMouseButtonDown(0))
            {
                int b = ButtonAt(at);
                if (b >= 0) { heldKey = KeyCode.Mouse0; Begin(b, at, d); }
                else if (Near(at, SwapPos, SwapRadius)) swap = true;
                else if (Near(at, ReloadPos, ReloadRadius)) reload = true;
                else mouseAim = true;
            }
            if (!Input.GetMouseButton(0)) mouseAim = false;
            FireOn = FireDrag = false;
            if (Cam != null && Input.mousePresent)
            {
                Ray r = Cam.ScreenPointToRay(at);
                if (r.direction.y < -0.01f)
                {
                    Vector3 p = r.origin + r.direction * ((0.9f - r.origin.y) / r.direction.y);
                    GunLook = new V2(p.x, p.z) - d.Fighters[0].Pos;
                }
            }
            if (Aiming < 0 || heldKey == KeyCode.None) return;
            Drag(at, d);
            if (Input.GetKeyUp(heldKey)) { heldKey = KeyCode.None; Release(); }
        }

        // ---------------- spells ----------------

        int ButtonAt(Vector2 p)
        {
            for (int i = 0; i < Buttons; i++) if ((p - ButtonPos[i]).magnitude < ButtonRadius[i] * 1.14f) return i;
            return -1;
        }

        void Begin(int button, Vector2 p, Duel d)
        {
            Aiming = button;
            aimStart = aimNow = p;
            heldSince = Time.unscaledTime;
            Dragging = Cancelling = false;
            // Spells without a direction do not need a second step.
            Ability a = d.Fighters[0].Kit[button];
            if (a.Aim == AimKind.Self || a.Effect == Effect.Roll || a.Effect == Effect.Dodge) { cast = new Command { Cast = button + 1 }; castUntil = Time.time + 0.3f; Aiming = -1; }
        }

        void Drag(Vector2 p, Duel d)
        {
            aimNow = p;
            if (Aiming < 0) return;
            Vector2 off = aimNow - aimStart;
            if (off.magnitude > 18 * Unit) Dragging = true;
            Cancelling = Dragging && (p - CancelPos).magnitude < CancelRadius * 1.3f;
            Fighter me = d.Fighters[0];
            Ability a = me.Kit[Aiming];
            float range = Mathf.Max(1.5f, a.Range);
            Vector2 v = Vector2.ClampMagnitude(off / (105 * Unit), 1);
            // Lines always show their full length; places on the ground follow the thumb.
            AimPoint = Dragging ? (a.Aim == AimKind.Direction ? new V2(v.normalized.x, v.normalized.y) * range : new V2(v.x, v.y) * range) : d.AimOf(me, a, new Command());
        }

        void Release()
        {
            if (Aiming < 0) return;
            if (!Cancelling)
            {
                cast = new Command { Cast = Aiming + 1, HasAim = Dragging, Aim = AimPoint };
                castUntil = Time.time + 0.3f;
            }
            Aiming = -1;
            Dragging = Cancelling = false;
        }

        // Show the shape as soon as the player holds the button.
        public bool Preview { get { return Aiming >= 0 && (Dragging || Held > TapTime); } }

        // ---------------- one tick ----------------

        public Command Get(Duel d)
        {
            Fighter me = d.Fighters[0];
            Vector2 m = StickOn ? (StickKnob - StickCentre) / StickRadius : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            m = Vector2.ClampMagnitude(m, 1);
            float dead = Settings.Dead, len = m.magnitude;
            m = len <= dead ? Vector2.zero : m / len * ((len - dead) / (1 - dead));
            var c = new Command { Move = new V2(m.x, m.y), Reload = reload, Swap = swap };
            reload = swap = false;
            if (me.Armed)
            {
                GunDef g = me.Gun;
                if (FireOn && FireDrag) { c.Look = GunLook; c.Fire = !Heavy(g); }
                else if (FireOn) c.Fire = Time.unscaledTime - fireSince > 0.13f;
                else if (Time.time < shotUntil) { c.Look = shot; c.Fire = true; if (me.GunCd <= 0 && me.Reloading <= 0 && me.Swapping <= 0 && me.Ammo[me.Held] > 0) shotUntil = 0; }
                else if (Time.time < fireUntil) c.Fire = true;
                else if (Desk && Input.touchCount == 0 && mouseAim) { c.Look = GunLook; c.Fire = true; }
                else if (Settings.AutoFire && Aiming < 0 && d.GunTarget(me, g.Range) != null) c.Fire = true;
            }
            // A press is remembered for a moment, so tapping slightly early still works. Nothing is spent on a cancelled aim.
            if (cast.Cast > 0 && Time.time > castUntil) cast.Cast = 0;
            if (cast.Cast > 0 && d.Ready(me, cast.Cast - 1)) { c.Cast = cast.Cast; c.HasAim = cast.HasAim; c.Aim = cast.Aim; cast.Cast = 0; }
            return c;
        }
    }

    // Draws where a spell or a shot will land while you aim.
    public class AimView
    {
        readonly GameObject shape, range, beam;
        readonly Material mat, rangeMat, beamMat;
        public AimView()
        {
            mat = Look.Telegraph(Effects.Friendly);
            mat.SetFloat("_Stripes", 0);
            rangeMat = Look.Glow(new Color(0.4f, 0.75f, 1f, 0.35f), Art.RingTex);
            beamMat = Look.Glow(new Color(0.5f, 0.85f, 1f, 0.5f), Art.Beam);
            shape = Look.Decal("Aim", mat);
            range = Look.Decal("Range", rangeMat);
            beam = Look.Decal("Beam", beamMat);
            foreach (GameObject g in new[] { shape, range, beam }) Object.DontDestroyOnLoad(g);
            Hide();
        }

        public void Hide() { shape.SetActive(false); range.SetActive(false); beam.SetActive(false); }

        // How far a bullet flies before it meets a wall.
        static float Free(Duel d, V2 from, V2 dir, float most)
        {
            for (float s = 0.4f; s < most; s += 0.2f) if (d.HitsSolid(from + dir * s, 0.08f)) return s;
            return most;
        }

        public void Show(Controls c, Duel d, Vector3 hero)
        {
            Fighter me = d.Fighters[0];
            if (!me.Alive) { Hide(); return; }
            if (c.Preview) { beam.SetActive(false); Spell(c, d, hero, me); return; }
            shape.SetActive(false);
            range.SetActive(false);
            beam.SetActive(false);
            if (!c.FireDrag || !me.Armed) return;
            GunDef g = me.Gun;
            V2 dir = c.GunLook.Norm;
            Quaternion turn = Quaternion.LookRotation(new Vector3(dir.X, 0, dir.Z));
            Color col = me.Reloading > 0 || me.Ammo[me.Held] <= 0 && g.Magazine > 0 ? new Color(1f, 0.5f, 0.35f, 0.4f) : new Color(0.55f, 0.88f, 1f, 0.55f);
            if (g.Kind == GunKind.Lob)
            {
                shape.SetActive(true); range.SetActive(true);
                range.transform.position = hero + Vector3.up * 0.06f; range.transform.localScale = Vector3.one * g.Range;
                mat.color = col; mat.SetFloat("_Shape", 0); mat.SetFloat("_Fill", 0);
                shape.transform.rotation = turn;
                shape.transform.position = hero + new Vector3(c.GunLook.X, 0.07f, c.GunLook.Z); shape.transform.localScale = new Vector3(g.Radius, 1, g.Radius);
            }
            else if (g.Kind == GunKind.Pellets || g.Kind == GunKind.Arc || g.Kind == GunKind.Blade)
            {
                shape.SetActive(true);
                mat.color = new Color(col.r, col.g, col.b, 0.42f); mat.SetFloat("_Shape", 4); mat.SetFloat("_Fill", 0);
                mat.SetFloat("_Angle", g.Kind == GunKind.Pellets ? g.Spread * 1.25f : g.Kind == GunKind.Arc ? 0.3f : 0.7f);
                shape.transform.rotation = turn;
                shape.transform.position = hero + Vector3.up * 0.07f; shape.transform.localScale = Vector3.one * g.Range;
            }
            else
            {
                beam.SetActive(true);
                float far = Free(d, me.Pos, dir, g.Range), wide = g.Kind == GunKind.Rail ? 0.16f : 0.1f + g.Spread * 2.2f;
                beamMat.color = col;
                beam.transform.rotation = turn;
                beam.transform.position = hero + new Vector3(dir.X, 0, dir.Z) * (0.5f + (far - 0.5f) / 2) + Vector3.up * 0.09f;
                beam.transform.localScale = new Vector3(wide, 1, (far - 0.5f) / 2);
            }
        }

        void Spell(Controls c, Duel d, Vector3 hero, Fighter me)
        {
            Ability a = me.Kit[c.Aiming];
            Vector3 aim = new Vector3(c.AimPoint.X, 0, c.AimPoint.Z), dir = aim.sqrMagnitude > 0.01f ? aim.normalized : Vector3.forward;
            shape.SetActive(true);
            range.SetActive(true);
            range.transform.position = hero + Vector3.up * 0.06f;
            range.transform.localScale = Vector3.one * Mathf.Max(1, a.Range);
            bool ready = d.Ready(me, c.Aiming), inside = d.Arena.Contains(me.Pos + c.AimPoint);
            mat.color = c.Cancelling || !inside && a.Aim != AimKind.Direction ? new Color(1f, 0.35f, 0.3f, 0.7f) : ready ? new Color(0.35f, 0.85f, 1f, 0.8f) : new Color(0.7f, 0.7f, 0.75f, 0.5f);
            mat.SetFloat("_Fill", 0);
            Transform t = shape.transform;
            t.rotation = Quaternion.LookRotation(dir);
            bool cone = a.Effect == Effect.FlameFan || a.Effect == Effect.Gust || a.Effect == Effect.ShieldBash || a.Effect == Effect.TripleShot;
            if (a.Aim == AimKind.Point)
            {
                mat.SetFloat("_Shape", 0);
                float r = a.Radius > 0 ? a.Radius : 1.2f;
                t.position = hero + aim + Vector3.up * 0.07f;
                t.localScale = new Vector3(r, 1, r);
            }
            else if (a.Aim == AimKind.Wall)
            {
                mat.SetFloat("_Shape", 1);
                mat.SetFloat("_Aspect", 0.25f);
                t.position = hero + (aim.magnitude < 1.2f ? dir * 1.2f : aim) + Vector3.up * 0.07f;
                t.localScale = new Vector3(2.2f, 1, 0.55f);
            }
            else if (cone)
            {
                mat.SetFloat("_Shape", 4);
                mat.SetFloat("_Angle", a.Effect == Effect.TripleShot ? 0.24f : a.Effect == Effect.Gust || a.Effect == Effect.ShieldBash ? 1.15f : a.Radius);
                t.position = hero + Vector3.up * 0.07f;
                t.localScale = Vector3.one * a.Range;
            }
            else
            {
                mat.SetFloat("_Shape", 1);
                float width = a.Effect == Effect.FalconDive ? a.Radius : Mathf.Max(0.35f, Mathf.Min(0.6f, a.Radius));
                mat.SetFloat("_Aspect", a.Range / (2 * width));
                t.position = hero + dir * (a.Range / 2) + Vector3.up * 0.07f;
                t.localScale = new Vector3(width, 1, a.Range / 2);
            }
        }
    }
}
