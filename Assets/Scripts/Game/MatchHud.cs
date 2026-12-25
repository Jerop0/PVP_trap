using System;
using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RuneTrap
{
    // What a battle between teams adds to the screen: score, clock, small map, who beat whom, and coming back.
    public class MatchHud
    {
        class Line { public RectTransform Root; public Text By, Whom; public Image Gun; public float Age; }

        readonly BattleInfo info;
        readonly Ui.Meter left, right;
        readonly Text ours, theirs, clock, goal, back, killer;
        readonly RectTransform map;
        readonly RawImage picture;
        readonly Vector2 scale;
        readonly List<Image> dots = new List<Image>(), postDots = new List<Image>(), postMarks = new List<Image>();
        readonly List<Text> postNames = new List<Text>();
        readonly Image arrow;
        readonly List<Line> lines = new List<Line>();
        readonly float[] seen = new float[64];
        readonly bool two;
        float nextLook;
        string lastKiller = "";
        public Action OpenBoard = delegate { };
        public Action Leave;                        // null: this phone runs the battle for friends, so it has to stay
        readonly Button leave;
        int place;

        public static readonly Color Blue = new Color(0.4f, 0.74f, 1f), Red = new Color(1f, 0.42f, 0.34f);

        public MatchHud(Ui ui, RectTransform root, BattleInfo info)
        {
            this.info = info;
            two = info.Mode.TwoSides;
            RectTransform top = Ui.At(Ui.Box(root, new Color(0.05f, 0.08f, 0.14f, 0.92f), Color.clear, true), 0.5f, 1, 0, 10, two ? 388 : 250, 58);
            ui.Press(top.GetComponent<Image>(), () => OpenBoard());
            clock = Ui.At(Ui.Label(top, "", 23, Ui.Text, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 3, 110, 30);
            goal = Ui.At(Ui.Label(top, "", 14, Ui.Dim, TextAnchor.MiddleCenter), 0.5f, 0, 0, -5, 150, 20);
            if (two)
            {
                ours = Ui.At(Ui.Label(top, "0", 34, Blue, TextAnchor.MiddleRight, true), 0.5f, 1, -96, 2, 90, 40);
                theirs = Ui.At(Ui.Label(top, "0", 34, Red, TextAnchor.MiddleLeft, true), 0.5f, 1, 96, 2, 90, 40);
                left = Ui.Bar(top, Blue); Ui.Put(left.Root, 10, 43, 118, 9);
                right = Ui.Bar(top, Red); Ui.Put(right.Root, 260, 43, 118, 9);
            }
            for (int i = 0; i < info.Posts.Count; i++)
            {
                float x = (i - (info.Posts.Count - 1) / 2f) * 46;
                Image d = Ui.At(Ui.Image(root, Art.Disc, Ui.Dim), 0.5f, 1, x, 74, 34, 34);
                Ui.Fill(Ui.Image(d.transform, Art.Hoop, Color.white));
                postNames.Add(Ui.Fill(Ui.Label(d.transform, info.Posts.Count == 1 ? "" : ((char)('A' + i)).ToString(), 18, Ui.Text, TextAnchor.MiddleCenter, true)));
                postDots.Add(d);
            }

            // The small map. Up is always forward.
            ArenaDef a = info.Map;
            float hx = a.Boxed ? a.HalfX : a.Radius, hz = a.Boxed ? a.HalfZ : a.Radius, k = Mathf.Min(150 / (hx * 2), 196 / (hz * 2));
            map = Ui.At(Ui.Box(root, new Color(0.03f, 0.05f, 0.09f, 0.9f), Color.clear, false), 1, 1, -14, 70, hx * 2 * k + 10, hz * 2 * k + 10);
            scale = new Vector2(k, k);
            picture = Ui.Rect("Map", map).gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            picture.texture = Draw(a, hx, hz);
            Ui.Fill(picture, 5, 5, 5, 5);
            foreach (Post p in info.Posts) { Image m = Mark(Art.Hoop, Ui.Gold, Mathf.Max(12, p.Radius * 2 * k)); At(m, p.Pos); postMarks.Add(m); }
            arrow = Mark(Art.Icon("pointer"), Ui.Gold, 16);

            back = Ui.At(Ui.Title(root, "", 50, Ui.Text, TextAnchor.MiddleCenter), 0.5f, 0.5f, 0, -46, 700, 70);
            killer = Ui.At(Ui.Label(root, "", 24, Ui.Dim, TextAnchor.MiddleCenter, true), 0.5f, 0.5f, 0, 8, 700, 34);
            Ui.Shade(killer, 0.9f);
            leave = Ui.At(ui.Button(root, "Leave", Ui.Style.Normal, () => { if (Leave != null) Leave(); }, null, 22), 0.5f, 0.5f, 0, 66, 240, 60);
            leave.gameObject.SetActive(false);
            for (int i = 0; i < 5; i++)
            {
                var l = new Line { Root = Ui.Put(Ui.Box(root, new Color(0.04f, 0.06f, 0.1f, 0.88f), Color.clear, false), 14, 96 + i * 29, 292, 26), Age = 99 };
                l.By = Ui.Put(Ui.Label(l.Root, "", 16, Blue, TextAnchor.MiddleRight, true), 4, 0, 116, 26);
                l.Gun = Ui.Put(Ui.Image(l.Root, null, Color.white), 124, 2, 44, 22); l.Gun.preserveAspect = true;
                l.Whom = Ui.Put(Ui.Label(l.Root, "", 16, Red, TextAnchor.MiddleLeft, true), 172, 0, 116, 26);
                l.Root.gameObject.SetActive(false);
                lines.Add(l);
            }
        }

        public void Destroy() { if (picture != null) UnityEngine.Object.Destroy(picture.texture); }

        static Texture2D Draw(ArenaDef a, float hx, float hz)
        {
            const float per = 3;
            int w = Mathf.CeilToInt(hx * 2 * per), h = Mathf.CeilToInt(hz * 2 * per);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = new V2((x + 0.5f) / per - hx, (y + 0.5f) / per - hz);
                    px[y * w + x] = !a.Contains(p) ? new Color32(0, 0, 0, 0) : a.Map.Hits(p, 0.02f, false) ? new Color32(150, 162, 186, 255) : a.Map.Hits(p, 0.02f, true) ? new Color32(78, 92, 118, 255) : a.Map.Bush(p) ? new Color32(48, 98, 66, 255) : new Color32(32, 42, 60, 235);
                }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Small map", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        Image Mark(Sprite s, Color c, float size)
        {
            Image i = Ui.Image(map, s, c);
            i.rectTransform.anchorMin = i.rectTransform.anchorMax = i.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            i.rectTransform.sizeDelta = new Vector2(size, size);
            return i;
        }
        void At(Image i, V2 p) { i.rectTransform.anchoredPosition = new Vector2(p.X * scale.x, p.Z * scale.y); }

        // Somebody fell.
        public void Fell(Duel d, int by, int whom)
        {
            Fighter a = d.Find(by), b = d.Find(whom);
            if (b == null) return;
            Line l = lines[lines.Count - 1];
            lines.RemoveAt(lines.Count - 1);
            lines.Insert(0, l);
            for (int i = 0; i < lines.Count; i++) Ui.Put(lines[i].Root, 14, 96 + i * 29, 292, 26);
            l.Age = 0;
            l.By.text = Name(a); l.By.color = Side(a);
            l.Whom.text = Name(b); l.Whom.color = Side(b);
            l.Gun.sprite = a != null && a.Armed ? GunArt.Picture(a.Gun.Id) : Art.Icon("skull");
            if (whom == 0) lastKiller = a != null && a != b ? Name(a) : "";
        }

        string Name(Fighter f) { return f == null ? "The ring" : f.Class.Monster ? f.Class.Name : info.NameOf(f.Index); }
        static Color Side(Fighter f) { return f == null ? Ui.Dim : f.Index == 0 ? Ui.Gold : f.Team == 0 ? Blue : Red; }

        // ---------------- every frame ----------------

        public void Draw(Duel d)
        {
            ModeDef m = info.Mode;
            Fighter me = d.Fighters[0];
            clock.text = Ui.Time(Mathf.Max(0, Mathf.Ceil(info.Clock)));
            clock.color = info.Clock < 20 && info.State == BattleInfo.Stage.Play ? Ui.Bad : Ui.Text;
            goal.text = m.Rule == Rule.Rounds ? Words.T("Round") + " " + info.Round : m.Rule == Rule.Showdown ? info.Left + " " + Words.T("standing") : m.Rule == Rule.Raid ? Words.T("Lives") + " " + info.Lives : Words.T("Goal") + " " + m.Goal;
            if (two)
            {
                ours.text = ((int)info.Score[0]).ToString(); theirs.text = ((int)info.Score[1]).ToString();
                left.Set(info.Score[0] / m.Goal, true); right.Set(info.Score[1] / m.Goal, true);
            }
            for (int i = 0; i < postDots.Count; i++)
            {
                Post p = info.Posts[i];
                Color c = p.Fought ? Color.Lerp(Blue, Red, Mathf.PingPong(Time.time * 3, 1)) : p.Owner == 0 ? Blue : p.Owner == 1 ? Red : Ui.Dim;
                postDots[i].color = new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f, 0.95f);
                postMarks[i].color = c;
            }

            bool down = !me.Alive && info.State == BattleInfo.Stage.Play;
            bool over = down && info.BackIn <= 0 && (m.Rule == Rule.Showdown || m.Rule == Rule.Raid && info.Lives <= 0);
            if (!down) place = 0; else if (place == 0) place = info.Left + 1;
            back.text = !down ? "" : info.BackIn > 0 ? Words.T("Back in") + " " + Mathf.CeilToInt(info.BackIn) : m.Rule == Rule.Showdown ? Words.T("Place") + " " + place : over ? Words.T("You are out") : "";
            bool may = over && Leave != null;
            if (leave.gameObject.activeSelf != may) leave.gameObject.SetActive(may);
            killer.text = down && lastKiller != "" ? Words.T("Defeated by") + " " + lastKiller : "";
            foreach (Line l in lines) { l.Age += Time.deltaTime; bool on = l.Age < 6; if (l.Root.gameObject.activeSelf != on) l.Root.gameObject.SetActive(on); }

            if (Time.time >= nextLook) { nextLook = Time.time + 0.2f; LookAround(d); }
            int n = 0;
            foreach (Fighter f in d.Fighters)
            {
                if (f.Index == 0 || !f.Alive || f.Class.Fixed || f.Master >= 0 || f.Team != 0 && (f.Index >= seen.Length || seen[f.Index] < Time.time)) continue;
                if (n == dots.Count) dots.Add(Mark(Art.Disc, Color.white, 9));
                Image i = dots[n++];
                i.gameObject.SetActive(true);
                i.color = f.Class.Boss ? Ui.Bad : f.Team == 0 ? Blue : Red;
                i.rectTransform.sizeDelta = Vector2.one * (f.Class.Boss ? 16 : 9);
                At(i, f.Pos);
            }
            for (int i = n; i < dots.Count; i++) dots[i].gameObject.SetActive(false);
            arrow.enabled = me.Alive;
            At(arrow, me.Pos);
            arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(me.Facing.Z, me.Facing.X) * Mathf.Rad2Deg);
        }

        // Enemies are on the map while somebody of the own team can see them, and for a moment after they fired.
        void LookAround(Duel d)
        {
            foreach (Fighter e in d.Fighters)
            {
                if (e.Team == 0 || !e.Alive || e.Hidden || e.Index >= seen.Length) continue;
                bool found = e.Trigger > 0;
                foreach (Fighter f in d.Fighters) { if (found) break; found = f.Team == 0 && f.Alive && (f.Pos - e.Pos).Len < 15 && d.CanSee(f.Pos, e.Pos); }
                if (found) seen[e.Index] = Time.time + 1.2f;
            }
        }
    }
}
