using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Left thumb walks, right thumb looks around in every direction. The fire button also turns the view while it is held.
    // Computer: WASD or arrows, mouse to look, left button fire, right button aim, space jump, C kneel, X or Ctrl lie down, Shift sprint, R reload,
    // 1 2 3 or wheel weapon, G grenade, V knife, F skill, H medkit, E plant or defuse. A controller works too (see Pad).
    public class Controls
    {
        public enum Key { Fire, Aim, Jump, Crouch, Prone, Reload, Grenade, Knife, Heal, Skill, Fire2, Use, Swap }
        public class Button { public Vector2 At; public float Radius; public bool Down, Shown = true; public float Since; public int Finger = -1; }
        public readonly Button[] Keys = new Button[13];
        public Vector2 StickCentre, StickKnob; public float StickRadius; public bool StickOn, SprintLock;
        public float Yaw, Pitch;            // degrees
        public int Stance;                  // 0 stand, 1 kneel, 2 lie
        public bool Aiming;
        public bool Locked;                 // the mouse belongs to the game
        int stickFinger = -1, lookFinger = -1;
        bool jump, reload, grenade, knife, heal, skill, tapped; int slot;       // pressed since the last tick, so nothing gets lost between two of them
        Vector2 kick, back;                 // recoil still to come, and how much of it returns

        public Controls() { for (int i = 0; i < Keys.Length; i++) Keys[i] = new Button(); }
        public Button this[Key k] { get { return Keys[(int)k]; } }
        static bool Desk { get { return !Application.isMobilePlatform; } }

        // Where the player has moved the buttons to. The last entry is the walking stick. Units: a screen 720 high.
        public class Own { public Vector2 Move; public float Size = 1; }
        static Own[] own;
        public static Own[] Places
        {
            get
            {
                if (own != null) return own;
                own = new Own[14];
                for (int i = 0; i < own.Length; i++) own[i] = new Own { Move = new Vector2(PlayerPrefs.GetFloat("hud.x" + i, 0), PlayerPrefs.GetFloat("hud.y" + i, 0)), Size = Mathf.Clamp(PlayerPrefs.GetFloat("hud.s" + i, 1), 0.6f, 1.8f) };
                return own;
            }
        }
        public static void KeepPlaces() { for (int i = 0; i < Places.Length; i++) { PlayerPrefs.SetFloat("hud.x" + i, own[i].Move.x); PlayerPrefs.SetFloat("hud.y" + i, own[i].Move.y); PlayerPrefs.SetFloat("hud.s" + i, own[i].Size); } PlayerPrefs.Save(); }
        public static void ResetPlaces() { foreach (Own o in Places) { o.Move = Vector2.zero; o.Size = 1; } KeepPlaces(); }
        // Never outside the screen, whatever was saved on another phone.
        static Vector2 Inside(Vector2 p, float r, Rect s) { return new Vector2(Mathf.Clamp(p.x, s.xMin + r * 0.6f, s.xMax - r * 0.6f), Mathf.Clamp(p.y, s.yMin + r * 0.6f, s.yMax - r * 0.6f)); }

        public void Layout()
        {
            Rect s = View.Safe; float u = View.Height / 720f, k = Settings.ButtonSize; bool left = Settings.LeftHanded;
            System.Action<Key, float, float, float> put = (key, x, y, r) => { Button b = this[key]; Own o = Places[(int)key]; b.Radius = r * u * k * o.Size; b.At = Inside(new Vector2(left ? s.xMin + x * u * k : s.xMax - x * u * k, s.yMin + y * u * k) + o.Move * u, b.Radius, s); };
            put(Key.Fire, 168, 176, 62); put(Key.Aim, 74, 292, 40); put(Key.Jump, 52, 186, 38); put(Key.Crouch, 66, 88, 36); put(Key.Prone, 154, 62, 34); put(Key.Reload, 262, 88, 34); put(Key.Grenade, 286, 186, 34); put(Key.Knife, 236, 284, 32); put(Key.Heal, 156, 330, 32); put(Key.Skill, 64, 392, 40); put(Key.Use, 420, 300, 46); this[Key.Swap].At = Vector2.one * -9999; this[Key.Swap].Radius = 1;
            Button f = this[Key.Fire2]; Own p = Places[(int)Key.Fire2], q = Places[13]; f.Radius = 40 * u * k * p.Size; f.At = Inside(new Vector2(left ? s.xMax - 96 * u * k : s.xMin + 96 * u * k, s.yMin + 372 * u * k) + p.Move * u, f.Radius, s);
            StickRadius = 88 * u * k * q.Size;
            if (!StickOn) StickCentre = StickKnob = Inside(new Vector2(left ? s.xMax - 172 * u : s.xMin + 172 * u, s.yMin + 168 * u) + q.Move * u, StickRadius, s); if (!StickOn && SprintLock) StickKnob = StickCentre + Vector2.up * (StickRadius * 1.5f);
        }

        public void Reset()
        {
            StickOn = SprintLock = false; stickFinger = lookFinger = -1; jump = reload = grenade = knife = heal = skill = tapped = false; slot = 0; kick = back = Vector2.zero;
            foreach (Button b in Keys) { b.Down = false; b.Finger = -1; }
        }
        public void Face(float yaw, float pitch) { Yaw = yaw; Pitch = pitch; Stance = 0; Aiming = false; Reset(); }
        public void Take(int weaponSlot) { slot = weaponSlot; }

        // The gun pushes the view up; a part of it comes back by itself.
        public void Recoil(Weapon w, int shot, float calm)
        {
            float side = shot < 7 ? Mathf.Sin(shot * 1.7f) * 0.35f : Mathf.Sin(shot * 0.42f);
            var k = new Vector2(w.Side * side, w.Kick * (shot < 2 ? 0.8f : shot < 10 ? 1 : 0.55f)) * calm;
            kick += k; back += k * 0.45f;
        }

        // Every frame. fight: null in menus. over: an enemy is under the crosshair.
        public void Read(Fight fight, Soldier me, bool over, float dt)
        {
            Layout();
            if (fight == null) return;
            float zoom = Aiming ? Settings.AimSpeed / Mathf.Max(1, me.Gun.Zoom * 0.45f) : 1, turn = 0.17f * 720f / View.Height * Settings.CameraSpeed * zoom * (over && Settings.Help && !Desk ? 0.62f : 1);
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                bool end = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                if (t.phase == TouchPhase.Began)
                {
                    int b = At(t.position);
                    if (b >= 0) { Press((Key)b, me); if (b == (int)Key.Fire || b == (int)Key.Fire2) tapped = true; Keys[b].Down = true; Keys[b].Finger = t.fingerId; Keys[b].Since = Time.unscaledTime; }
                    else if (!StickOn && (Settings.LeftHanded ? t.position.x > View.Width * 0.62f : t.position.x < View.Width * 0.38f) && t.position.y < View.Height * 0.62f) { StickOn = true; SprintLock = false; stickFinger = t.fingerId; StickCentre = StickKnob = t.position; }
                    else if (lookFinger < 0 && t.position.y < View.Height * 0.9f) lookFinger = t.fingerId;
                    continue;
                }
                if (StickOn && t.fingerId == stickFinger)
                {
                    if (end) { StickOn = false; stickFinger = -1; continue; }
                    Vector2 off = t.position - StickCentre;
                    SprintLock = off.y > StickRadius * 1.5f && Mathf.Abs(off.x) < StickRadius;
                    if (!SprintLock && off.magnitude > StickRadius * 1.6f) StickCentre = t.position - off.normalized * (StickRadius * 1.6f);
                    StickKnob = StickCentre + Vector2.ClampMagnitude(t.position - StickCentre, StickRadius * (SprintLock ? 1.5f : 1));
                    continue;
                }
                bool key = false;
                foreach (Button b in Keys) if (b.Down && b.Finger == t.fingerId) { key = b == this[Key.Fire] || b == this[Key.Aim] || b == this[Key.Fire2] || b == this[Key.Grenade]; if (end) { b.Down = false; b.Finger = -1; if (b == this[Key.Grenade]) grenade = true; } }
                if (key || t.fingerId == lookFinger) { if (Input.touchCount > 0) { Yaw += t.deltaPosition.x * turn; Pitch += t.deltaPosition.y * turn; } }
                if (end && t.fingerId == lookFinger) lookFinger = -1;
            }
            if (Input.touchCount == 0) { if (lookFinger >= 0 || StickOn) { lookFinger = -1; StickOn = false; stickFinger = -1; } if (!Desk) foreach (Button b in Keys) b.Down = false; }
            if (Desk) Mouse(me, zoom);
            Pad.Read(this, me, zoom, dt);

            // recoil: quickly up, slowly back
            Vector2 now = Vector2.Lerp(Vector2.zero, kick, 1 - Mathf.Exp(-28 * dt)); kick -= now; Yaw += now.x; Pitch += now.y;
            if (kick.sqrMagnitude < 0.01f && Time.unscaledTime - lastShot > 0.12f) { Vector2 r = Vector2.Lerp(Vector2.zero, back, 1 - Mathf.Exp(-9 * dt)); back -= r; Pitch -= r.y; }
            Pitch = Mathf.Clamp(Pitch, -80, 80); Yaw = Mathf.Repeat(Yaw + 180, 360) - 180;
        }
        float lastShot; public void Shot() { lastShot = Time.unscaledTime; }

        int At(Vector2 p) { int best = -1; float d = 9; for (int i = 0; i < Keys.Length; i++) { if (!Keys[i].Shown) continue; float q = (p - Keys[i].At).magnitude / (Keys[i].Radius * 1.18f); if (q < 1 && q < d) { d = q; best = i; } } return best; }

        public void Press(Key k, Soldier me)
        {
            switch (k)
            {
                case Key.Aim: Aiming = !Aiming; break;
                case Key.Jump: if (Stance > 0) Stance = 0; else jump = true; break;
                case Key.Crouch: Stance = Stance == 1 ? 0 : 1; if (!StickOn) SprintLock = false; break;
                case Key.Prone: Stance = Stance == 2 ? 0 : 2; if (!StickOn) SprintLock = false; break;
                case Key.Reload: reload = true; break;
                case Key.Knife: knife = true; break;
                case Key.Heal: heal = true; break;
                case Key.Skill: skill = true; break;
                case Key.Swap: slot = me.Held == 0 ? 2 : 1; break;
            }
        }

        void Mouse(Soldier me, float zoom)
        {
            if (Input.GetMouseButtonDown(0) && !Locked) { Locked = true; }
            Vector2 d = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
            if (Cursor.lockState == CursorLockMode.Locked) { Yaw += d.x * 2.2f * Settings.CameraSpeed * zoom; Pitch += d.y * 2.2f * Settings.CameraSpeed * zoom; }
            this[Key.Fire].Down = Input.GetMouseButton(0); if (Input.GetMouseButtonDown(0)) tapped = true; Aiming = Input.GetMouseButton(1) || Aiming && !Input.GetMouseButtonUp(1);
            this[Key.Use].Down = Input.GetKey(KeyCode.E);
            if (Input.GetKeyDown(KeyCode.Space)) Press(Key.Jump, me);
            if (Input.GetKeyDown(KeyCode.C)) Press(Key.Crouch, me);
            if (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.LeftControl)) Press(Key.Prone, me);
            if (Input.GetKeyDown(KeyCode.R)) reload = true;
            if (Input.GetKeyDown(KeyCode.G)) grenade = true;
            if (Input.GetKeyDown(KeyCode.V)) knife = true;
            if (Input.GetKeyDown(KeyCode.H)) heal = true;
            if (Input.GetKeyDown(KeyCode.F)) skill = true;
            if (Input.GetKeyDown(KeyCode.Alpha1)) slot = 1; if (Input.GetKeyDown(KeyCode.Alpha2)) slot = 2; if (Input.GetKeyDown(KeyCode.Alpha3)) slot = 3;
            float w = Input.mouseScrollDelta.y; if (Mathf.Abs(w) > 0.1f) slot = (me.Held + (w > 0 ? 2 : 1)) % 3 + 1;
        }

        // ---------------- one tick ----------------

        public Command Get(Soldier me, bool enemyInFront)
        {
            Vector2 m = StickOn ? (StickKnob - StickCentre) / StickRadius : SprintLock ? Vector2.up : Desk ? new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")) : Vector2.zero;
            if (Pad.Move.sqrMagnitude > 0.04f) m = Pad.Move;
            m = Vector2.ClampMagnitude(m, 1);
            float dead = Settings.Dead, len = m.magnitude; m = len <= dead ? Vector2.zero : m / len * ((len - dead) / (1 - dead));
            bool fire = tapped || this[Key.Fire].Down || this[Key.Fire2].Down || Pad.Fire || Settings.AutoFire && enemyInFront && me.Held < 2 && me.Reloading <= 0;
            if (me.Held == 2 || me.Reloading > 0 && me.Gun.Scope) Aiming = false;
            bool sprint = SprintLock || Desk && Input.GetKey(KeyCode.LeftShift) || Pad.Sprint || !Desk && StickOn && len > 0.98f && m.y > 0.86f;
            if (sprint && m.y > 0.55f && !fire) { if (Stance > 0 && (SprintLock || Pad.Sprint)) Stance = 0; }
            var c = new Command { X = m.x, Z = m.y, Yaw = Yaw * Mathf.Deg2Rad, Pitch = Pitch * Mathf.Deg2Rad, Stance = (byte)Stance, Slot = (byte)slot, Fire = fire, Aim = Aiming, Jump = jump, Sprint = sprint, Reload = reload, Throw = grenade, Melee = knife, Heal = heal, Skill = skill, Use = this[Key.Use].Down || Pad.Use };
            tapped = false; slot = 0; jump = reload = grenade = knife = heal = skill = false;
            return c;
        }
    }

    // Xbox, PlayStation and other controllers over Bluetooth or cable. The axes are set up by ProjectSetup.
    public static class Pad
    {
        public static bool Active; public static Vector2 Move; public static bool Fire, Sprint, Use;
        static bool aimWas, any; static float nextLook;
        static float Axis(string n) { try { return Input.GetAxisRaw(n); } catch (System.ArgumentException) { return 0; } }
        public static void Read(Controls c, Soldier me, float zoom, float dt)
        {
            // Asking for the names costs time, so only now and then.
            if (Time.unscaledTime > nextLook) { nextLook = Time.unscaledTime + 2; any = false; foreach (string n in Input.GetJoystickNames()) if (!string.IsNullOrEmpty(n)) any = true; }
            Fire = Use = false; if (!any) { Active = false; Move = Vector2.zero; Sprint = false; return; }
            Move = new Vector2(Axis("PadX"), Axis("PadY")); var look = new Vector2(Axis("PadLookX"), Axis("PadLookY"));
            if (Move.magnitude > 0.2f || look.magnitude > 0.2f) Active = true;
            float l = look.magnitude; if (l > 0.12f) { look *= (l - 0.12f) / 0.88f * (0.4f + 0.6f * l); c.Yaw += look.x * 210 * Settings.CameraSpeed * zoom * dt; c.Pitch += look.y * 150 * Settings.CameraSpeed * zoom * dt; }
            Fire = Axis("PadFire") > 0.4f || Input.GetKey(KeyCode.JoystickButton5); bool aim = Axis("PadAim") > 0.4f;
            if (aim != aimWas) { c.Aiming = aim; aimWas = aim; }
            if (Input.GetKeyDown(KeyCode.JoystickButton0)) c.Press(Controls.Key.Jump, me);
            if (Input.GetKeyDown(KeyCode.JoystickButton1)) c.Press(c.Stance == 1 ? Controls.Key.Prone : Controls.Key.Crouch, me);
            if (Input.GetKeyDown(KeyCode.JoystickButton2)) c.Press(Controls.Key.Reload, me);
            if (Input.GetKeyDown(KeyCode.JoystickButton3)) c.Press(Controls.Key.Swap, me);
            if (Input.GetKeyDown(KeyCode.JoystickButton4)) c.Press(Controls.Key.Skill, me);
            if (Input.GetKeyDown(KeyCode.JoystickButton9)) c.Press(Controls.Key.Knife, me);
            Use = Input.GetKey(KeyCode.JoystickButton2);
            if (Input.GetKeyDown(KeyCode.JoystickButton8)) Sprint = !Sprint; if (Move.y < 0.4f) Sprint = false;
            if (Fire || aim || Input.anyKeyDown && Active) Active = true;
        }
    }
}
