using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Left thumb: free walking stick. Right thumb: three spells, ultimate and dodge.
    // Tap a spell to cast at the nearest enemy, or hold and drag to aim, release to cast, drag to the cross to cancel.
    // In the Unity editor: WASD or arrows to walk, 1 2 3 4 and space (hold and move the mouse to aim).
    public class Controls
    {
        public const int Buttons = 5;       // spell 1-3, ultimate, dodge
        public Vector2 StickCentre, StickKnob, CancelPos;      // in screen pixels, y up
        public bool StickOn;
        public readonly Vector2[] ButtonPos = new Vector2[Buttons];
        public readonly float[] ButtonRadius = new float[Buttons];
        public float StickRadius, CancelRadius;

        // The spell being aimed, or -1. Screens read these to draw the preview.
        public int Aiming = -1;
        public bool Dragging, Cancelling;
        public V2 AimPoint;
        public float Held { get { return Time.unscaledTime - heldSince; } }
        const float TapTime = 0.22f;

        int stickFinger = -1, aimFinger = -1;
        Vector2 aimStart, aimNow;
        float heldSince, castUntil;
        Command cast;

        float Unit { get { return View.Height / 720f; } }

        public void Layout()
        {
            Rect s = View.Safe;
            float u = Unit, k = Settings.ButtonSize;
            bool left = Settings.LeftHanded;
            StickRadius = 92 * u * k;
            CancelRadius = 46 * u;
            // An arc around the thumb: the ultimate in the corner, the spells around it, dodge within easy reach.
            Place(0, 262, 78, 54, s, u, k, left);
            Place(1, 216, 196, 54, s, u, k, left);
            Place(2, 92, 246, 54, s, u, k, left);
            Place(3, 108, 104, 66, s, u, k, left);
            Place(4, 376, 66, 42, s, u, k, left);
            CancelPos = new Vector2(left ? s.xMin + 330 * u : s.xMax - 330 * u, s.yMin + 330 * u * Mathf.Min(1.1f, k));
            if (!StickOn) StickCentre = StickKnob = new Vector2(left ? s.xMax - 165 * u : s.xMin + 165 * u, s.yMin + 155 * u);
        }

        void Place(int i, float x, float y, float radius, Rect s, float u, float k, bool left)
        {
            ButtonPos[i] = new Vector2(left ? s.xMin + x * u * k : s.xMax - x * u * k, s.yMin + y * u * k);
            ButtonRadius[i] = radius * u * k;
        }

        // Forget every finger: pause, lost focus, death, new fight.
        public void Reset()
        {
            StickOn = false;
            stickFinger = aimFinger = -1;
            Aiming = -1;
            Dragging = Cancelling = false;
            cast = new Command();
        }

        public void Read(Duel d)
        {
            Layout();
            bool stickAlive = false, aimAlive = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                bool end = t.phase == TouchPhase.Ended, lost = t.phase == TouchPhase.Canceled;
                if (t.phase == TouchPhase.Began)
                {
                    int b = ButtonAt(t.position);
                    if (b >= 0 && aimFinger < 0) { aimFinger = t.fingerId; Begin(b, t.position, d); aimAlive = true; }
                    else if (b < 0 && !StickOn && OnStickSide(t.position))
                    {
                        StickOn = stickAlive = true;
                        stickFinger = t.fingerId;
                        StickCentre = StickKnob = t.position;
                    }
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
                else if (t.fingerId == aimFinger)
                {
                    if (lost) { aimFinger = -1; Aiming = -1; }
                    else { Drag(t.position, d); aimAlive = true; if (end) { aimFinger = -1; Release(); } }
                }
            }
            if (StickOn && !stickAlive) { StickOn = false; stickFinger = -1; }
            if (aimFinger >= 0 && !aimAlive) { aimFinger = -1; Aiming = -1; }
            if (Input.touchCount == 0) Mouse(d);
        }

        bool OnStickSide(Vector2 p) { return (Settings.LeftHanded ? p.x > View.Width * 0.5f : p.x < View.Width * 0.5f) && p.y < View.Height * 0.8f; }

        static readonly KeyCode[] Keys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Space };
        KeyCode heldKey;
        void Mouse(Duel d)
        {
            for (int i = 0; i < Buttons; i++) if (Input.GetKeyDown(Keys[i])) { heldKey = Keys[i]; Begin(i, Input.mousePosition, d); }
            if (Input.GetMouseButtonDown(0)) { int b = ButtonAt(Input.mousePosition); if (b >= 0) { heldKey = KeyCode.Mouse0; Begin(b, Input.mousePosition, d); } }
            if (Aiming < 0 || heldKey == KeyCode.None) return;
            Drag(Input.mousePosition, d);
            if (Input.GetKeyUp(heldKey)) { heldKey = KeyCode.None; Release(); }
        }

        int ButtonAt(Vector2 p)
        {
            for (int i = 0; i < Buttons; i++) if ((p - ButtonPos[i]).magnitude < ButtonRadius[i] * 1.18f) return i;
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

        public Command Get(Duel d)
        {
            Vector2 m = StickOn ? (StickKnob - StickCentre) / StickRadius : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            m = Vector2.ClampMagnitude(m, 1);
            float dead = Settings.Dead, len = m.magnitude;
            m = len <= dead ? Vector2.zero : m / len * ((len - dead) / (1 - dead));
            var c = new Command { Move = new V2(m.x, m.y) };
            // A press is remembered for a moment, so tapping slightly early still works. Nothing is spent on a cancelled aim.
            if (cast.Cast > 0 && Time.time > castUntil) cast.Cast = 0;
            if (cast.Cast > 0 && d.Ready(d.Fighters[0], cast.Cast - 1)) { c.Cast = cast.Cast; c.HasAim = cast.HasAim; c.Aim = cast.Aim; cast.Cast = 0; }
            return c;
        }
    }

    // Draws where a spell will land while you aim.
    public class AimView
    {
        readonly GameObject shape, range;
        readonly Material mat, rangeMat;
        public AimView()
        {
            mat = Look.Telegraph(Effects.Friendly);
            mat.SetFloat("_Stripes", 0);
            rangeMat = Look.Glow(new Color(0.4f, 0.75f, 1f, 0.35f), Art.RingTex);
            shape = Look.Decal("Aim", mat);
            range = Look.Decal("Range", rangeMat);
            Object.DontDestroyOnLoad(shape);
            Object.DontDestroyOnLoad(range);
            Hide();
        }

        public void Hide() { shape.SetActive(false); range.SetActive(false); }

        public void Show(Controls c, Duel d, Vector3 hero)
        {
            if (!c.Preview) { Hide(); return; }
            Fighter me = d.Fighters[0];
            Ability a = me.Kit[c.Aiming];
            Vector3 aim = new Vector3(c.AimPoint.X, 0, c.AimPoint.Z), dir = aim.sqrMagnitude > 0.01f ? aim.normalized : Vector3.forward;
            shape.SetActive(true);
            range.SetActive(true);
            range.transform.position = hero + Vector3.up * 0.06f;
            range.transform.localScale = Vector3.one * Mathf.Max(1, a.Range);
            bool ready = d.Ready(me, c.Aiming), inside = (d.Fighters[0].Pos + c.AimPoint).Len < d.Arena.Radius;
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
