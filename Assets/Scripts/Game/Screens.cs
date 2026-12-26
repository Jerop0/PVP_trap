using System;
using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RuneTrap
{
    public enum Page { None, Lobby, Play, Training, Weapons, Soldiers, Tasks, Ranking, Shop, Settings, Waiting, Result, Buttons }

    // All menus. A page is thrown away and built again whenever something changes; that keeps every page a simple list of pieces.
    public partial class Screens
    {
        readonly GameMain game; readonly Ui ui;
        RectTransform root, popup, toast; Text toastText; float toastLeft;
        public Page Now { get; private set; }
        public float Side { get; private set; }             // where the soldier stands: -1 left, 1 right
        public bool ShowSoldier { get; private set; }
        public bool HasPopup { get { return popup != null; } }
        Profile P { get { return game.Profile; } }
        Online Net { get { return game.Online; } }
        float W { get { return ui.Safe.rect.width; } }
        float H { get { return ui.Safe.rect.height; } }
        readonly int[] tab = new int[12]; readonly Dictionary<Page, float> scrolled = new Dictionary<Page, float>(); ScrollRect scroll;
        static DateTime Utc { get { return DateTime.UtcNow; } }
        static readonly Color Glass = new Color(0.05f, 0.07f, 0.09f, 0.86f), Dark = new Color(0.03f, 0.04f, 0.055f, 0.93f);

        public Screens(GameMain game, Ui ui)
        {
            this.game = game; this.ui = ui;
            toast = Ui.At(Ui.Box(ui.Safe, new Color(0.08f, 0.10f, 0.13f, 0.96f), new Color(1, 0.62f, 0.18f, 0.6f), false), 0.5f, 0, 0, -96, 620, 54); toast.name = "Toast";
            toastText = Ui.Label(toast, "", 20, Color.white, TextAnchor.MiddleCenter, true); Ui.Fill(toastText, 16, 2, 16, 2); toast.gameObject.SetActive(false);
        }

        // ---------------- opening ----------------

        public void Open(Page p)
        {
            Keep();
            bool other = p != Now; Now = p;
            if (root != null) { root.gameObject.SetActive(false); UnityEngine.Object.Destroy(root.gameObject); root = null; }
            ShowSoldier = p == Page.Lobby || p == Page.Soldiers || p == Page.Weapons; Side = p == Page.Weapons ? W > 1500 ? 1.9f : 2.1f : 0;
            if (p == Page.None || p == Page.Result) return;          // the result builds its own page
            root = Ui.Rect("Page " + p, ui.Safe); root.SetAsFirstSibling();
            if (p != Page.Lobby && p != Page.Soldiers && p != Page.Weapons) { Image d = Ui.Image(root, Art.Square, Dark, true); Ui.Fill(d, -200, -100, -200, -100); }
            switch (p)
            {
                case Page.Lobby: Lobby(root); break;
                case Page.Play: Play(Head("Online", root)); break;
                case Page.Training: TrainingPage(Head("Training", root)); break;
                case Page.Weapons: WeaponsPage(Head("Weapons", root)); break;
                case Page.Soldiers: SoldiersPage(Head("Soldiers", root)); break;
                case Page.Tasks: TasksPage(Head("Tasks", root)); break;
                case Page.Ranking: RankingPage(Head("Ranking", root)); break;
                case Page.Shop: ShopPage(Head("Shop", root)); break;
                case Page.Settings: SettingsPage(Head("Settings", root)); break;
                case Page.Waiting: WaitingPage(root); break;
                case Page.Buttons: ButtonsPage(root); break;
            }
            float at; if (scroll != null && scrolled.TryGetValue(p, out at)) scroll.verticalNormalizedPosition = at;
            if (other) Entrance.On(root);
            toast.SetAsLastSibling(); if (popup != null) popup.SetAsLastSibling();
        }
        void Keep() { if (scroll != null) scrolled[Now] = scroll.verticalNormalizedPosition; scroll = null; }

        public void Refresh()
        {
            if (Now == Page.None || Now == Page.Result || Now == Page.Buttons) return;
            foreach (InputField f in ui.Safe.GetComponentsInChildren<InputField>()) if (f.isFocused) return;      // somebody is typing
            Open(Now);
        }
        public void PoseTab(string t) { int n; if (int.TryParse(t, out n)) { tab[(int)Now] = n; Refresh(); } }
        void Tab(int n) { tab[(int)Now] = n; scrolled.Remove(Now); scroll = null; Open(Now); }
        int TabNow { get { return tab[(int)Now]; } }

        public bool GoBack()
        {
            if (popup != null) { ClosePopup(); return true; }
            if (Now == Page.Waiting) { game.CancelSearch(); Open(Page.Play); return true; }
            if (Now == Page.Buttons) { Controls.KeepPlaces(); Open(Page.Settings); return true; }
            if (Now == Page.Lobby || Now == Page.None) return false;
            game.Show(game.Mine); Open(Page.Lobby); return true;
        }

        public void Tick()
        {
            if (toastLeft > 0 && (toastLeft -= Time.unscaledDeltaTime) <= 0) toast.gameObject.SetActive(false);
            if (Now == Page.Waiting) TickWaiting();
        }

        // ---------------- pieces all pages share ----------------

        RectTransform Head(string title, RectTransform r)
        {
            Image bar = Ui.Image(r, Art.Square, new Color(0.02f, 0.03f, 0.04f, 0.78f), true); bar.rectTransform.anchorMin = new Vector2(0, 1); bar.rectTransform.anchorMax = Vector2.one; bar.rectTransform.offsetMin = new Vector2(-200, -70); bar.rectTransform.offsetMax = new Vector2(200, 60);
            Button b = ui.Button(r, "", Ui.Style.Quiet, () => GoBack()); Ui.Put(b, 14, 9, 66, 52); Image arrow = Ui.At(Ui.Icon(b.transform, "play", Color.white), 0.5f, 0.5f, -2, 0, 28, 28); arrow.transform.localRotation = Quaternion.Euler(0, 0, 180);
            Ui.Put(Ui.Title(r, title.ToUpperInvariant(), 42, Color.white), 98, 8, 420, 56);
            Money(r, 14);
            return Ui.Fill(Ui.Rect("Body", r), 0, 78, 0, 0);
        }

        // Gold, runes and, in the lobby, the settings.
        void Money(RectTransform r, float x)
        {
            if (Now == Page.Lobby) { Button s = ui.Button(r, "", Ui.Style.Quiet, () => Open(Page.Settings), "settings"); Ui.At(s, 1, 1, -x, 14, 62, 50); x += 70; }
            RectTransform g = Ui.At(Ui.Box(r, Glass, Color.clear, false), 1, 1, -x, 14, 148, 50); Ui.Put(Ui.Icon(g, "coins", Ui.Gold), 12, 11, 28, 28); Text t = Ui.Label(g, P.Gold.ToString("N0"), 23, Color.white, TextAnchor.MiddleRight, true); Ui.Fill(t, 42, 2, 14, 2); x += 156;
            if (!Net.SignedIn) return;
            RectTransform q = Ui.At(Ui.Box(r, Glass, Color.clear, true), 1, 1, -x, 14, 120, 50); Ui.Put(Ui.Icon(q, "rune", Ui.Mana), 12, 11, 28, 28); Text u = Ui.Label(q, Net.Account["runes"].Int.ToString("N0"), 23, Color.white, TextAnchor.MiddleRight, true); Ui.Fill(u, 42, 2, 14, 2);
            ui.Press(q.GetComponent<Image>(), () => { tab[(int)Page.Shop] = 4; Open(Page.Shop); });
        }

        RectTransform Scroll(RectTransform parent, float left, float top, float right, float bottom) { RectTransform c = Ui.Scroll(parent, out scroll); Ui.Fill(scroll, left, top, right, bottom); return c; }
        static void Tall(RectTransform content, float h) { content.sizeDelta = new Vector2(0, h); }

        // A flat plate that can be pressed. The orange frame shows the chosen one.
        RectTransform Tile(Transform parent, bool chosen, Action run, float alpha = 0.9f)
        {
            RectTransform t = Ui.Box(parent, chosen ? new Color(0.20f, 0.14f, 0.07f, 0.96f) : new Color(0.10f, 0.13f, 0.165f, alpha), chosen ? Ui.Gold : new Color(1, 1, 1, 0.10f));
            if (run != null) ui.Press(t.GetComponent<Image>(), run);
            return t;
        }

        // Head and shoulders of a soldier.
        static void Face(Transform parent, int man, float x, float y, float w, float h, Color c)
        {
            RectTransform box = Ui.Put(Ui.Rect("Face", parent), x, y, w, h); box.gameObject.AddComponent<RectMask2D>(); float wide = Mathf.Max(w, h) * 2.1f;
            Ui.At(Ui.Image(box, Art.Portrait((Men.Get(man) ?? Men.All[Men.Starter]).Key), c), 0.5f, 1, 0, -wide * 0.06f, wide, wide * 448 / 384);
        }

        static void Line(RectTransform parent, float x, float y, float w, Color c) { Ui.Put(Ui.Image(parent, Art.Square, c), x, y, w, 2); }
        static string Num(double n) { return n.ToString("N0"); }
        static Color RarityColor(Cosmetic c) { return Look.Rgb(Cosmetics.RarityColor[(int)c.Rarity]); }

        // The three colours of a skin.
        static void Swatch(Transform parent, Cosmetic c, float x, float y, float w, float h)
        {
            RectTransform r = Ui.Put(Ui.Rect("Swatch", parent), x, y, w, h);
            if (c.Style == 0) { Ui.Fill(Ui.Image(r, Art.PanelSprite, new Color(0.32f, 0.36f, 0.40f))); return; }
            uint[] k = { c.A, c.B, c.C }; for (int i = 0; i < 3; i++) Ui.Put(Ui.Image(r, Art.Slant, Look.Rgb(k[i])), i * w * 0.31f, 0, w * 0.40f, h);
        }

        // ---------------- popups ----------------

        RectTransform Popup(float w, float h, string title = null)
        {
            ClosePopup();
            popup = Ui.Rect("Popup", ui.Safe); Image d = Ui.Image(popup, Art.Square, new Color(0, 0, 0, 0.66f), true); Ui.Fill(d, -200, -100, -200, -100);
            RectTransform c = Ui.At(Ui.Box(popup, new Color(0.075f, 0.095f, 0.12f, 0.985f), new Color(1, 0.62f, 0.18f, 0.55f)), 0.5f, 0.5f, 0, 0, w, h);
            if (title != null) Ui.At(Ui.Title(c, title.ToUpperInvariant(), 38, Ui.Gold, TextAnchor.MiddleCenter), 0.5f, 1, 0, 16, w - 40, 50);
            Entrance.On(popup); toast.SetAsLastSibling();
            return c;
        }
        public void ClosePopup() { if (popup == null) return; popup.gameObject.SetActive(false); UnityEngine.Object.Destroy(popup.gameObject); popup = null; }

        public void Toast(string s) { if (string.IsNullOrEmpty(s)) return; toastText.text = Words.T(s); toast.gameObject.SetActive(true); toast.SetAsLastSibling(); toastLeft = 2.6f; }

        public void Tell(string title, string text)
        {
            RectTransform c = Popup(640, 330, title);
            Ui.At(Ui.Label(c, text, 22, Ui.Text, TextAnchor.MiddleCenter), 0.5f, 1, 0, 72, 560, 160);
            Ui.At(ui.Button(c, "OK", Ui.Style.Primary, ClosePopup), 0.5f, 0, 0, -26, 220, 60);
        }
        public void Ask(string title, string text, string yes, Action run)
        {
            RectTransform c = Popup(640, 330, title);
            Ui.At(Ui.Label(c, text, 22, Ui.Text, TextAnchor.MiddleCenter), 0.5f, 1, 0, 72, 560, 150);
            Ui.At(ui.Button(c, "Cancel", Ui.Style.Quiet, ClosePopup), 0, 0, 40, -26, 260, 62); Ui.At(ui.Button(c, yes, Ui.Style.Primary, () => { ClosePopup(); run(); }), 1, 0, -40, -26, 260, 62);
        }

        public void NoServer()
        {
            if (Net.Configured && Net.Busy) { Toast("Connecting..."); return; }
            RectTransform c = Popup(700, 380, Net.Configured ? "Not connected" : "No server yet");
            Ui.At(Ui.Label(c, Net.Configured ? (Net.Problem != "" ? Net.Problem : "The server cannot be reached right now.") : "Online matches run on the game server. Enter its address in the settings, or train until it is there.", 22, Ui.Text, TextAnchor.MiddleCenter), 0.5f, 1, 0, 76, 600, 170);
            Ui.At(ui.Button(c, "Training", Ui.Style.Quiet, () => { ClosePopup(); Open(Page.Training); }, "target"), 0, 0, 40, -28, 300, 64);
            if (Net.Configured) Ui.At(ui.Button(c, "Try again", Ui.Style.Primary, () => { ClosePopup(); Net.Connect(); Toast("Connecting..."); }, "online"), 1, 0, -40, -28, 300, 64);
            else Ui.At(ui.Button(c, "Settings", Ui.Style.Primary, () => { ClosePopup(); tab[(int)Page.Settings] = 3; Open(Page.Settings); }, "settings"), 1, 0, -40, -28, 300, 64);
        }

        // The first start, and whenever the server does not know a name yet.
        public void AskName(Action then = null)
        {
            RectTransform c = Popup(660, 360, "Your name");
            Ui.At(Ui.Label(c, "Everybody you play with sees it. 3 to 16 letters or numbers.", 20, Ui.Dim, TextAnchor.MiddleCenter), 0.5f, 1, 0, 74, 580, 30);
            InputField f = Ui.At(ui.Field(c, "Name", false, 16), 0.5f, 1, 0, 118, 520, 62); f.text = PlayerPrefs.GetString("name", ""); Text wrong = Ui.At(Ui.Label(c, "", 18, Ui.Bad, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 186, 580, 28);
            Button ok = ui.Button(c, "OK", Ui.Style.Primary, () =>
            {
                string n = f.text.Trim(); if (n.Length < 3) { wrong.text = "At least 3 letters."; return; }
                Net.Rename(n, e => { if (e != "") { if (wrong != null) wrong.text = e; return; } P.Started = true; game.Save(); ClosePopup(); if (Now == Page.Lobby) Open(Page.Lobby); if (then != null) then(); });
            }, "check", 24); Ui.At(ok, 0.5f, 0, 0, -28, 300, 68);
        }

        // ---------------- lobby ----------------

        ModeDef Chosen { get { return Modes.Get(PlayerPrefs.GetInt("mode", 2)) ?? Modes.All[2]; } }

        void Lobby(RectTransform r)
        {
            Image l = Ui.Image(r, Art.FadeX, new Color(0, 0, 0, 0.72f)); l.rectTransform.anchorMin = Vector2.zero; l.rectTransform.anchorMax = new Vector2(0.36f, 1); l.rectTransform.offsetMin = new Vector2(-200, -60); l.rectTransform.offsetMax = new Vector2(0, 60); l.transform.localScale = new Vector3(-1, 1, 1);
            Image q = Ui.Image(r, Art.FadeX, new Color(0, 0, 0, 0.72f)); q.rectTransform.anchorMin = new Vector2(0.62f, 0); q.rectTransform.anchorMax = Vector2.one; q.rectTransform.offsetMin = new Vector2(0, -60); q.rectTransform.offsetMax = new Vector2(200, 60);
            Image drag = Ui.Image(r, null, new Color(0, 0, 0, 0.001f), true); drag.gameObject.AddComponent<Spin>().Turn = x => game.Turn(-x * 0.35f);

            // who I am
            RectTransform me = Ui.Put(Ui.Box(r, Glass, Color.clear), 18, 14, 344, 92); ui.Press(me.GetComponent<Image>(), () => { tab[(int)Page.Settings] = 3; Open(Page.Settings); });
            Face(me, P.Man, 8, 8, 66, 76, Color.white);
            Ui.Put(Ui.Title(me, game.PlayerName, 30, Color.white), 88, 6, 200, 36); Ui.Put(Ui.Label(me, Cosmetics.Get(P.Title).Name, 17, Ui.Gold), 88, 38, 200, 22);
            Text lv = Ui.Put(Ui.Title(me, P.Level.ToString(), 40, Color.white, TextAnchor.MiddleRight), 270, 8, 60, 44); lv.name = "Level"; Ui.Put(Ui.Label(me, "LEVEL", 13, Ui.Dim, TextAnchor.MiddleRight, true), 250, 46, 80, 16);
            Ui.Meter xp = Ui.Bar(me, Ui.Gold); Ui.Put(xp.Root, 86, 66, 246, 14); xp.Set(P.Level >= Profile.MaxLevel ? 1 : P.Xp / (float)P.XpForNext, true);

            string[] names = { "Training", "Weapons", "Soldiers", "Tasks", "Ranking", "Shop" }, icons = { "target", "rifle", "helmet", "tasks", "podium", "shop" }; Page[] to = { Page.Training, Page.Weapons, Page.Soldiers, Page.Tasks, Page.Ranking, Page.Shop };
            float step = Mathf.Min(82, (H - 140) / 6);
            for (int i = 0; i < 6; i++)
            {
                int n = i; RectTransform t = Ui.Put(Tile(r, false, () => Open(to[n])), 18, 122 + i * step, 262, step - 9);
                Ui.Put(Ui.Image(t, Art.Square, Ui.Gold), 0, 10, 4, step - 29); Ui.At(Ui.Icon(t, icons[i], Color.white), 0, 0.5f, 22, 0, 40, 40); Ui.At(Ui.Title(t, names[i].ToUpperInvariant(), 32, Color.white), 0, 0.5f, 78, 0, 170, 44);
                int ready = to[i] == Page.Tasks ? P.ReadyCount : 0; if (ready > 0) { Image d = Ui.At(Ui.Image(t, Art.Disc, Ui.Bad), 1, 0.5f, -14, 0, 32, 32); Text c = Ui.Label(d.transform, ready.ToString(), 19, Color.white, TextAnchor.MiddleCenter, true); Ui.Fill(c); }
            }
            Money(r, 18);

            // event of today
            EventDef e = Events.On(Utc); RectTransform ev = Ui.At(Tile(r, false, () => Open(Page.Ranking)), 1, 1, -18, 80, 372, 96);
            Ui.Put(Ui.Icon(ev, e.Icon, Ui.Gold), 14, 20, 54, 54); Ui.Put(Ui.Label(ev, "EVENT TODAY", 15, Ui.Gold, TextAnchor.MiddleLeft, true), 84, 8, 180, 18); Ui.Put(Ui.Title(ev, e.Name, 28, Color.white), 84, 24, 276, 34);
            Ui.Put(Ui.Label(ev, e.Text, 16, Ui.Dim, TextAnchor.UpperLeft), 84, 56, 280, 40); Ui.At(Ui.Label(ev, Ui.Left(Events.Ends(Utc) - Utc), 15, Ui.Text, TextAnchor.MiddleRight, true), 1, 1, -14, 8, 110, 18);

            // my place today
            if (Net.SignedIn && !Net.Today.Empty)
            {
                RectTransform pl = Ui.At(Tile(r, false, () => Open(Page.Ranking)), 1, 1, -18, 184, 372, 54); int place = Net.Today["me"]["place"].Int;
                Ui.Put(Ui.Icon(pl, "podium", Color.white), 14, 11, 32, 32); Ui.Put(Ui.Label(pl, place > 0 ? "Today: place " + place : "Play a match to enter today's ranking", 19, Ui.Text, TextAnchor.MiddleLeft, true), 60, 8, 220, 38); if (place > 0) Ui.At(Ui.Label(pl, Num(Net.Today["me"]["points"].Num) + " pts", 19, Ui.Gold, TextAnchor.MiddleRight, true), 1, 1, -14, 8, 100, 38);
            }

            // mode and the big button
            ModeDef m = Chosen; RectTransform mode = Ui.At(Tile(r, false, () => Open(Page.Play)), 1, 0, -18, -132, 372, 110);
            MapPicture(mode, m); Ui.Put(Ui.Icon(mode, m.Icon, Color.white), 16, 28, 54, 54); Ui.Put(Ui.Title(mode, m.Short, 34, Ui.Gold), 86, 12, 120, 40); Ui.Put(Ui.Title(mode, m.Name, 28, Color.white), 86, 48, 260, 36); Ui.Put(Ui.Label(mode, "Tap to change", 15, Ui.Dim), 86, 82, 200, 20);
            Button play = ui.Button(r, "PLAY", Ui.Style.Primary, () => game.StartServer(m.Key, ""), null, 54); Ui.At(play, 1, 0, -18, -18, 372, 104); Text pt = play.GetComponentInChildren<Text>(); pt.font = Ui.Heading; pt.resizeTextMaxSize = 64; pt.fontSize = 64;
            if (!P.Started && View.Fixed.x == 0 && popup == null) AskName();
        }

        // A real picture of the first map of a mode, darkened.
        static void MapPicture(RectTransform t, ModeDef m, float dark = 0.45f)
        {
            Sprite s = Art.Map(m.Maps[0]); if (s == null) return;
            RectTransform box = Ui.Fill(Ui.Rect("Map", t), 2, 2, 2, 2); box.gameObject.AddComponent<RectMask2D>(); Image i = Ui.Image(box, s, new Color(1 - dark, 1 - dark, 1 - dark, 1)); Rect r = t.rect; float w = Mathf.Max(r.width, r.height * 16 / 9f); Ui.At(i, 0.5f, 0.5f, 0, 0, w, w * 9 / 16f);
        }

        // ---------------- during a fight ----------------

        public void Pause(string text, Action leave)
        {
            RectTransform c = Popup(720, 520, "Pause"); Ui.At(Ui.Label(c, text, 19, Ui.Dim, TextAnchor.MiddleCenter), 0.5f, 1, 0, 64, 640, 28);
            Slide(c, 108, "Turning speed", Settings.CameraSpeed, 0.3f, 2.5f, v => Settings.CameraSpeed = v, 660); Slide(c, 160, "Turning speed while aiming", Settings.AimSpeed, 0.2f, 1.5f, v => Settings.AimSpeed = v, 660); Slide(c, 212, "Button size", Settings.ButtonSize, 0.75f, 1.3f, v => Settings.ButtonSize = v, 660); Slide(c, 264, "Sound", Settings.Sound, 0, 1, v => Settings.Sound = v, 660);
            Switch(c, 322, "Shoot by itself when an enemy is under the crosshair", Settings.AutoFire, v => { Settings.AutoFire = v; Pause(text, leave); }, 660);
            Ui.At(ui.Button(c, "Leave", Ui.Style.Danger, () => { ClosePopup(); leave(); }, "exit"), 0, 0, 30, -28, 260, 68); Ui.At(ui.Button(c, "Continue", Ui.Style.Primary, ClosePopup, "play"), 1, 0, -30, -28, 260, 68);
        }

        public void Board(MatchInfo info, List<GameMain.BoardRow> rows, int team)
        {
            RectTransform c = Popup(Mathf.Min(W - 60, 1180), 620, info.Mode.Name + "  " + info.Mode.Short);
            Rows(Ui.Fill(Ui.Rect("Rows", c), 24, 76, 24, 24), rows, info.Mode.TwoSides, team, ((RectTransform)c).sizeDelta.x - 48);
            ui.Press(popup.GetChild(0).GetComponent<Image>(), ClosePopup); Button x = ui.Button(c, "", Ui.Style.Quiet, ClosePopup, "cross"); Ui.At(x, 1, 1, -12, 12, 56, 50);
        }

        void Rows(RectTransform r, List<GameMain.BoardRow> rows, bool sides, int team, float w)
        {
            for (int s = 0; s < (sides ? 2 : 1); s++)
            {
                int t = s == 0 ? team : 1 - team; float cw = sides ? w / 2 - 8 : w; RectTransform box = Ui.Put(Ui.Rect("Team", r), s * (w / 2 + 8), 0, cw, 520); Color tone = MapView.Side(sides ? t : 0, sides ? team : 0);
                Ui.Put(Ui.Image(box, Art.PanelSprite, new Color(tone.r * 0.5f, tone.g * 0.5f, tone.b * 0.5f, 0.9f)), 0, 0, cw, 38); Ui.Put(Ui.Title(box, sides ? s == 0 ? "YOUR TEAM" : "ENEMIES" : "PLAYERS", 24, Color.white), 14, 0, 240, 38);
                string[] head = { "K", "D", "A", "PTS" }; for (int i = 0; i < 4; i++) Ui.Put(Ui.Label(box, head[i], 17, Color.white, TextAnchor.MiddleRight, true), cw - 236 + i * 54 + (i == 3 ? 8 : 0), 0, 50, 38);
                int n = 0; float h = rows.Count > 14 ? 40 : 46;
                foreach (GameMain.BoardRow b in rows)
                {
                    if (sides && b.Team != t || b.Gone && b.Points == 0) continue; if (n > 10) break;
                    float y = 44 + n * h; Image back = Ui.Put(Ui.Image(box, Art.PanelSprite, b.Me ? new Color(0.36f, 0.22f, 0.06f, 0.95f) : new Color(0.11f, 0.14f, 0.18f, n % 2 == 0 ? 0.9f : 0.7f)), 0, y, cw, h - 4);
                    Color c = b.Gone ? Ui.Dim : Color.white; Ui.Put(Ui.Title(back.transform, (++n).ToString(), 22, Ui.Dim, TextAnchor.MiddleCenter), 4, 0, 34, h - 4);
                    Face(back.transform, b.Man, 42, 2, 34, h - 8, c);
                    Ui.Put(Ui.Label(back.transform, b.Name, 20, c, TextAnchor.MiddleLeft, true), 86, 0, cw - 330, h - 4);
                    int[] v = { b.Kills, b.Deaths, b.Assists, b.Points }; for (int i = 0; i < 4; i++) Ui.Put(Ui.Label(back.transform, v[i].ToString(), 20, i == 3 ? Ui.Gold : c, TextAnchor.MiddleRight, true), cw - 236 + i * 54 + (i == 3 ? 4 : 0), 0, i == 3 ? 54 : 50, h - 4);
                }
            }
        }

        // ---------------- small controls ----------------

        void Slide(RectTransform c, float y, string text, float v, float min, float max, Action<float> set, float w)
        {
            Ui.Put(Ui.Label(c, text, 20, Ui.Text), 30, y, w * 0.45f, 44); ui.Slider(Ui.Put(Ui.Rect("Slide", c), 30 + w * 0.47f, y, w * 0.53f, 44), v, min, max, set);
        }
        void Switch(RectTransform c, float y, string text, bool on, Action<bool> set, float w)
        {
            Ui.Put(Ui.Label(c, text, 20, Ui.Text), 30, y, w - 130, 46);
            Ui.Put(ui.Button(c, on ? "On" : "Off", on ? Ui.Style.Primary : Ui.Style.Quiet, () => { set(!on); PlayerPrefs.Save(); }, null, 19), 30 + w - 116, y, 116, 46);
        }
    }

    // Turns the soldier in the lobby with the finger.
    public class Spin : MonoBehaviour, IDragHandler
    {
        public Action<float> Turn = delegate { };
        public void OnDrag(PointerEventData e) { Turn(e.delta.x); }
    }

    // A button that can be pushed around.
    public class Mover : MonoBehaviour, IDragHandler, IPointerDownHandler
    {
        public Action Taken = delegate { }; public Action<Vector2> Moved = delegate { };
        public void OnPointerDown(PointerEventData e) { Taken(); }
        public void OnDrag(PointerEventData e) { Moved(e.delta); }
    }
}
