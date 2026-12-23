using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // Left thumb: free walking stick. Right thumb: three spell buttons.
    // In the Unity editor: WASD or arrows to walk, 1 2 3 (or mouse click) for spells.
    public class Controls
    {
        public Vector2 StickCentre, StickKnob;      // in screen pixels, y up
        public bool StickOn;
        public readonly Vector2[] ButtonPos = new Vector2[3];
        public float ButtonRadius, StickRadius;
        int stickFinger = -1, cast;
        float castUntil;

        public void Layout()
        {
            Rect s = Screen.safeArea;
            float u = Screen.height / 720f;
            ButtonRadius = 62 * u;
            StickRadius = 90 * u;
            ButtonPos[0] = new Vector2(s.xMax - 95 * u, s.yMin + 95 * u);
            ButtonPos[1] = new Vector2(s.xMax - 240 * u, s.yMin + 95 * u);
            ButtonPos[2] = new Vector2(s.xMax - 95 * u, s.yMin + 240 * u);
            if (!StickOn) StickCentre = StickKnob = new Vector2(s.xMin + 160 * u, s.yMin + 150 * u);
        }

        public void Reset() { StickOn = false; stickFinger = -1; cast = 0; }

        public void Read()
        {
            Layout();
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began)
                {
                    int b = ButtonAt(t.position);
                    if (b > 0) Press(b);
                    else if (!StickOn && t.position.x < Screen.width * 0.5f && t.position.y < Screen.height * 0.8f)
                    {
                        StickOn = true;
                        stickFinger = t.fingerId;
                        StickCentre = StickKnob = t.position;
                    }
                }
                else if (StickOn && t.fingerId == stickFinger)
                {
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) { StickOn = false; stickFinger = -1; }
                    else StickKnob = StickCentre + Vector2.ClampMagnitude(t.position - StickCentre, StickRadius);
                }
            }
            if (Input.touchCount == 0)
            {
                StickOn = false;
                if (Input.GetMouseButtonDown(0)) { int b = ButtonAt(Input.mousePosition); if (b > 0) Press(b); }
            }
            if (Input.GetKeyDown(KeyCode.Alpha1)) Press(1);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Press(2);
            if (Input.GetKeyDown(KeyCode.Alpha3)) Press(3);
        }

        int ButtonAt(Vector2 p)
        {
            for (int i = 0; i < 3; i++) if ((p - ButtonPos[i]).magnitude < ButtonRadius * 1.15f) return i + 1;
            return 0;
        }

        // A press is remembered for a moment, so tapping slightly early still works.
        void Press(int button) { cast = button; castUntil = Time.time + 0.3f; }

        public Command Get(Duel d)
        {
            Vector2 m = StickOn ? (StickKnob - StickCentre) / StickRadius
                                : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            var c = new Command { Move = new V2(m.x, m.y) };
            if (cast > 0 && Time.time > castUntil) cast = 0;
            if (cast > 0 && d.Ready(d.Fighters[0], cast - 1)) { c.Cast = cast; cast = 0; }
            return c;
        }
    }
}
