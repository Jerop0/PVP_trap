using System;
using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RuneTrap
{
    // Everything on the screen during a fight. The positions of the thumb buttons come from Controls.
    public class Hud
    {
        public static readonly uint[] CrossColors = { 0xFFFFFF, 0x5CFF7A, 0x4CE4FF, 0xFFE14A, 0xFF4F9E, 0xFF5648 };
        static readonly Color Plate = new Color(0.03f, 0.045f, 0.06f, 0.78f), Line = new Color(1, 1, 1, 0.16f);

        readonly Ui ui;
        readonly FightView view;
        readonly Controls keys;
        public readonly RectTransform Root;         // the whole screen
        readonly RectTransform safe;
        float k = 1;                                // interface units per pixel

        // crosshair and hits
        readonly RectTransform cross; readonly Image[] lines = new Image[4]; readonly Image dot, sight, ring; readonly Image[] hit = new Image[4]; readonly Image headMark;
        readonly Text damage; float hitTime = 9, damageSum, damageTime = 9; Color hitColor; bool killed;
        int crossKind = -1;
        // thumb buttons
        class Knob { public RectTransform At; public Image Back, Ring, Icon, Fill; public Text Small; public Controls.Key Key; public Vector2 Placed; public float Size; }
        readonly Knob[] knobs = new Knob[13];
        readonly Image stick, stickKnob, stickArrow; readonly CanvasGroup thumbs; readonly RectTransform thumbArea;
        // own state
        readonly Image[] health = new Image[10], armour = new Image[10]; readonly Text hp, ap; readonly Image hpIcon;
        class Card { public RectTransform At; public Image Back, Line, Picture; public Text Ammo, Spare; public int Shown = -1; }
        readonly Card[] cards = new Card[3];
        // top
        readonly Text clock, left, right, sub; readonly Image leftPlate, rightPlate; readonly RectTransform row; readonly List<Image> rowDisc = new List<Image>(), rowFill = new List<Image>(); readonly List<Text> rowText = new List<Text>();
        readonly Text ping;
        // map
        readonly RectTransform radar, radarMap; readonly List<Image> dots = new List<Image>(); readonly Image radarPicture; float radarScale = 3.9f;
        // messages
        class Feed { public RectTransform At; public float Left; }
        readonly List<Feed> feed = new List<Feed>(); readonly RectTransform feedAt;
        readonly Text big, small; readonly Image bigIcon; float bigLeft; readonly List<Feed> notes = new List<Feed>(); readonly RectTransform noteAt;
        // overlays
        readonly Image vignette, blind; readonly RectTransform scope; readonly List<Image> arcs = new List<Image>(); readonly List<float> arcLeft = new List<float>(), arcYaw = new List<float>();
        readonly RectTransform dead; readonly Text deadBy, deadIn; readonly Image deadGun;
        readonly RectTransform lost; readonly Text lostText; readonly Image lostIcon;
        readonly RectTransform work; readonly Image workFill; readonly Text workText;
        readonly List<Text> names = new List<Text>(); readonly List<Image> marks = new List<Image>(), signs = new List<Image>(); readonly List<Text> signText = new List<Text>();
        public Action Pause = delegate { }, Board = delegate { }; public Action<int> Drill = delegate { };
        readonly Text drill; readonly RectTransform drillBox;

        public Hud(Ui ui, FightView view, Controls keys)
        {
            this.ui = ui; this.view = view; this.keys = keys;
            Root = Ui.Rect("Hud", ui.Full); Root.SetAsFirstSibling();
            vignette = Ui.Image(Root, Art.Vignette, new Color(0.8f, 0.02f, 0.01f, 0)); Ui.Fill(vignette);
            scope = MakeScope();
            safe = Ui.Rect("Safe", Root);
            for (int i = 0; i < 10; i++) { Text t = Ui.Label(Root, "", 17, Color.white, TextAnchor.MiddleCenter, true); Ui.Shade(t, 0.8f); names.Add(Ui.At(t, 0, 0, 0, 0, 220, 24)); marks.Add(Ui.At(Ui.Icon(Root, "scan", Ui.Bad), 0, 0, 0, 0, 34, 34)); }
            for (int i = 0; i < 4; i++) { Image d = Ui.At(Ui.Image(Root, Art.Disc, Plate), 0, 0, 0, 0, 38, 38); signs.Add(d); Text t = Ui.Label(d.transform, "", 21, Color.white, TextAnchor.MiddleCenter, true); Ui.Fill(t); signText.Add(t); }

            // the middle
            cross = Ui.At(Ui.Rect("Cross", Root), 0.5f, 0.5f, 0, 0, 10, 10);
            for (int i = 0; i < 4; i++) { lines[i] = Ui.Image(cross, Art.Square, Color.white); Edge(lines[i]); }
            dot = Ui.At(Ui.Image(cross, Art.Disc, Color.white), 0.5f, 0.5f, 0, 0, 5, 5); Edge(dot);
            sight = Ui.At(Ui.Image(cross, null, Color.white), 0.5f, 0.5f, 0, 0, 64, 64);
            ring = Ui.At(Ui.Image(cross, Art.Hoop, new Color(1, 1, 1, 0.9f)), 0.5f, 0.5f, 0, 0, 74, 74); ring.type = Image.Type.Filled; ring.fillMethod = Image.FillMethod.Radial360; ring.fillOrigin = 2;
            for (int i = 0; i < 4; i++) { hit[i] = Ui.At(Ui.Image(cross, Art.Square, Color.white), 0.5f, 0.5f, 0, 0, 3, 15); hit[i].transform.localRotation = Quaternion.Euler(0, 0, 45 + i * 90); Edge(hit[i]); }
            headMark = Ui.At(Ui.Icon(cross, "headshot", Ui.Bad), 0.5f, 0.5f, 0, -52, 38, 38);
            damage = Ui.At(Ui.Title(cross, "", 30, Color.white), 0.5f, 0.5f, 92, -26, 130, 34);

            thumbArea = Ui.Rect("Thumbs", Root); thumbs = thumbArea.gameObject.AddComponent<CanvasGroup>(); thumbs.blocksRaycasts = false;
            Buttons(out stick, out stickKnob, out stickArrow);

            // health and armour
            RectTransform me = Ui.At(Ui.Rect("Me", safe), 0.5f, 0, -212, -12, 300, 66);
            Ui.Fill(Ui.Image(me, Art.PanelSprite, Plate));
            hpIcon = Ui.Put(Ui.Icon(me, "heal", Color.white), 12, 30, 26, 26);
            hp = Ui.Put(Ui.Title(me, "100", 38, Color.white), 44, 22, 62, 40);
            Ui.Put(Ui.Icon(me, "vest", Ui.Mana), 15, 6, 20, 20); ap = Ui.Put(Ui.Title(me, "0", 22, Ui.Mana), 45, 3, 50, 24);
            for (int i = 0; i < 10; i++) { health[i] = Ui.Put(Ui.Image(me, Art.Segment, Color.white), 101 + i * 18.6f, 29, 25, 26); armour[i] = Ui.Put(Ui.Image(me, Art.Segment, Ui.Mana), 107 + i * 18.6f, 10, 22, 11); }

            // the three weapons: a tap takes them
            float[] wide = { 172, 108, 86 }; float x = 0;
            RectTransform arms = Ui.At(Ui.Rect("Arms", safe), 0.5f, 0, 134, -12, 378, 66);
            for (int i = 0; i < 3; i++)
            {
                int n = i; var c = new Card(); cards[i] = c;
                c.Back = Ui.Put(Ui.Image(arms, Art.PanelSprite, Plate, true), x, 0, wide[i], 66); c.At = c.Back.rectTransform; x += wide[i] + 6;
                Button b = ui.Press(c.Back, () => keys.Take(n + 1)); b.transition = Selectable.Transition.None;
                c.Picture = Ui.Fill(Ui.Image(c.At, null, Color.white), 8, 3, i == 0 ? 56 : i == 1 ? 34 : 8, i == 0 ? 6 : 14); c.Picture.preserveAspect = true;
                c.Line = Ui.At(Ui.Image(c.At, Art.Square, Ui.Gold), 0, 0, 10, -2, wide[i] - 20, 3);
                if (i < 2) { c.Ammo = Ui.At(Ui.Title(c.At, "", i == 0 ? 36 : 24, Color.white, TextAnchor.LowerRight), 1, 0, -9, i == 0 ? -20 : -14, 60, 36); c.Spare = Ui.At(Ui.Label(c.At, "", 15, Ui.Dim, TextAnchor.LowerRight, true), 1, 0, -10, -5, 60, 18); }
            }

            // score and clock
            RectTransform top = Ui.At(Ui.Rect("Top", safe), 0.5f, 1, 0, 8, 420, 90);
            leftPlate = Ui.At(Ui.Image(top, Art.Slant, new Color(0.10f, 0.42f, 0.78f, 0.86f)), 0.5f, 1, -106, 0, 104, 42); rightPlate = Ui.At(Ui.Image(top, Art.Slant, new Color(0.78f, 0.16f, 0.12f, 0.86f)), 0.5f, 1, 106, 0, 104, 42); rightPlate.transform.localScale = new Vector3(-1, 1, 1);
            Ui.At(Ui.Image(top, Art.PanelSprite, new Color(0.03f, 0.045f, 0.06f, 0.82f)), 0.5f, 1, 0, 0, 122, 46);
            left = Ui.At(Ui.Title(top, "", 34, Color.white, TextAnchor.MiddleCenter), 0.5f, 1, -108, 2, 96, 40); right = Ui.At(Ui.Title(top, "", 34, Color.white, TextAnchor.MiddleCenter), 0.5f, 1, 108, 2, 96, 40);
            clock = Ui.At(Ui.Title(top, "", 34, Color.white, TextAnchor.MiddleCenter), 0.5f, 1, 0, 2, 118, 42);
            row = Ui.At(Ui.Rect("Row", top), 0.5f, 1, 0, 52, 400, 34);
            sub = Ui.At(Ui.Label(top, "", 17, Color.white, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 50, 420, 24); Ui.Shade(sub, 0.8f);

            // map with north turned to where the player looks
            radar = Ui.At(Ui.Rect("Radar", safe), 0, 1, 10, 10, 168, 168);
            Ui.Fill(Ui.Image(radar, Art.PanelSprite, new Color(0.03f, 0.05f, 0.065f, 0.7f)));
            RectTransform inside = Ui.Fill(Ui.Rect("Inside", radar), 4, 4, 4, 4); inside.gameObject.AddComponent<RectMask2D>();
            radarMap = Ui.At(Ui.Rect("Turn", inside), 0.5f, 0.5f, 0, 0, 10, 10);
            radarPicture = Ui.Image(radarMap, Art.Plan(view.Fight.Map), Color.white);
            for (int i = 0; i < 24; i++) dots.Add(Ui.At(Ui.Image(radarMap, Art.Disc, Color.white), 0.5f, 0.5f, 0, 0, 9, 9));
            Image arrow = Ui.At(Ui.Icon(inside, "up", Color.white), 0.5f, 0.5f, 0, 0, 20, 20); arrow.name = "Me";
            Image border = Ui.Image(radar, Art.FrameSprite, new Color(1, 1, 1, 0.3f)); border.name = "Border"; Ui.Fill(border);
            ping = Ui.At(Ui.Label(safe, "", 14, Ui.Dim, TextAnchor.MiddleLeft, true), 0, 1, 14, 180, 160, 18);

            Round("podium", -14, () => Board(), view.Info != null && !view.Info.Mode.Rounds || view.Info != null ? 60 : -999); Round("pause", -14, () => Pause(), 0);
            feedAt = Ui.At(Ui.Rect("Feed", safe), 1, 1, -12, 66, 420, 200);
            noteAt = Ui.At(Ui.Rect("Notes", safe), 0.5f, 0, 0, -196, 420, 100);
            bigIcon = Ui.At(Ui.Icon(safe, "skull", Ui.Gold), 0.5f, 1, 0, 100, 46, 46); big = Ui.At(Ui.Title(safe, "", 44, Color.white, TextAnchor.MiddleCenter), 0.5f, 1, 0, 146, 900, 52); small = Ui.At(Ui.Label(safe, "", 21, Color.white, TextAnchor.UpperCenter, true), 0.5f, 1, 0, 197, 900, 60); Ui.Shade(small, 0.8f);

            work = Ui.At(Ui.Rect("Work", safe), 0.5f, 0.5f, 0, 120, 300, 40); workText = Ui.At(Ui.Label(work, "", 19, Color.white, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 0, 300, 24); Ui.Shade(workText, 0.8f);
            Image wb = Ui.At(Ui.Image(work, Art.Square, new Color(0, 0, 0, 0.6f)), 0.5f, 0, 0, 0, 300, 10); workFill = Ui.Image(wb.transform, Art.Square, Ui.Gold); Ui.Fill(workFill, 1, 1, 1, 1);

            dead = Ui.At(Ui.Rect("Dead", safe), 0.5f, 0, 0, -120, 520, 118); Ui.Fill(Ui.Image(dead, Art.PanelSprite, new Color(0.05f, 0.03f, 0.03f, 0.82f)));
            deadBy = Ui.Put(Ui.Label(dead, "", 24, Color.white, TextAnchor.MiddleLeft, true), 24, 12, 330, 34); deadIn = Ui.Put(Ui.Title(dead, "", 34, Ui.Gold), 24, 52, 330, 50); deadGun = Ui.Put(Ui.Image(dead, null, Color.white), 350, 16, 150, 84); deadGun.preserveAspect = true;

            lost = Ui.At(Ui.Rect("Lost", safe), 0.5f, 1, 0, 92, 470, 72); Ui.Fill(Ui.Image(lost, Art.PanelSprite, new Color(0.30f, 0.05f, 0.03f, 0.92f)));
            lostIcon = Ui.Put(Ui.Icon(lost, "radio", Color.white), 18, 14, 44, 44); Ui.Put(Ui.Label(lost, "Connection lost", 24, Color.white, TextAnchor.MiddleLeft, true), 80, 6, 370, 32); lostText = Ui.Put(Ui.Label(lost, "", 19, new Color(1, 0.86f, 0.78f), TextAnchor.MiddleLeft), 80, 36, 370, 28);

            drillBox = Ui.At(Ui.Rect("Drills", safe), 0.5f, 1, 0, 8, 560, 60);
            if (view.Training != null)
            {
                top.gameObject.SetActive(false); feedAt.gameObject.SetActive(false);
                for (int i = 0; i < 4; i++) { int n = i; Button b = ui.Button(drillBox, i == 3 ? "Free" : Training.Drills[i].Name, Ui.Style.Quiet, () => Drill(n == 3 ? -1 : n), i == 3 ? "target" : Training.Drills[i].Icon, 17); Ui.Put(b, i * 141, 0, 136, 42); }
                drill = Ui.At(Ui.Title(safe, "", 28, Color.white, TextAnchor.MiddleCenter), 0.5f, 1, 0, 56, 700, 36);
            }
            else drillBox.gameObject.SetActive(false);

            blind = Ui.Image(Root, Art.Square, new Color(1, 1, 1, 0)); Ui.Fill(blind);
            for (int i = 0; i < 3; i++) { Image a = Ui.At(Ui.Image(cross, Art.HurtArc, new Color(1, 0.15f, 0.1f, 0)), 0.5f, 0.5f, 0, 0, 330, 330); arcs.Add(a); arcLeft.Add(0); arcYaw.Add(0); }
        }

        static void Edge(Image i) { var o = i.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.55f); o.effectDistance = new Vector2(1, -1); }
        void Round(string icon, float x, Action run, float shift) { if (shift < 0) return; Image i = Ui.At(Ui.Image(safe, Art.PanelSprite, Plate, true), 1, 1, x - shift, 10, 50, 46); ui.Press(i, run); Ui.Fill(Ui.Icon(i.transform, icon, Color.white), 12, 10, 12, 10); }

        RectTransform MakeScope()
        {
            RectTransform s = Ui.Fill(Ui.Rect("Scope", Root));
            Image c = Ui.At(Ui.Image(s, Art.ScopeLens, Color.white), 0.5f, 0.5f, 0, 0, 720, 720); c.rectTransform.anchorMin = new Vector2(0.5f, 0); c.rectTransform.anchorMax = new Vector2(0.5f, 1); c.rectTransform.sizeDelta = new Vector2(720, 0);
            foreach (int side in new[] { -1, 1 }) { Image b = Ui.Image(s, Art.Square, Color.black); b.rectTransform.anchorMin = new Vector2(side < 0 ? 0 : 0.5f, 0); b.rectTransform.anchorMax = new Vector2(side < 0 ? 0.5f : 1, 1); b.rectTransform.offsetMin = new Vector2(side < 0 ? 0 : 359, 0); b.rectTransform.offsetMax = new Vector2(side < 0 ? -359 : 0, 0); }
            s.gameObject.SetActive(false);
            return s;
        }

        public static readonly string[] keyIcon = { "fire", "aim", "jump", "crouch", "prone", "reload", "grenade", "knife", "heal", "star", "fire", "bomb", "reload" };

        void Buttons(out Image back, out Image knob, out Image arrow)
        {
            back = Ui.At(Ui.Image(thumbArea, Art.Disc, new Color(0.02f, 0.03f, 0.04f, 0.55f)), 0, 0, 0, 0, 180, 180); Image r = Ui.Image(back.transform, Art.Hoop, new Color(1, 1, 1, 0.45f)); Ui.Fill(r);
            knob = Ui.At(Ui.Image(thumbArea, Art.Disc, new Color(1, 1, 1, 0.55f)), 0, 0, 0, 0, 76, 76);
            arrow = Ui.At(Ui.Icon(back.transform, "speed", new Color(1, 1, 1, 0.8f)), 0.5f, 1, 0, -40, 34, 34);
            for (int i = 0; i < 12; i++)
            {
                var b = new Knob { Key = (Controls.Key)i }; knobs[i] = b;
                b.Back = Ui.At(Ui.Image(thumbArea, Art.Disc, new Color(0.03f, 0.045f, 0.06f, 0.5f)), 0, 0, 0, 0, 80, 80); b.At = b.Back.rectTransform;
                b.Fill = Ui.Image(b.At, Art.Disc, new Color(0, 0, 0, 0.62f)); Ui.Fill(b.Fill); b.Fill.type = Image.Type.Filled; b.Fill.fillMethod = Image.FillMethod.Radial360; b.Fill.fillOrigin = 2; b.Fill.fillClockwise = false; b.Fill.fillAmount = 0;
                b.Ring = Ui.Image(b.At, Art.Hoop, new Color(1, 1, 1, 0.55f)); Ui.Fill(b.Ring);
                string icon = keyIcon[i]; if (b.Key == Controls.Key.Grenade) icon = view.Self.Arms[3] == 25 ? "grenade" : Weapons.All[view.Self.Arms[3]].Icon; if (b.Key == Controls.Key.Skill) icon = Men.Of(view.Self.Man.Id).Icon;
                b.Icon = Ui.Icon(b.At, icon, Color.white);
                b.Small = Ui.At(Ui.Label(b.At, "", 18, Color.white, TextAnchor.MiddleCenter, true), 0.5f, 0, 0, 2, 40, 20); Ui.Shade(b.Small, 0.9f);
            }
            knobs[12] = null;
        }

        // ---------------- things that happen ----------------

        // part: head counts more. fatal: that was the end of somebody.
        public void Hit(float amount, bool head, bool fatal)
        {
            if (hitTime > 0.12f || head || fatal) { hitTime = 0; hitColor = fatal ? Ui.Bad : head ? Ui.Gold : Color.white; killed = fatal; }
            if (amount > 0) { damageSum = damageTime < 0.9f ? damageSum + amount : amount; damageTime = 0; damage.text = Mathf.RoundToInt(damageSum).ToString(); damage.color = head ? Ui.Gold : Color.white; }
            if (head) headTime = 0;
        }
        float headTime = 9;

        public void HurtFrom(float yaw) { int n = 0; for (int i = 1; i < 3; i++) if (arcLeft[i] < arcLeft[n]) n = i; for (int i = 0; i < 3; i++) if (arcLeft[i] > 0 && Mathf.Abs(Mathf.DeltaAngle(arcYaw[i], yaw)) < 25) n = i; arcLeft[n] = 1; arcYaw[n] = yaw; }

        public void Announce(string text, string below, string icon, Color c, float time = 2.2f)
        {
            big.text = Words.T(text); big.color = c; small.text = Words.T(below); bigLeft = time;
            bigIcon.gameObject.SetActive(!string.IsNullOrEmpty(icon)); if (!string.IsNullOrEmpty(icon)) { bigIcon.sprite = Art.Icon(icon); bigIcon.color = c; }
        }

        public void Note(string text, Color c)
        {
            Text t = Ui.Label(noteAt, text, 20, c, TextAnchor.MiddleCenter, true); Ui.Shade(t, 0.85f); notes.Insert(0, new Feed { At = t.rectTransform, Left = 2 });
            if (notes.Count > 3) { UnityEngine.Object.Destroy(notes[3].At.gameObject); notes.RemoveAt(3); }
            for (int i = 0; i < notes.Count; i++) Ui.At(t = notes[i].At.GetComponent<Text>(), 0.5f, 0, 0, -i * 26, 420, 26);
        }

        public void Killed(string by, string victim, int weapon, bool head, int byTeam, int team, bool mine)
        {
            var row_ = Ui.Rect("Kill", feedAt); float x = 10;
            Ui.Fill(Ui.Image(row_, Art.PanelSprite, mine ? new Color(0.30f, 0.17f, 0.03f, 0.82f) : Plate));
            if (by != "") { float w = Mathf.Min(150, 12 + by.Length * 10.4f); Ui.Put(Ui.Label(row_, by, 17, MapView.Side(byTeam, view.Team), TextAnchor.MiddleLeft, true), x, 3, w, 26); x += w; }
            Weapon g = Weapons.Get(weapon); Sprite s = g != null ? Art.Weapon(g.Key) : Art.Icon(weapon == -2 ? "strike" : weapon == -3 || weapon == -4 ? "bomb" : "skull");
            Image p = Ui.Put(Ui.Image(row_, s, Color.white), x, 3, g != null ? 62 : 28, 26); p.preserveAspect = true; x += g != null ? 66 : 34;
            if (head) { Ui.Put(Ui.Icon(row_, "headshot", Ui.Bad), x, 4, 24, 24); x += 30; }
            { float w = Mathf.Min(150, 12 + victim.Length * 10.4f); Ui.Put(Ui.Label(row_, victim, 17, MapView.Side(team, view.Team), TextAnchor.MiddleLeft, true), x, 3, w, 26); x += w; }
            feed.Insert(0, new Feed { At = row_, Left = 5 });
            if (feed.Count > 5) { UnityEngine.Object.Destroy(feed[5].At.gameObject); feed.RemoveAt(5); }
            row_.sizeDelta = new Vector2(x + 6, 32);
            for (int i = 0; i < feed.Count; i++) { float w = i == 0 ? x + 6 : feed[i].At.sizeDelta.x; Ui.At(feed[i].At, 1, 1, 0, i * 36, w, 32); }
        }

        public void Died(string by, int weapon, bool head)
        {
            deadBy.text = by == "" ? Words.T("You are out") : Words.T("Killed by") + " " + by; Weapon g = Weapons.Get(weapon); deadGun.sprite = g != null ? Art.Weapon(g.Key) : Art.Icon("skull"); if (head) deadBy.text += "  (" + Words.T("headshot") + ")";
        }

        // ---------------- every frame ----------------

        Vector2 On(Vector2 pixel) { return pixel * k; }
        static void PlaceAt(Component c, Vector2 p, float size) { var r = (RectTransform)c.transform; r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = p; r.sizeDelta = new Vector2(size, size); }
        static void On(Component c, bool on) { if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on); }

        public void Draw(float dt, CameraRig rig, bool overFoe, int ms, float offline)
        {
            k = ((RectTransform)ui.Canvas.transform).rect.height / View.Height;
            safe.anchorMin = ui.Safe.anchorMin; safe.anchorMax = ui.Safe.anchorMax; safe.offsetMin = safe.offsetMax = Vector2.zero;
            Soldier me = view.Self; bool alive = me.Alive;
            Middle(me, dt, rig, overFoe && alive);
            Thumbs(me);
            State(me);
            if (view.Info != null) Score(me);
            Plan(me, rig);
            World_(me, rig);
            Overlays(me, dt, rig);
            Messages(dt);
            bool gone = offline > 0.7f; On(lost, gone);
            if (gone) { lostText.text = Words.T("Trying again. Your place is kept for") + " " + Mathf.CeilToInt(Mathf.Max(0, 20 - offline)) + " s"; lostIcon.color = new Color(1, 1, 1, Mathf.Repeat(Time.time, 1) < 0.5f ? 1 : 0.35f); }
            ping.text = ms >= 0 && !gone ? ms + " ms" : ""; ping.color = ms > 180 ? Ui.Bad : ms > 100 ? Ui.Gold : Ui.Dim;
            if (view.Training != null)
            {
                Training t = view.Training;
                drill.text = t.Drill < 0 ? (t.Shots > 0 ? Mathf.RoundToInt(t.Hits * 100f / t.Shots) + "%   " + t.Heads + " " + Words.T("headshots") + (t.Fight.Time - lastHit < 3 ? "      " + Mathf.RoundToInt(t.LastDamage) + "  ·  " + t.LastWay.ToString("0") + " m" : "") : "") : Ui.Time(t.Left) + "    " + t.Points + " " + Words.T("points");
                if (t.Hits != hits) { hits = t.Hits; lastHit = t.Fight.Time; }
            }
        }
        int hits; float lastHit = -9;

        void Middle(Soldier me, float dt, CameraRig rig, bool foe)
        {
            hitTime += dt; damageTime += dt; headTime += dt;
            Weapon w = me.Gun; bool scoped = rig.Scoped;
            On(scope, scoped);
            bool show = me.Alive && !scoped && w.Kind != Kind.Knife && !(w.Scope && me.Aiming < 0.3f && false);
            int kind = Settings.Cross; Color c = foe ? Ui.Bad : Look.Rgb(CrossColors[Mathf.Clamp(Settings.CrossColor, 0, CrossColors.Length - 1)]);
            float gap = Mathf.Tan(Fight.SpreadOf(me) * Mathf.Deg2Rad) / Mathf.Tan(rig.Cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 360, len = 11, thick = 3;
            for (int i = 0; i < 4; i++)
            {
                bool on = show && kind < 3 && !(kind == 2 && i == 0); On(lines[i], on); if (!on) continue;
                Vector2 d = i == 0 ? Vector2.up : i == 1 ? Vector2.right : i == 2 ? Vector2.down : Vector2.left; RectTransform r = lines[i].rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = d * (gap + 5 + len / 2); r.sizeDelta = i % 2 == 0 ? new Vector2(thick, len) : new Vector2(len, thick); lines[i].color = c;
            }
            On(dot, show && (kind == 0 || kind == 3) || me.Alive && w.Kind == Kind.Knife); dot.color = c;
            On(sight, show && kind > 3); if (kind != crossKind) { crossKind = kind; if (kind > 3) sight.sprite = Art.Crosshair(kind); } sight.color = c; float z = Mathf.Clamp(40 + gap * 1.6f, 44, 150); sight.rectTransform.sizeDelta = new Vector2(z, z);
            float busy = me.Reloading > 0 ? 1 - me.Reloading / Mathf.Max(0.1f, me.ReloadTotal) : me.Healing > 0 ? 1 - me.Healing / 2.4f : -1; On(ring, busy >= 0 && me.Alive); if (busy >= 0) { ring.fillAmount = busy; ring.color = me.Healing > 0 ? Ui.Good : new Color(1, 1, 1, 0.9f); }
            float h = hitTime / (killed ? 0.45f : 0.24f);
            for (int i = 0; i < 4; i++) { On(hit[i], h < 1); if (h >= 1) continue; float out_ = 13 + (1 - Mathf.Clamp01(h * 4)) * 8 + (killed ? 4 : 0); hit[i].rectTransform.anchoredPosition = Quaternion.Euler(0, 0, 45 + i * 90) * Vector3.up * out_; hit[i].rectTransform.sizeDelta = new Vector2(killed ? 4 : 3, killed ? 18 : 14); Color q = hitColor; q.a = 1 - h * h; hit[i].color = q; }
            On(headMark, headTime < 0.7f); if (headTime < 0.7f) { headMark.color = new Color(1, 0.62f, 0.18f, 1 - headTime / 0.7f); headMark.transform.localScale = Vector3.one * (1 + Mathf.Clamp01(0.12f - headTime) * 5); }
            On(damage, damageTime < 0.9f); if (damageTime < 0.9f) { Color q = damage.color; q.a = Mathf.Clamp01((0.9f - damageTime) * 3); damage.color = q; }
            for (int i = 0; i < 3; i++) { arcLeft[i] = Mathf.Max(0, arcLeft[i] - dt * 0.8f); On(arcs[i], arcLeft[i] > 0); if (arcLeft[i] > 0) { arcs[i].color = new Color(1, 0.16f, 0.1f, Mathf.Clamp01(arcLeft[i] * 1.6f)); arcs[i].transform.localRotation = Quaternion.Euler(0, 0, -Mathf.DeltaAngle(keys.Yaw, arcYaw[i])); } }
        }

        void Thumbs(Soldier me)
        {
            bool touch = (Application.isMobilePlatform || View.Fixed.x > 0) && !Pad.Active, on = touch && me.Alive;
            On(stick, on); On(stickKnob, on); thumbs.alpha = Settings.HudAlpha;
            if (on) { PlaceAt(stick, On(keys.StickCentre), keys.StickRadius * 2 * k); PlaceAt(stickKnob, On(keys.StickKnob), keys.StickRadius * 0.86f * k); stickKnob.color = keys.SprintLock ? Ui.Gold : new Color(1, 1, 1, keys.StickOn ? 0.75f : 0.45f); stickArrow.color = keys.SprintLock ? Ui.Gold : new Color(1, 1, 1, keys.StickOn ? 0.8f : 0); }
            for (int i = 0; i < 12; i++)
            {
                Knob b = knobs[i]; Controls.Button q = keys[b.Key]; bool show = on;
                switch (b.Key)
                {
                    case Controls.Key.Grenade: show &= me.Nades > 0; b.Small.text = me.Nades > 1 ? me.Nades.ToString() : ""; break;
                    case Controls.Key.Heal: show &= me.Medkits > 0; b.Icon.color = me.Hp < Fight.Health ? Color.white : new Color(1, 1, 1, 0.45f); break;
                    case Controls.Key.Aim: show &= me.Held < 2; break;
                    case Controls.Key.Reload: show &= me.Held < 2; break;
                    case Controls.Key.Knife: show &= me.Held != 2; break;
                    case Controls.Key.Fire2: show &= !Settings.AutoFire; break;
                    case Controls.Key.Use: show &= view.CanUse; break;
                }
                q.Shown = show; On(b.At, show); if (!show) continue;
                bool lit = q.Down || b.Key == Controls.Key.Aim && keys.Aiming || b.Key == Controls.Key.Crouch && keys.Stance == 1 || b.Key == Controls.Key.Prone && keys.Stance == 2;
                bool fire = b.Key == Controls.Key.Fire;
                // Only laid out again when something moved: every change makes the whole interface be built again.
                float size = q.Radius * 2 * k * (q.Down ? 0.94f : 1); Vector2 at = On(q.At);
                if (at != b.Placed || size != b.Size) { b.Placed = at; b.Size = size; PlaceAt(b.At, at, size); float pad = size * (fire ? 0.2f : 0.23f); Ui.Fill(b.Icon, pad, pad, pad, pad); }
                b.Back.color = lit ? new Color(1, 0.55f, 0.12f, 0.85f) : fire ? new Color(0.68f, 0.12f, 0.07f, 0.84f) : new Color(0.03f, 0.045f, 0.06f, 0.80f); b.Ring.color = lit ? new Color(1, 0.8f, 0.5f, 1) : new Color(1, 1, 1, fire ? 0.8f : 0.5f);
                if (b.Key == Controls.Key.Skill) { SkillDef s = Men.Of(me.Man.Id); bool ready = me.SkillWait <= 0; b.Fill.fillAmount = Mathf.Clamp01(me.SkillWait / Mathf.Max(1, s.Wait)); b.Small.text = ready ? "" : Mathf.CeilToInt(me.SkillWait).ToString(); b.Icon.color = ready ? Ui.Gold : new Color(1, 1, 1, 0.5f); b.Ring.color = ready ? Ui.Gold : new Color(1, 1, 1, 0.35f); }
            }
        }

        void State(Soldier me)
        {
            int h = Mathf.CeilToInt(me.Hp); hp.text = h.ToString(); ap.text = Mathf.CeilToInt(me.Armour).ToString();
            Color c = h > 60 ? Color.white : h > 30 ? Ui.Gold : Ui.Bad; if (h <= 30 && Mathf.Repeat(Time.time, 0.6f) < 0.25f) c = Color.Lerp(c, Color.white, 0.6f);
            hp.color = hpIcon.color = c;
            for (int i = 0; i < 10; i++) { float a = Mathf.Clamp01((me.Hp - i * 10) / 10), b = Mathf.Clamp01((me.Armour - i * 10) / 10); health[i].color = a > 0 ? new Color(c.r, c.g, c.b, 0.35f + 0.65f * a) : new Color(1, 1, 1, 0.13f); armour[i].color = b > 0 ? new Color(Ui.Mana.r, Ui.Mana.g, Ui.Mana.b, 0.35f + 0.65f * b) : new Color(1, 1, 1, 0.1f); }
            for (int i = 0; i < 3; i++)
            {
                Card q = cards[i]; Weapon w = Weapons.All[me.Arms[i]]; bool on = me.Held == i;
                if (q.Shown != w.Id) { q.Shown = w.Id; q.Picture.sprite = Art.Weapon(w.Key); }
                q.Back.color = on ? new Color(0.10f, 0.13f, 0.17f, 0.92f) : new Color(0.03f, 0.045f, 0.06f, 0.76f); q.Picture.color = new Color(1, 1, 1, on ? 1 : 0.82f); On(q.Line, on);
                if (i == 2) continue;
                bool low = me.Ammo[i] <= w.Magazine * 0.25f; q.Ammo.text = me.Ammo[i].ToString(); q.Ammo.color = low ? Ui.Bad : on ? Color.white : Ui.Dim; q.Spare.text = view.Fight.Endless ? "∞" : me.Spare[i].ToString();
            }
        }

        void Score(Soldier me)
        {
            MatchInfo n = view.Info; ModeDef m = n.Mode;
            float t = n.State == MatchInfo.Stage.Ready || n.State == MatchInfo.Stage.Pause ? n.Wait : m.Rule == Rule.Bomb && n.Planted ? n.Fuse : n.Clock; clock.text = Ui.Time(Mathf.Ceil(t)); clock.color = n.Planted || t < 15 && n.State == MatchInfo.Stage.Play ? Ui.Bad : Color.white;
            if (!m.TwoSides)
            {
                int best = 0, place = 1; foreach (Soldier s in view.Fight.Soldiers) { if (s.Gone) continue; best = Mathf.Max(best, s.Kills); if (s.Kills > me.Kills) place++; }
                left.text = me.Kills.ToString(); right.text = best.ToString(); sub.text = Words.T("Place") + " " + place + "   ·   " + Words.T("First to") + " " + m.Goal; return;
            }
            int own = view.Team; left.text = ((int)n.Score[own]).ToString(); right.text = ((int)n.Score[1 - own]).ToString();
            sub.text = n.State == MatchInfo.Stage.Ready ? Words.T(m.Name) : m.Rule == Rule.Bomb ? (n.Planted ? Words.T(n.Attackers == own ? "Protect the bomb" : "Defuse the bomb") : Words.T(n.Attackers == own ? "Plant the bomb at A or B" : "Protect A and B")) : m.Rule == Rule.Rounds ? Words.T("Round") + " " + n.Round : m.Rule == Rule.Deathmatch ? Words.T("First to") + " " + m.Goal : "";
            On(sub, sub.text != "");
            if (n.Posts.Count == 0) return;
            On(sub, n.State == MatchInfo.Stage.Ready);
            while (rowDisc.Count < n.Posts.Count) { int i = rowDisc.Count; Image d = Ui.At(Ui.Image(row, Art.Disc, Plate), 0.5f, 1, (i - (n.Posts.Count - 1) / 2f) * 46, 0, 34, 34), f = Ui.Image(d.transform, Art.Disc, Color.white); Ui.Fill(f, 2, 2, 2, 2); f.type = Image.Type.Filled; f.fillMethod = Image.FillMethod.Radial360; f.fillOrigin = 2; Text x = Ui.Label(d.transform, ((char)('A' + i)).ToString(), 20, Color.white, TextAnchor.MiddleCenter, true); Ui.Fill(x); Ui.Shade(x, 0.7f); rowDisc.Add(d); rowFill.Add(f); rowText.Add(x); }
            for (int i = 0; i < rowDisc.Count; i++) { Post p = n.Posts[i]; int side = p.Value > 0 ? 0 : 1; rowFill[i].fillAmount = Mathf.Abs(p.Value); Color c = MapView.Side(side, own); rowFill[i].color = p.Fought && Mathf.Repeat(Time.time, 0.5f) < 0.25f ? Color.white : c; On(rowDisc[i], n.State != MatchInfo.Stage.Ready); }
        }

        void Plan(Soldier me, CameraRig rig)
        {
            radarMap.localRotation = Quaternion.Euler(0, 0, keys.Yaw);
            MapDef d = view.Fight.Map; var at = new Vector2(me.Pos.X, me.Pos.Z) * radarScale; Vector2 size = new Vector2(d.HalfX * 2, d.HalfZ * 2) * radarScale;
            RectTransform p = radarPicture.rectTransform; p.anchorMin = p.anchorMax = p.pivot = new Vector2(0.5f, 0.5f); p.sizeDelta = size; p.anchoredPosition = -at;
            int n = 0;
            if (view.Info != null)
            {
                foreach (Post q in view.Info.Posts) Dot(ref n, at, q.Pos, MapView.Side(q.Owner, view.Team), 15);
                if (view.Info.Mode.Rule == Rule.Bomb) { foreach (V3 q in d.Sites) Dot(ref n, at, q, Ui.Gold, 13); if (view.Info.Planted) Dot(ref n, at, view.Info.BombPos, Mathf.Repeat(Time.time, 0.5f) < 0.25f ? Color.white : Ui.Bad, 15); }
            }
            foreach (Soldier s in view.Fight.Soldiers)
            {
                if (s == me || !s.Alive || s.Gone) continue;
                bool foe = view.Fight.Foes(me, s);
                // Enemies appear while they shoot or while a scan shows them.
                if (foe && s.Marked <= 0 && view.Fight.Time - s.LastShot > 1.2f) continue;
                Dot(ref n, at, s.Pos, MapView.Side(foe ? 1 - view.Team : view.Team, view.Team), 9);
            }
            for (int i = n; i < dots.Count; i++) On(dots[i], false);
        }

        void Dot(ref int n, Vector2 middle, V3 pos, Color c, float size)
        {
            if (n >= dots.Count) return; Image i = dots[n++]; On(i, true); Vector2 o = Vector2.ClampMagnitude(new Vector2(pos.X, pos.Z) * radarScale - middle, 76);
            i.rectTransform.anchoredPosition = o; i.rectTransform.sizeDelta = new Vector2(size, size); i.color = c;
        }

        bool Spot(CameraRig rig, Vector3 world, out Vector2 at) { Vector3 p = rig.Cam.WorldToScreenPoint(world); at = On(new Vector2(p.x, p.y)); return p.z > 0.2f; }

        void World_(Soldier me, CameraRig rig)
        {
            int n = 0, q = 0; Vector2 at;
            foreach (Soldier s in view.Fight.Soldiers)
            {
                if (s == me || !s.Alive || s.Gone || view.Training != null) continue;
                bool foe = view.Fight.Foes(me, s); Vector3 top = view.TopOf(s.Index);
                if (!foe && n < names.Count && Spot(rig, top, out at)) { Text t = names[n++]; On(t, true); t.text = s.Name; t.color = new Color(0.45f, 0.78f, 1, 0.95f); PlaceName(t, at); }
                else if (foe && view.Target == s.Index && n < names.Count && Spot(rig, top, out at)) { Text t = names[n++]; On(t, true); t.text = s.Name; t.color = Ui.Bad; PlaceName(t, at); }
                if (foe && s.Marked > 0 && q < marks.Count && Spot(rig, top, out at)) { Image m = marks[q++]; On(m, true); PlaceAt(m, at + Vector2.up * 12, 34); }
            }
            for (; n < names.Count; n++) On(names[n], false); for (; q < marks.Count; q++) On(marks[q], false);
            int g = 0;
            if (view.Info != null)
            {
                for (int i = 0; i < view.Info.Posts.Count; i++) { Post p = view.Info.Posts[i]; Sign(ref g, rig, p.Pos, ((char)('A' + i)).ToString(), MapView.Side(p.Owner, view.Team)); }
                if (view.Info.Mode.Rule == Rule.Bomb) { if (view.Info.Planted) Sign(ref g, rig, view.Info.BombPos, "!", Ui.Bad); else for (int i = 0; i < view.Fight.Map.Sites.Length; i++) Sign(ref g, rig, view.Fight.Map.Sites[i], ((char)('A' + i)).ToString(), Ui.Gold); }
            }
            for (; g < signs.Count; g++) On(signs[g], false);
        }
        void Sign(ref int g, CameraRig rig, V3 pos, string text, Color c)
        {
            if (g >= signs.Count) return; Vector2 at; bool ahead = Spot(rig, new Vector3(pos.X, pos.Y + 4.9f, pos.Z), out at); Image s = signs[g]; On(s, ahead); if (ahead) { PlaceAt(s, at, 36); c.a = 0.72f; s.color = c; signText[g].text = text; } g++;
        }
        static void PlaceName(Text t, Vector2 p) { RectTransform r = t.rectTransform; r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = new Vector2(0.5f, 0); r.anchoredPosition = p; }

        void Overlays(Soldier me, float dt, CameraRig rig)
        {
            float low = me.Alive ? Mathf.Clamp01((38 - me.Hp) / 38) : 0.25f, since = view.Fight.Time - view.LastHurt; vignette.color = new Color(0.75f, 0.02f, 0.01f, Mathf.Clamp01(low * (0.55f + 0.12f * Mathf.Sin(Time.time * 5)) + Mathf.Clamp01(0.5f - since) * 0.7f));
            float b = me.Alive ? Mathf.Clamp01(me.Blind / 1.6f) : 0; blind.color = new Color(1, 1, 1, b); On(blind, b > 0);
            MatchInfo n = view.Info;
            On(dead, !me.Alive && n != null && n.State == MatchInfo.Stage.Play);
            if (!me.Alive && n != null) deadIn.text = n.Mode.Rounds ? Words.T("You are back next round") : Words.T("Back in") + " " + Mathf.CeilToInt(Mathf.Max(0, me.Back));
            bool working = n != null && n.Mode.Rule == Rule.Bomb && n.Worker == view.Me && n.Work > 0; On(work, working); if (working) { workFill.rectTransform.anchorMax = new Vector2(n.Work, 1); workText.text = Words.T(n.Planted ? "Defusing..." : "Planting..."); }
        }

        void Messages(float dt)
        {
            for (int i = feed.Count - 1; i >= 0; i--) if ((feed[i].Left -= dt) <= 0) { UnityEngine.Object.Destroy(feed[i].At.gameObject); feed.RemoveAt(i); }
            for (int i = notes.Count - 1; i >= 0; i--) if ((notes[i].Left -= dt) <= 0) { UnityEngine.Object.Destroy(notes[i].At.gameObject); notes.RemoveAt(i); }
            bigLeft -= dt; bool on = bigLeft > 0; On(big, on); On(small, on && small.text != ""); if (!on) On(bigIcon, false);
            if (on) { float a = Mathf.Clamp01(bigLeft * 3); foreach (Graphic g in new Graphic[] { big, small, bigIcon }) { Color c = g.color; c.a = a; g.color = c; } }
        }

        public void Destroy() { UnityEngine.Object.Destroy(Root.gameObject); }
    }
}
