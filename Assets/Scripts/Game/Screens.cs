using System;
using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RuneTrap
{
    public enum Page { Create, Lobby, World, Arena, Hero, Rankings, Shop, Season, Quests, Settings, Account, Waiting, None }

    // All screens outside the fight. A screen is built when it opens and built again when something changes.
    public partial class Screens
    {
        readonly GameMain game;
        readonly Ui ui;
        readonly RectTransform page, top;
        Text toast;
        float toastLeft;
        public Page Now { get; private set; }

        Profile P { get { return game.Profile; } }
        Online Net { get { return game.Online; } }

        public Screens(GameMain game, Ui ui)
        {
            this.game = game;
            this.ui = ui;
            page = Ui.Rect("Page", ui.Full);
            top = Ui.Rect("Top", ui.Safe);
            Now = Page.None;
        }

        // ---------------- moving between screens ----------------

        RectTransform body;         // the safe area of the current page
        public void Open(Page p)
        {
            bool changed = p != Now;
            float keep = !changed && list != null ? list.verticalNormalizedPosition : 1;
            list = null;
            Now = p;
            Ui.Empty(page);
            body = null;
            if (p == Page.None) return;
            RectTransform all = Ui.Rect(p.ToString(), page);
            body = Ui.Rect("Body", all);
            body.anchorMin = ui.Safe.anchorMin; body.anchorMax = ui.Safe.anchorMax;
            switch (p)
            {
                case Page.Create: Create(all); break;
                case Page.Lobby: Lobby(all); break;
                case Page.World: World(all); break;
                case Page.Arena: ArenaPage(all); break;
                case Page.Hero: HeroPage(all); break;
                case Page.Rankings: RankPage(all); break;
                case Page.Shop: ShopPage(all); break;
                case Page.Season: SeasonPage(all); break;
                case Page.Quests: QuestPage(all); break;
                case Page.Settings: SettingsPage(all); break;
                case Page.Account: AccountPage(all); break;
                case Page.Waiting: WaitingPage(all); break;
            }
            if (changed) Entrance.On(body);
            else if (list != null) { Canvas.ForceUpdateCanvases(); list.verticalNormalizedPosition = keep; }
        }

        public void Refresh() { if (Now != Page.None && !Typing) Open(Now); }
        bool Typing { get { foreach (InputField f in page.GetComponentsInChildren<InputField>()) if (f.isFocused || f.text != "") return true; return false; } }

        public bool GoBack()
        {
            if (top.childCount > 0 && popup != null) { ClosePopup(); return true; }
            if (Now == Page.Lobby || Now == Page.Create || Now == Page.None) return false;
            if (Now == Page.Waiting) game.CancelSearch();
            Open(Now == Page.Waiting ? Page.Arena : Page.Lobby);
            return true;
        }

        static void Shade(RectTransform all, float a) { Ui.Fill(Ui.Image(all, null, new Color(Ui.Back.r, Ui.Back.g, Ui.Back.b, a), a > 0.5f)).transform.SetAsFirstSibling(); }

        // Title, money and the way back. Every page except the lobby starts with this.
        void Header(string title)
        {
            Ui.At(ui.Button(body, "", Ui.Style.Quiet, () => GoBack(), "back"), 0, 1, 16, 12, 56, 50);
            Ui.At(Ui.Title(body, title, 32, Ui.Gold), 0, 1, 88, 14, 560, 46);
            Money();
        }

        void Money()
        {
            float x = -16;
            Action<string, Color, string, Action> coin = (icon, c, amount, go) =>
            {
                RectTransform b = Ui.At(Ui.Box(body, new Color(0.05f, 0.08f, 0.14f, 0.85f), Color.clear), 1, 1, x, 14, 122, 42);
                Ui.At(Ui.Icon(b, icon, c), 0, 0.5f, 10, 0, 26, 26);
                Ui.Fill(Ui.Label(b, amount, 20, Ui.Text, TextAnchor.MiddleRight, true), 38, 0, 14, 2);
                if (go != null) ui.Press(b.GetComponent<Image>(), go);
                x -= 130;
            };
            if (Net.SignedIn) coin("runes", new Color(0.6f, 0.75f, 1f), Net.Shop["runes"].Int.ToString(), () => { shopTab = 3; Open(Page.Shop); });
            coin("gold", Ui.Gold, P.Gold.ToString(), null);
            if (Now == Page.Hero || Now == Page.Shop) { coin("iron", new Color(0.75f, 0.8f, 0.88f), P.Iron.ToString(), null); coin("dust", new Color(0.7f, 0.55f, 1f), P.Dust.ToString(), null); }
        }

        void Navigation()
        {
            string[] names = { "World", "Arena", "Hero", "Rankings", "Shop" }, icons = { "world", "arena", "hero", "rank", "shop" };
            Page[] pages = { Page.World, Page.Arena, Page.Hero, Page.Rankings, Page.Shop };
            RectTransform bar = Ui.At(Ui.Rect("Navigation", body), 0.5f, 0, 0, -12, 900, 74);
            for (int i = 0; i < 5; i++)
            {
                Page p = pages[i];
                Button b = ui.Button(bar, names[i], Ui.Style.Quiet, () => Open(p), icons[i], 21);
                Ui.Put(b, i * 182, 0, 172, 74);
                if (p == Page.Hero && CanImprove) Dot(b.transform);
            }
        }

        bool CanImprove
        {
            get
            {
                if (P.Hero.Level >= Classes.PassiveLevel && P.Loadout.Passive < 0 || P.Hero.Level >= Classes.TalentLevel && P.Talent1 == 0 || P.Hero.Level >= Classes.Talent2Level && P.Talent2 == 0 || P.Hero.Level >= Classes.FocusLevel && P.Focus == 0) return true;
                foreach (Item i in P.Bag) { Item? w = P.WornIn(i.Info.Slot); if (Items.Fits(i.Info, P.Class, P.Hero.Level) && (!w.HasValue || i.Score > w.Value.Score)) return true; }
                return false;
            }
        }

        static void Dot(Transform t) { Ui.At(Ui.Image(t, Art.Disc, Ui.Bad), 1, 1, -6, 6, 16, 16); }

        // ---------------- popups, toasts, dialogue ----------------

        RectTransform popup;
        public void ClosePopup() { if (popup != null) { UnityEngine.Object.Destroy(popup.gameObject); popup = null; } }
        public bool HasPopup { get { return popup != null; } }

        RectTransform Popup(float w, float h)
        {
            ClosePopup();
            popup = Ui.Rect("Popup", top);
            Ui.Fill(Ui.Image(popup, null, new Color(0.02f, 0.03f, 0.06f, 0.72f), true), -300, -300, -300, -300);
            RectTransform card = Ui.At(Ui.Card(popup), 0.5f, 0.5f, 0, 0, w, h);
            Entrance.On(card);
            return card;
        }

        public void Ask(string title, string text, string yes, Action run, bool danger = false)
        {
            RectTransform c = Popup(560, 290);
            Ui.Put(Ui.Title(c, title, 28, Ui.Gold, TextAnchor.MiddleCenter), 20, 20, 520, 42);
            Ui.Put(Ui.Label(c, text, 21, Ui.Text, TextAnchor.MiddleCenter), 36, 70, 488, 120);
            Ui.At(ui.Button(c, "Cancel", Ui.Style.Quiet, ClosePopup), 0, 0, 30, -26, 235, 62);
            Ui.At(ui.Button(c, yes, danger ? Ui.Style.Danger : Ui.Style.Primary, () => { ClosePopup(); run(); }), 1, 0, -30, -26, 235, 62);
        }

        public void Tell(string title, string text)
        {
            RectTransform c = Popup(560, 270);
            Ui.Put(Ui.Title(c, title, 28, Ui.Gold, TextAnchor.MiddleCenter), 20, 20, 520, 42);
            Ui.Put(Ui.Label(c, text, 21, Ui.Text, TextAnchor.MiddleCenter), 36, 70, 488, 100);
            Ui.At(ui.Button(c, "Close", Ui.Style.Primary, ClosePopup), 0.5f, 0, 0, -26, 235, 62);
        }

        public void Toast(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (toast != null) UnityEngine.Object.Destroy(toast.transform.parent.gameObject);
            RectTransform b = Ui.At(Ui.Box(ui.Safe, new Color(0.05f, 0.08f, 0.14f, 0.95f), new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, 0.6f), false), 0.5f, 1, 0, 76, 620, 54);
            toast = Ui.Fill(Ui.Label(b, text, 20, Ui.Text, TextAnchor.MiddleCenter, true), 14, 0, 14, 2);
            toastLeft = 2.8f;
        }

        public void Tick()
        {
            if (toast != null && (toastLeft -= Time.unscaledDeltaTime) <= 0) { UnityEngine.Object.Destroy(toast.transform.parent.gameObject); toast = null; }
            TickMap();
            TickWaiting();
            TickResult();
        }

        // One line after another. A tap goes on, Skip ends it.
        public void Talk(Line[] lines, Action then)
        {
            int at = 0;
            Action next = null, end = () => { ClosePopup(); if (then != null) then(); };
            next = () =>
            {
                if (at >= lines.Length) { end(); return; }
                Line l = lines[at++];
                ClosePopup();
                popup = Ui.Rect("Talk", top);
                Image back = Ui.Fill(Ui.Image(popup, null, new Color(0.02f, 0.03f, 0.06f, l.Who == "" ? 0.88f : 0.5f), true), -300, -300, -300, -300);
                Button b = back.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => next());
                if (l.Who == "") Ui.At(Ui.Label(popup, l.Text, 30, Ui.Text, TextAnchor.MiddleCenter), 0.5f, 0.5f, 0, 0, 860, 300);
                else
                {
                    RectTransform c = Ui.At(Ui.Card(popup), 0.5f, 0, 0, -26, 1020, 170);
                    c.GetComponent<Image>().raycastTarget = false;
                    RectTransform face = Ui.Put(Ui.Spell(c, Face(l.Who), FaceColor(l.Who)), 24, 26, 118, 118);
                    face.name = "Portrait";
                    Ui.Put(Ui.Title(c, l.Who, 24, Ui.Gold), 168, 18, 700, 34);
                    Ui.Put(Ui.Label(c, l.Text, 24, Ui.Text, TextAnchor.UpperLeft), 168, 56, 820, 100);
                }
                Ui.At(ui.Button(popup, "Skip", Ui.Style.Quiet, end, null, 19), 1, 1, -16, 16, 130, 48);
                Ui.At(Ui.Icon(popup, "next", Ui.Gold), 1, 0, -30, -30, 26, 26);
            };
            next();
        }

        static string Face(string who) { return who == "Mara" ? "bell" : who.StartsWith("Commander") ? "flag" : who.StartsWith("Osk") ? "gold" : who.StartsWith("Brenna") ? "iron" : who.StartsWith("Tam") ? "Hunter's Mark" : who.StartsWith("The Hollow") ? "crown" : "hero"; }
        static Color FaceColor(string who) { return who == "Mara" ? Effects.Life : who.StartsWith("Commander") ? Effects.Friendly : who.StartsWith("Osk") ? Ui.Gold : who.StartsWith("Brenna") ? Effects.Fire : who.StartsWith("Tam") ? Effects.Leaf : who.StartsWith("The Hollow") ? Effects.Void : Ui.Dim; }

        // ---------------- choosing the hero ----------------

        ClassId preview;
        int previewSpell;
        void Create(RectTransform all)
        {
            Ui.At(Ui.Title(body, "Choose your vocation", 34, Ui.Gold), 0, 1, 24, 16, 560, 46);
            Ui.At(Ui.Label(body, "Your hero keeps this vocation for good.", 19, Ui.Dim), 0, 1, 26, 60, 460, 26);
            for (int i = 0; i < 4; i++)
            {
                ClassInfo k = Classes.All[i];
                int n = i;
                Button b = ui.Button(body, k.Name, preview == k.Id ? Ui.Style.Primary : Ui.Style.Quiet, () => { preview = (ClassId)n; previewSpell = 0; game.ShowHero(preview); Open(Page.Create); }, k.Name, 22);
                Ui.At(b, 0, 0, 24, -24 - (3 - i) * 70, 218, 62);
                int level = P.Heroes[i].Level;
                if (level > 1) Ui.At(Ui.Label(b.transform, "Level " + level, 14, preview == k.Id ? Ui.Ink : Ui.Gold, TextAnchor.LowerRight, true), 1, 0, -12, -5, 90, 18);
            }

            ClassInfo c = Classes.Get(preview);
            RectTransform card = Ui.At(Ui.Card(body), 1, 0.5f, -18, 0, 530, 684);
            Ui.Put(Ui.Title(card, c.Name, 34, Ui.Text), 26, 16, 340, 46);
            Ui.Put(Ui.Label(card, c.Difficulty, 18, c.Difficulty == "Hard" ? Ui.Bad : c.Difficulty == "Easy" ? Ui.Good : Ui.Gold, TextAnchor.MiddleRight, true), 380, 22, 124, 30);
            Ui.Put(Ui.Label(card, c.Role, 20, Ui.Dim), 26, 58, 470, 26);
            string[] stats = { "Damage", "Defence", "Mobility", "Control", "Healing" };
            for (int i = 0; i < 5; i++)
            {
                Ui.Put(Ui.Label(card, stats[i], 18, Ui.Dim), 26, 94 + i * 27, 100, 24);
                for (int k = 0; k < 5; k++) Ui.Put(Ui.Image(card, Art.BarSprite, k < c.Rating[i] ? Ui.Gold : new Color(0.06f, 0.09f, 0.15f)), 126 + k * 28, 101 + i * 27, 24, 11);
            }
            for (int i = 0; i < 2; i++)
            {
                Ui.Put(Ui.Icon(card, "check", Ui.Good), 288, 100 + i * 28, 18, 18); Ui.Put(Ui.Label(card, c.Strengths[i], 18, Ui.Text), 314, 96 + i * 28, 206, 26);
                Ui.Put(Ui.Icon(card, "cross", Ui.Bad), 288, 162 + i * 28, 18, 18); Ui.Put(Ui.Label(card, c.Weaknesses[i], 18, Ui.Text), 314, 158 + i * 28, 206, 26);
            }
            for (int i = 0; i < 7; i++)
            {
                Ability a = i < 6 ? c.Abilities[i] : c.Ultimate;
                int n = i;
                RectTransform s = Ui.Put(Ui.Spell(card, a.Name, i == 6 ? Ui.Gold : Effects.ColorOf(a.Effect)), 26 + i * 69, 244, 62, 62);
                if (previewSpell == i) { Image ring = Ui.Image(s, Art.Hoop, Color.white); Ui.Fill(ring, -4, -4, -4, -4); }
                ui.Press(s.GetChild(0).GetComponent<Image>(), () => { previewSpell = n; game.Demonstrate(a); Open(Page.Create); });
            }
            Ability shown = previewSpell < 6 ? c.Abilities[previewSpell] : c.Ultimate;
            RectTransform text = Ui.Put(Ui.Inner(card), 26, 318, 478, 134);
            Ui.Put(Ui.Label(text, shown.Name + (previewSpell == 6 ? "  (ultimate)" : ""), 23, Ui.Gold, TextAnchor.MiddleLeft, true), 16, 8, 330, 30);
            Ui.Put(Ui.Label(text, shown.Unlock > 1 ? "Level " + shown.Unlock : "From the start", 17, Ui.Dim, TextAnchor.MiddleRight), 300, 10, 162, 26);
            Ui.Put(Ui.Label(text, shown.Text, 20, Ui.Text, TextAnchor.UpperLeft), 16, 42, 446, 60);
            Ui.Put(Ui.Label(text, Facts(shown), 17, Ui.Dim), 16, 102, 446, 24);

            InputField name = Ui.Put(ui.Field(card, "Hero name", false, 16), 26, 466, 478, 54);
            name.text = PlayerPrefs.GetString("name", "");
            name.onEndEdit.AddListener(v => PlayerPrefs.SetString("name", Clean(v)));
            Ui.Put(ui.Button(card, "Try it", Ui.Style.Normal, () => game.StartPractice(preview), "arena"), 26, 534, 170, 66);
            Ui.Put(ui.Button(card, "Choose " + c.Name, Ui.Style.Primary, () =>
            {
                string v = Clean(name.text);
                if (v.Length < 3) { Toast("Give your hero a name with at least 3 letters."); return; }
                PlayerPrefs.SetString("name", v);
                Ask("Choose " + c.Name + "?", "This hero stays a " + c.Name + " for good. " + (OldProgress ? "Progress of your other classes is kept in the save, but not used." : "You can try every vocation before you decide."), "Confirm", () => game.ChooseHero(preview));
            }), 208, 534, 296, 66);
            Ui.Put(Ui.Label(card, Net.Configured && !Net.SignedIn ? "Played before? Sign in to load your hero." : "", 17, Ui.Dim), 28, 616, 340, 44);
            if (Net.Configured) Ui.Put(ui.Button(card, "Sign in", Ui.Style.Quiet, () => Open(Page.Account), null, 19), 374, 614, 130, 48);
        }

        bool OldProgress { get { int n = 0; foreach (Progress p in P.Heroes) if (p.Level > 1 || p.Xp > 0) n++; return n > 1; } }
        static string Clean(string s) { var b = new System.Text.StringBuilder(); foreach (char ch in (s ?? "").Trim()) if (char.IsLetterOrDigit(ch) || ch == ' ' || ch == '_' || ch == '-') b.Append(ch); return b.Length > 16 ? b.ToString(0, 16) : b.ToString(); }

        static string Facts(Ability a)
        {
            string s = a.Mana > 0 ? "Mana " + a.Mana.ToString("0") + "    " : "";
            s += "Cooldown " + a.Cooldown.ToString("0.#") + "s";
            if (a.Range > 0) s += "    Range " + a.Range.ToString("0.#");
            if (a.Hurts) s += "    " + a.School;
            return s;
        }

        // ---------------- lobby ----------------

        void Lobby(RectTransform all)
        {
            Image low = Ui.Image(all, Art.Fade, new Color(Ui.Back.r, Ui.Back.g, Ui.Back.b, 0.85f));
            low.rectTransform.anchorMin = Vector2.zero; low.rectTransform.anchorMax = new Vector2(1, 0.3f); low.rectTransform.offsetMin = low.rectTransform.offsetMax = Vector2.zero;
            low.transform.localScale = new Vector3(1, -1, 1);
            low.transform.SetAsFirstSibling();

            ClassInfo c = Classes.Get(P.Class);
            Progress h = P.Hero;
            RectTransform me = Ui.At(Ui.Box(body, new Color(0.06f, 0.09f, 0.15f, 0.82f), Color.clear), 0, 1, 14, 12, 372, 88);
            Cosmetic frame = Cosmetics.Get(P.Wears[(int)CosmeticKind.Frame]);
            RectTransform face = Ui.Put(Ui.Spell(me, c.Name, Effects.ColorOf(c.Abilities[0].Effect)), 10, 10, 68, 68);
            Ui.Fill(Ui.Image(face, Art.Hoop, Look.Rgb(frame.Tint)), -4, -4, -4, -4);
            Ui.Put(Ui.Label(me, game.HeroName, 23, Ui.Text, TextAnchor.MiddleLeft, true), 92, 8, 270, 28);
            Cosmetic title = Cosmetics.Get(P.Wears[(int)CosmeticKind.Title]);
            Ui.Put(Ui.Label(me, title.Name + "  -  " + c.Name + " " + h.Level, 17, Look.Rgb(title.Tint)), 92, 35, 270, 22);
            Ui.Meter xp = Ui.Bar(me, Ui.Gold); Ui.Put(xp.Root, 90, 62, 266, 13); xp.Set(h.Level >= Progress.MaxLevel ? 1 : h.Xp / (float)h.XpForNext, true);
            ui.Press(me.GetComponent<Image>(), () => Open(Page.Account));

            // Right: money, settings, and what is new today.
            Money();
            Ui.At(ui.Button(body, "", Ui.Style.Quiet, () => Open(Page.Settings), "gear"), 1, 1, -16, 66, 56, 52);
            Button bell = Ui.At(ui.Button(body, "", Ui.Style.Quiet, () => Open(Page.Quests), "gift"), 1, 1, -80, 66, 56, 52);
            if (Waiting > 0) Dot(bell.transform);

            int next = P.Next;
            Mission m = Missions.All[next];
            RectTransform go = Ui.At(Ui.Card(body), 1, 0.5f, -16, 40, 404, 252);
            Ui.Put(Ui.Label(go, (P.Finished ? "Story complete" : Missions.Chapters[next / 6]) + "   -   " + P.StarCount + " / 90", 18, Ui.Dim), 24, 14, 356, 26);
            Ui.Put(Ui.Title(go, m.Name, 27, Ui.Gold), 24, 40, 356, 40);
            Ui.Put(Ui.Label(go, m.Story, 19, Ui.Text, TextAnchor.UpperLeft), 24, 82, 356, 72);
            Ui.At(ui.Button(go, "Continue mission", Ui.Style.Primary, () => { selected = next; focusMap = true; Open(Page.World); }, "flag", 24), 0.5f, 0, 0, -20, 360, 72);

            Button season = Ui.At(ui.Button(body, "", Ui.Style.Quiet, () => Open(Page.Season)), 1, 0.5f, -16, 222, 404, 84);
            Ui.Put(Ui.Icon(season.transform, "bell", Ui.Gold), 16, 20, 44, 44);
            if (Net.SignedIn && !Net.SeasonInfo.Empty)
            {
                Js s = Net.SeasonInfo;
                float share = (float)(s["contribution"].Num / Math.Max(1, s["target"].Num));
                Ui.Put(Ui.Label(season.transform, "Week " + s["week"].Int + ": " + Season.WeekNames[Mathf.Clamp(s["week"].Int, 1, 4) - 1], 19, Ui.Text, TextAnchor.MiddleLeft, true), 74, 8, 230, 26);
                Ui.Put(Ui.Label(season.transform, Ui.Left(s["endsAt"].Date - DateTime.UtcNow), 17, Ui.Dim, TextAnchor.MiddleRight), 300, 8, 88, 26);
                Ui.Meter w = Ui.Bar(season.transform, Ui.Good, false, 14); Ui.Put(w.Root, 74, 42, 314, 24); w.Set(share, true); w.Label.text = "World defence " + Mathf.Min(100, Mathf.FloorToInt(share * 100)) + "%";
            }
            else
            {
                Ui.Put(Ui.Label(season.transform, "Seasonal invasion", 20, Ui.Text, TextAnchor.MiddleLeft, true), 74, 12, 310, 28);
                Ui.Put(Ui.Label(season.transform, Net.Configured ? (Net.Busy ? "Connecting..." : Net.Problem != "" ? Net.Problem : "Offline") : "Opens when the online server is running", 17, Ui.Dim), 74, 40, 316, 26);
            }
            if (Net.Announcement != "") Ui.At(Ui.Label(body, Net.Announcement, 18, Ui.Gold, TextAnchor.MiddleCenter), 0.5f, 1, -20, 16, 420, 50);
            Navigation();
        }

        int Waiting
        {
            get
            {
                int n = P.CanLogin ? 1 : 0;
                for (int i = 0; i < Quest.Count; i++) if ((P.QuestClaimed & (1 << i)) == 0 && P.QuestDay >= 0 && P.QuestDone(i) >= Quest.Get(i, P.QuestDay).Need) n++;
                for (int i = 0; i < Achievement.All.Length; i++) if (P.CanClaim(i)) n++;
                return n;
            }
        }

        // ---------------- world map ----------------

        int selected;
        bool focusMap = true;
        float zoom = 1;
        RectTransform land;
        ScrollRect mapScroll;
        const float MapW = 2300, MapH = 1000;

        // Six places per land, along a winding road. Side missions sit away from it.
        static Vector2 Node(int n)
        {
            Vector2 l = Art.Lands[n / 6];
            float[] dx = { -205, -110, -128, -5, 72, 150 }, dy = { 40, -40, 118, 30, -110, 10 };
            float flip = n / 6 % 2 == 0 ? 1 : -1;
            return new Vector2(l.x * MapW + dx[n % 6], -(1 - l.y) * MapH + dy[n % 6] * flip);
        }

        void World(RectTransform all)
        {
            Shade(all, 1);
            Image area = Ui.Fill(Ui.Image(all, null, new Color(0.07f, 0.12f, 0.2f), true));
            area.gameObject.AddComponent<RectMask2D>();
            area.transform.SetSiblingIndex(1);
            mapScroll = area.gameObject.AddComponent<ScrollRect>();
            land = Ui.Put(Ui.Rect("Land", area.transform), 0, 0, MapW, MapH);
            land.localScale = Vector3.one * zoom;
            mapScroll.content = land;
            mapScroll.movementType = ScrollRect.MovementType.Clamped;
            mapScroll.decelerationRate = 0.08f;
            Ui.Fill(Ui.Image(land, Art.Map, Color.white));

            for (int c = 0; c < 5; c++)
            {
                bool saved = P.Restored(c), open = P.Open(c * 6);
                Vector2 mid = new Vector2(Art.Lands[c].x * MapW, -(1 - Art.Lands[c].y) * MapH);
                if (!saved)
                {
                    // The invasion: darkness over lands that are not saved yet.
                    Image dark = Ui.Put(Ui.Image(land, Art.Glow, new Color(0.03f, 0.01f, 0.08f, open ? 0.5f : 0.85f)), 0, 0, 760, 640);
                    dark.rectTransform.pivot = new Vector2(0.5f, 0.5f); dark.rectTransform.anchoredPosition = mid;
                }
                City(c, mid, saved);
                Text name = Ui.Title(land, Missions.Chapters[c], 27, saved ? Ui.Good : open ? Ui.Gold : Ui.Dim, TextAnchor.MiddleCenter);
                Centre(name.rectTransform, mid + new Vector2(0, c % 2 == 0 ? 190 : -178), 420, 40);
            }
            for (int n = 0; n < Missions.All.Length; n++)
            {
                if (n % 6 == 2 || n % 6 == 4) Road(Node(n - 1), Node(n), P.Open(n));
                else if (n > 0) Road(Node(n % 6 == 3 || n % 6 == 5 ? n - 2 : n - 1), Node(n), P.Open(n));
            }
            for (int n = 0; n < Missions.All.Length; n++) MapNode(n);

            Header("World");
            Ui.At(ui.Button(body, "-", Ui.Style.Quiet, () => Zoom(-0.2f), null, 30), 0, 0, 16, -16, 56, 52);
            Ui.At(ui.Button(body, "+", Ui.Style.Quiet, () => Zoom(0.2f), null, 30), 0, 0, 80, -16, 56, 52);
            MissionCard();
            if (focusMap) { focusMap = false; Centre(selected); }
        }

        static void Centre(RectTransform r, Vector2 p, float w, float h) { r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = p; r.sizeDelta = new Vector2(w, h); }

        // Houses with light when the land is safe, ruins when it is not.
        void City(int c, Vector2 mid, bool saved)
        {
            Vector2 p = mid + new Vector2(10, c % 2 == 0 ? -90 : 95);
            for (int i = 0; i < 4; i++)
            {
                Image h = Ui.Image(land, Art.BarSprite, saved ? new Color(0.75f, 0.68f, 0.55f) : new Color(0.2f, 0.19f, 0.25f));
                Centre(h.rectTransform, p + new Vector2(i * 24 - 36, i % 2 * 9), 19, saved ? 30 + i % 3 * 10 : 16 + i % 2 * 8);
                if (!saved) continue;
                Image w = Ui.Image(land, Art.Glow, new Color(1f, 0.8f, 0.4f, 0.9f));
                Centre(w.rectTransform, p + new Vector2(i * 24 - 36, i % 2 * 9), 22, 22);
            }
        }

        void Road(Vector2 a, Vector2 b, bool open)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt((a - b).magnitude / 19));
            Vector2 side = new Vector2(-(b - a).y, (b - a).x) * 0.12f;
            for (int i = 1; i < n; i++)
            {
                float t = i / (float)n;
                Image d = Ui.Image(land, Art.Disc, open ? new Color(0.98f, 0.85f, 0.55f, 0.9f) : new Color(0.4f, 0.42f, 0.5f, 0.6f));
                Centre(d.rectTransform, Vector2.Lerp(a, b, t) + side * Mathf.Sin(t * Mathf.PI), 8, 8);
            }
        }

        void MapNode(int n)
        {
            Mission m = Missions.All[n];
            bool open = P.Open(n), boss = m.Boss >= 0, done = P.Stars[n] != 0;
            float size = boss ? 78 : m.Side ? 50 : 60;
            if (n == selected) { Image halo = Ui.Image(land, Art.Glow, new Color(1f, 0.85f, 0.45f, 0.9f)); Centre(halo.rectTransform, Node(n), size * 2.1f, size * 2.1f); }
            Image i = Ui.Image(land, Art.Disc, !open ? new Color(0.17f, 0.2f, 0.28f) : boss ? new Color(0.5f, 0.14f, 0.14f) : done ? new Color(0.13f, 0.38f, 0.3f) : new Color(0.62f, 0.44f, 0.14f), true);
            Centre(i.rectTransform, Node(n), size, size);
            ui.Press(i, () => { selected = n; Open(Page.World); });
            Ui.Fill(Ui.Image(i.transform, Art.Hoop, !open ? new Color(0.35f, 0.4f, 0.5f) : n == selected ? Color.white : Ui.Gold));
            Ui.Fill(Ui.Icon(i.transform, !open ? "lock" : boss ? "skull" : Sign(m.Objective), open ? Color.white : new Color(0.5f, 0.55f, 0.65f)), size * 0.24f, size * 0.24f, size * 0.24f, size * 0.24f);
            if (done) { RectTransform s = Ui.Rect("Stars", land); Centre(s, Node(n) + new Vector2(0, -size * 0.5f - 11), 57, 18); Ui.Stars(s, P.Stars[n], 17); }
        }

        static string Sign(Objective o)
        {
            switch (o)
            {
                case Objective.Protect: return "Guardian"; case Objective.Escort: return "hero"; case Objective.Portals: return "Ember Seal"; case Objective.Collect: return "dust"; case Objective.Capture: return "runes";
                case Objective.Survive: return "Citadel"; case Objective.Escape: return "Dodge"; case Objective.Timed: return "Hunter's Mark"; case Objective.Elite: return "crown"; default: return "arena";
            }
        }

        // Keeps the wanted place in the free part of the screen, left of the mission card.
        void Centre(int n)
        {
            Canvas.ForceUpdateCanvases();
            Vector2 view = ((RectTransform)mapScroll.transform).rect.size;
            Vector2 p = Node(n) * zoom;
            float x = Mathf.Clamp(view.x * 0.34f - p.x, Mathf.Min(0, view.x - MapW * zoom), 0), y = Mathf.Clamp(-p.y - view.y * 0.5f, 0, Mathf.Max(0, MapH * zoom - view.y));
            land.anchoredPosition = new Vector2(x, y);
        }

        void Zoom(float by)
        {
            float old = zoom;
            zoom = Mathf.Clamp(zoom + by, 0.75f, 1.6f);
            land.localScale = Vector3.one * zoom;
            Vector2 half = ((RectTransform)mapScroll.transform).rect.size / 2, p = land.anchoredPosition;
            land.anchoredPosition = new Vector2(half.x + (p.x - half.x) * zoom / old, -half.y + (p.y + half.y) * zoom / old);
        }

        float pinch;
        void TickMap()
        {
            if (Now != Page.World || land == null) return;
            if (View.Fixed.x > 0 || Input.touchCount != 2) { pinch = 0; if (mapScroll != null) mapScroll.enabled = true; return; }
            float d = (Input.GetTouch(0).position - Input.GetTouch(1).position).magnitude;
            mapScroll.enabled = false;
            if (pinch > 0) Zoom((d - pinch) / View.Height * 1.5f);
            pinch = d;
        }

        void MissionCard()
        {
            Mission m = Missions.All[selected];
            RectTransform c = Ui.At(Ui.Card(body), 1, 0.5f, -16, 32, 430, 620);
            Ui.Put(Ui.Label(c, Missions.Chapters[selected / 6] + (m.Side ? "   -   side mission" : ""), 17, Ui.Dim), 24, 14, 380, 24);
            Ui.Put(Ui.Title(c, m.Name, 27, Ui.Gold), 24, 36, 384, 40);
            Ui.Put(Ui.Label(c, m.Story, 19, Ui.Text, TextAnchor.UpperLeft), 24, 80, 384, 76);
            RectTransform foe = Ui.Put(Ui.Inner(c), 24, 164, 382, 74);
            Ui.Put(Ui.Icon(foe, m.Boss >= 0 ? "skull" : Sign(m.Objective), m.Boss >= 0 ? Ui.Bad : Ui.Gold), 14, 18, 38, 38);
            Ui.Put(Ui.Label(foe, m.Task, 19, Ui.Text, TextAnchor.MiddleLeft, true), 66, 8, 306, 34);
            bool strong = m.Level > P.Hero.Level + 2;
            Ui.Put(Ui.Label(foe, "Level " + m.Level + (strong ? "  -  stronger than you" : "") + "   " + m.Arena.Name, 17, strong ? Ui.Bad : Ui.Dim), 66, 40, 306, 26);
            string[] goals = { "Finish the mission", m.Second.Text, m.Third.Text };
            for (int i = 0; i < 3; i++)
            {
                bool done = (P.Stars[selected] & (1 << i)) != 0;
                Ui.Put(Ui.Icon(c, "star", done ? Ui.Gold : new Color(0.27f, 0.35f, 0.47f)), 26, 256 + i * 38, 26, 26);
                Ui.Put(Ui.Label(c, goals[i], 19, done ? Ui.Text : Ui.Dim), 64, 252 + i * 38, 342, 34);
            }
            bool first = P.Stars[selected] == 0;
            Ui.Put(Ui.Label(c, first ? "First win" : "Replay", 17, Ui.Dim), 24, 378, 200, 24);
            string[] icons = { "gold", "star", "iron", "dust", "threads" };
            int[] amounts = { first ? m.Gold : m.Gold / 2, m.Xp, first ? m.Iron * 2 : m.Iron, first ? m.Dust * 2 : m.Dust, first ? m.Threads : 0 };
            Color[] colors = { Ui.Gold, Ui.Good, new Color(0.75f, 0.8f, 0.88f), new Color(0.7f, 0.55f, 1f), new Color(1f, 0.6f, 0.75f) };
            for (int i = 0, x = 24; i < 5; i++)
            {
                if (amounts[i] == 0) continue;
                Ui.Put(Ui.Icon(c, icons[i], colors[i]), x, 408, 24, 24);
                Ui.Put(Ui.Label(c, amounts[i] + (i == 1 ? " XP" : ""), 18, Ui.Text, TextAnchor.MiddleLeft, true), x + 28, 406, 60, 28);
                x += i == 1 ? 92 : 74;
            }
            if (P.Restored(selected / 6)) Ui.Put(Ui.Label(c, "This land is safe again.", 18, Ui.Good), 24, 444, 380, 26);
            else if (m.Boss >= 0) Ui.Put(Ui.Label(c, "Victory saves this land and adds 3% health and damage.", 18, Ui.Dim), 24, 444, 380, 46);
            Button go = Ui.At(ui.Button(c, P.Open(selected) ? "Enter battle" : "Locked", Ui.Style.Primary, () => game.StartMission(selected), P.Open(selected) ? "arena" : "lock", 24), 0.5f, 0, 0, -22, 382, 74);
            Ui.Enable(go, P.Open(selected));
            if (!P.Open(selected)) Ui.At(Ui.Label(c, "Win the mission before it first.", 18, Ui.Dim, TextAnchor.MiddleCenter), 0.5f, 0, 0, -102, 382, 26);
        }

        public void Select(int mission) { selected = mission; focusMap = true; }

        // ---------------- arena ----------------

        void ArenaPage(RectTransform all)
        {
            Shade(all, 0.82f);
            Header("Arena");
            bool on = Net.SignedIn;
            Js r = Net.SeasonInfo["rating"];
            int rating = r.Empty ? Scoring.StartRating : r["rating"].Int, games = r["wins"].Int + r["losses"].Int + r["draws"].Int, division = Scoring.Division(rating);

            RectTransform big = Ui.At(Ui.Card(body), 0, 1, 16, 78, 600, 330);
            Ui.Put(Ui.Title(big, "Ranked duel", 30, Ui.Gold), 26, 16, 360, 44);
            Ui.Put(Ui.Label(big, "Everybody fights at level 10 without gear. The server is the judge.", 19, Ui.Dim, TextAnchor.UpperLeft), 26, 58, 380, 50);
            RectTransform badge = Ui.Put(Ui.Rect("Badge", big), 440, 18, 130, 130);
            Crest(badge, games < Scoring.Placements ? -1 : division);
            if (on)
            {
                Ui.Put(Ui.Label(big, games < Scoring.Placements ? "Placement " + games + " / " + Scoring.Placements : Scoring.Divisions[division] + "   " + rating, 24, Ui.Text, TextAnchor.MiddleLeft, true), 26, 118, 390, 32);
                Ui.Put(Ui.Label(big, "Wins " + r["wins"].Int + "    Losses " + r["losses"].Int + "    Draws " + r["draws"].Int, 19, Ui.Dim), 26, 152, 390, 26);
                Ui.Put(Ui.Label(big, "Streak " + r["streak"].Int + "    Best streak " + r["bestStreak"].Int + "    Best rating " + r["peak"].Int, 19, Ui.Dim), 26, 180, 530, 26);
            }
            else Ui.Put(Ui.Label(big, Offline, 20, Ui.Text, TextAnchor.UpperLeft), 26, 122, 390, 80);
            Ui.Enable(Ui.At(ui.Button(big, "Ranked duel", Ui.Style.Primary, () => game.StartServer("ranked", ""), "arena", 25), 0, 0, 24, -22, 330, 76), on);
            Ui.Enable(Ui.At(ui.Button(big, "Casual duel", Ui.Style.Normal, () => game.StartServer("casual", ""), null, 22), 1, 0, -24, -22, 210, 76), on);

            RectTransform kit = Ui.At(Ui.Card(body), 1, 1, -16, 78, 610, 330);
            Ui.Put(Ui.Title(kit, "Arena skills", 26, Ui.Text), 24, 14, 400, 40);
            Ui.Put(Ui.Label(kit, "All skills are open here. Tap a slot, then a skill.", 18, Ui.Dim), 24, 50, 560, 26);
            SkillPicker(kit, P.Arena, NetConfig.DuelLevel, (slot, a) => P.EquipArena(slot, a), n => P.ArenaPassive(n), 84);

            string[] names = { "Private room", "Same Wi-Fi", "Boss hunt", "Training" };
            string[] texts = { "Play a friend with a code", "No internet needed", "Best: " + P.HuntBest + " bosses in a row", "A fair duel with a bot" };
            string[] icons = { "hero", "Gust", "skull", "Shield Up" };
            Action[] run = { RoomPopup, WifiPopup, HuntPopup, TrainPopup };
            float w = (Mathf.Max(1100, ((RectTransform)ui.Canvas.transform).rect.width * (ui.Safe.anchorMax.x - ui.Safe.anchorMin.x)) - 32 - 36) / 4;
            for (int i = 0; i < 4; i++)
            {
                Button b = Ui.At(ui.Button(body, "", Ui.Style.Quiet, run[i]), 0, 1, 16 + i * (w + 12), 424, w, 128);
                Ui.Put(Ui.Icon(b.transform, icons[i], i == 2 ? Ui.Bad : Ui.Gold), 18, 22, 46, 46);
                Ui.Put(Ui.Label(b.transform, names[i], 23, Ui.Text, TextAnchor.MiddleLeft, true), 78, 18, w - 90, 32);
                Ui.Put(Ui.Label(b.transform, texts[i], 18, Ui.Dim, TextAnchor.UpperLeft), 78, 50, w - 90, 60);
                if (i == 0 && !on) b.GetComponent<Image>().color *= new Color(1, 1, 1, 0.5f);
            }
            if (on) Ui.At(ui.Button(body, "Last duels", Ui.Style.Quiet, HistoryPopup, null, 19), 0, 1, 16, 566, 190, 52);
        }

        string Offline { get { return !Net.Configured ? "Online duels open when the game server is running. Wi-Fi duels, boss hunt and training work now." : Net.Busy ? "Connecting..." : Net.Problem != "" ? Net.Problem : "You are offline."; } }

        static void Crest(RectTransform r, int division)
        {
            Color c = division < 0 ? Ui.Dim : Look.Rgb(Scoring.DivisionColor[division]);
            Ui.Fill(Ui.Image(r, Art.Glow, new Color(c.r, c.g, c.b, 0.5f)), -20, -20, -20, -20);
            Ui.Fill(Ui.Icon(r, "Guardian", c));
            Ui.Fill(Ui.Icon(r, division >= 5 ? "crown" : "star", Ui.Back), 38, 26, 38, 50);
        }

        int slot;
        // Three slots, six skills and three passives. Used for missions and for the arena.
        void SkillPicker(RectTransform parent, Loadout now, int level, Func<int, int, bool> equip, Func<int, bool> passive, float y)
        {
            ClassInfo c = Classes.Get(P.Class);
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                Ability a = c.Abilities[now.Slot(i)];
                RectTransform s = Ui.Put(Ui.Spell(parent, a.Name, Effects.ColorOf(a.Effect)), 24 + i * 92, y, 78, 78);
                if (slot == i) Ui.Fill(Ui.Image(s, Art.Hoop, Color.white), -5, -5, -5, -5);
                ui.Press(s.GetChild(0).GetComponent<Image>(), () => { slot = n; Open(Now); });
            }
            Ui.Put(Ui.Label(parent, "Slot " + (slot + 1) + ": " + c.Abilities[now.Slot(slot)].Name, 20, Ui.Gold, TextAnchor.MiddleLeft, true), 312, y + 8, 280, 30);
            Ui.Put(Ui.Label(parent, "+ " + c.Ultimate.Name + (level < c.Ultimate.Unlock ? "  (level " + c.Ultimate.Unlock + ")" : ""), 18, Ui.Dim), 312, y + 38, 280, 28);
            for (int i = 0; i < 6; i++)
            {
                int n = i;
                Ability a = c.Abilities[i];
                bool open = a.Unlock <= level, used = now.A == i || now.B == i || now.C == i;
                RectTransform s = Ui.Put(Ui.Spell(parent, a.Name, Effects.ColorOf(a.Effect), open), 24 + i * 95, y + 92, 66, 66);
                if (used) Ui.At(Ui.Icon(s, "check", Ui.Good), 1, 0, 4, 0, 24, 24);
                if (!open) Ui.Fill(Ui.Label(s, a.Unlock.ToString(), 20, Ui.Text, TextAnchor.LowerRight, true));
                ui.Press(s.GetChild(0).GetComponent<Image>(), () => { if (!open) { Toast(a.Name + " opens at level " + a.Unlock + "."); return; } if (equip(slot, n)) { game.Save(); game.Demonstrate(a); } Open(Now); });
            }
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                Button b = Ui.Put(ui.Button(parent, c.Passives[i], now.Passive == i ? Ui.Style.Primary : Ui.Style.Quiet, () => { if (level < Classes.PassiveLevel) Toast("Passive skills open at level " + Classes.PassiveLevel + "."); else { passive(n); game.Save(); Toast(c.PassiveText[n]); } Open(Now); }, null, 18), 24 + i * 190, y + 176, 182, 52);
                if (level < Classes.PassiveLevel) b.GetComponent<Image>().color *= new Color(1, 1, 1, 0.5f);
            }
        }

        void RoomPopup()
        {
            if (!Net.SignedIn) { Toast(Offline); return; }
            RectTransform c = Popup(560, 330);
            Ui.Put(Ui.Title(c, "Private room", 28, Ui.Gold, TextAnchor.MiddleCenter), 20, 20, 520, 42);
            Ui.Put(ui.Button(c, "Open a room", Ui.Style.Primary, () => { ClosePopup(); game.StartServer("host", ""); }), 40, 80, 480, 66);
            InputField f = Ui.Put(ui.Field(c, "Code of your friend", false, 5), 40, 164, 290, 60);
            Ui.Put(ui.Button(c, "Join", Ui.Style.Normal, () => { string code = f.text.Trim(); if (code.Length != 5) { Toast("A room code has 5 letters."); return; } ClosePopup(); game.StartServer("join", code); }), 344, 164, 176, 60);
            Ui.At(ui.Button(c, "Close", Ui.Style.Quiet, ClosePopup, null, 19), 0.5f, 0, 0, -20, 200, 50);
        }

        void WifiPopup()
        {
            RectTransform c = Popup(560, 360);
            Ui.Put(Ui.Title(c, "Same Wi-Fi", 28, Ui.Gold, TextAnchor.MiddleCenter), 20, 18, 520, 42);
            Ui.Put(Ui.Label(c, "Both phones must be in the same Wi-Fi network. For fun only: no rating.", 19, Ui.Dim, TextAnchor.MiddleCenter), 40, 58, 480, 50);
            Ui.Put(ui.Button(c, "Open a room", Ui.Style.Primary, () => { ClosePopup(); game.HostWifi(); }), 40, 116, 480, 66);
            InputField f = Ui.Put(ui.Field(c, "Number of your friend", false, 15), 40, 198, 290, 60);
            f.contentType = InputField.ContentType.DecimalNumber;
            f.characterValidation = InputField.CharacterValidation.None;
            Ui.Put(ui.Button(c, "Join", Ui.Style.Normal, () => { ClosePopup(); game.JoinWifi(f.text.Trim()); }), 344, 198, 176, 60);
            Ui.At(ui.Button(c, "Close", Ui.Style.Quiet, ClosePopup, null, 19), 0.5f, 0, 0, -20, 200, 50);
        }

        void HuntPopup()
        {
            RectTransform c = Popup(620, 330);
            Ui.Put(Ui.Title(c, "Boss hunt", 28, Ui.Gold, TextAnchor.MiddleCenter), 20, 18, 580, 42);
            Ui.Put(Ui.Label(c, "One boss after another, each a little stronger. You get half your health back in between.", 20, Ui.Text, TextAnchor.MiddleCenter), 40, 62, 540, 56);
            Ui.Put(ui.Button(c, "Free hunt", Ui.Style.Primary, () => { ClosePopup(); game.StartHunt(); }, "skull"), 40, 136, 260, 74);
            Ui.Enable(Ui.Put(ui.Button(c, "Weekly hunt", Ui.Style.Normal, () => { ClosePopup(); game.StartServer("hunt", ""); }, "rank"), 320, 136, 260, 74), Net.SignedIn);
            Ui.Put(Ui.Label(c, "Your gear, your gold", 17, Ui.Dim, TextAnchor.MiddleCenter), 40, 214, 260, 24);
            Ui.Put(Ui.Label(c, "Level 10 for all, counts for the ranking", 17, Ui.Dim, TextAnchor.MiddleCenter), 310, 214, 280, 24);
            Ui.At(ui.Button(c, "Close", Ui.Style.Quiet, ClosePopup, null, 19), 0.5f, 0, 0, -18, 200, 50);
        }

        void TrainPopup()
        {
            RectTransform c = Popup(560, 270);
            Ui.Put(Ui.Title(c, "Training", 28, Ui.Gold, TextAnchor.MiddleCenter), 20, 18, 520, 42);
            Ui.Put(Ui.Label(c, "A random vocation at your level. Gear is switched off.", 19, Ui.Dim, TextAnchor.MiddleCenter), 40, 60, 480, 40);
            string[] names = { "Easy", "Normal", "Hard" };
            for (int i = 0; i < 3; i++) { int n = i; Ui.Put(ui.Button(c, names[i], i == 1 ? Ui.Style.Primary : Ui.Style.Normal, () => { ClosePopup(); game.StartTraining(n); }), 30 + i * 170, 112, 160, 66); }
            Ui.At(ui.Button(c, "Close", Ui.Style.Quiet, ClosePopup, null, 19), 0.5f, 0, 0, -18, 200, 50);
        }

        void HistoryPopup()
        {
            RectTransform c = Popup(760, 560);
            Ui.Put(Ui.Title(c, "Last duels", 28, Ui.Gold), 28, 16, 500, 42);
            Ui.At(ui.Button(c, "", Ui.Style.Quiet, ClosePopup, "cross"), 1, 1, -16, 14, 50, 46);
            RectTransform rows = ScrollIn(c, 24, 72, 712, 464);
            Text wait = Ui.Put(Ui.Label(rows, "Loading...", 20, Ui.Dim), 8, 8, 400, 30);
            Net.Get("/v1/matches", j =>
            {
                if (wait == null) return;
                wait.text = j.List.Count == 0 ? "No duels yet." : "";
                float y = 0;
                foreach (Js d in j.List)
                {
                    RectTransform r = Row(rows, y, 58); y += 64;
                    double score = d["score"].Num;
                    Ui.Put(Ui.Label(r, score == 1 ? "Victory" : score == 0 ? "Defeat" : "Draw", 20, score == 1 ? Ui.Good : score == 0 ? Ui.Bad : Ui.Dim, TextAnchor.MiddleLeft, true), 16, 0, 110, 58);
                    Ui.Put(Ui.Label(r, d["foe"].Str + "  (" + (ClassId)Mathf.Clamp(d["foeVocation"].Int, 0, 3) + ")", 20, Ui.Text), 130, 0, 330, 58);
                    int ch = d["change"].Int;
                    Ui.Put(Ui.Label(r, d["mode"].Str == "ranked" ? (ch > 0 ? "+" : "") + ch : d["mode"].Str, 20, ch > 0 ? Ui.Good : ch < 0 ? Ui.Bad : Ui.Dim, TextAnchor.MiddleRight, true), 460, 0, 90, 58);
                    Ui.Put(Ui.Label(r, d["at"].Date.ToLocalTime().ToString("d MMM HH:mm"), 17, Ui.Dim, TextAnchor.MiddleRight), 556, 0, 140, 58);
                }
                rows.sizeDelta = new Vector2(0, y);
            }, e => { if (wait != null) wait.text = Online.Words(e); });
        }

        ScrollRect list;
        RectTransform ScrollIn(Transform parent, float x, float y, float w, float h)
        {
            RectTransform r = Ui.Scroll(parent, out list);
            Ui.Put(list, x, y, w, h);
            return r;
        }

        static RectTransform Row(RectTransform rows, float y, float h)
        {
            RectTransform r = Ui.Inner(rows);
            r.anchorMin = new Vector2(0, 1); r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 1);
            r.sizeDelta = new Vector2(-6, h); r.anchoredPosition = new Vector2(0, -y);
            return r;
        }

        // ---------------- waiting for an opponent ----------------

        Text waitTime, waitTitle;
        float waitStart;
        int waitStage = -1;
        void WaitingPage(RectTransform all)
        {
            Shade(all, 0.6f);
            if (waitStage < 0) waitStart = Time.unscaledTime;
            RectTransform c = Ui.At(Ui.Card(body), 0.5f, 0.5f, 0, 0, 640, 400);
            ServerMatch s = game.Server;
            bool found = s != null && s.State == ServerMatch.Stage.Found;
            string code = game.WifiCode != "" ? game.WifiCode : s != null ? s.Room : "";
            waitTitle = Ui.Put(Ui.Title(c, found ? "Opponent found" : s != null && s.State == ServerMatch.Stage.Connecting ? "Connecting" : code != "" ? "Waiting for your friend" : "Looking for an opponent", 30, Ui.Gold, TextAnchor.MiddleCenter), 20, 26, 600, 46);
            if (found)
            {
                Ui.Put(Ui.Label(c, s.Offer["name"].Str, 34, Ui.Text, TextAnchor.MiddleCenter, true), 20, 96, 600, 46);
                Ui.Put(Ui.Label(c, ((ClassId)Mathf.Clamp(s.Offer["vocation"].Int, 0, 3)).ToString(), 22, Ui.Dim, TextAnchor.MiddleCenter), 20, 142, 600, 30);
                if (s.Accepted) Ui.Put(Ui.Label(c, "Waiting for the other player...", 21, Ui.Dim, TextAnchor.MiddleCenter), 20, 220, 600, 40);
                else Ui.At(ui.Button(c, "Accept", Ui.Style.Primary, () => { s.Accept(); Open(Page.Waiting); }, "check", 28), 0.5f, 0, 0, -108, 340, 84);
            }
            else if (code != "")
            {
                Ui.Put(Ui.Label(c, code, 84, Ui.Text, TextAnchor.MiddleCenter, true), 20, 84, 600, 110);
                Ui.Put(Ui.Label(c, game.WifiCode != "" ? "Your friend opens Arena, Same Wi-Fi, and types this number." : "Your friend opens Arena, Private room, and types this code.", 20, Ui.Dim, TextAnchor.MiddleCenter), 60, 200, 520, 60);
            }
            waitTime = Ui.Put(Ui.Label(c, "", 26, Ui.Dim, TextAnchor.MiddleCenter, true), 20, code != "" ? 262 : found ? 180 : 130, 600, 36);
            Ui.At(ui.Button(c, "Cancel", Ui.Style.Quiet, () => { game.CancelSearch(); Open(Page.Arena); }), 0.5f, 0, code == "" && !found ? -130 : 0, -26, 240, 62);
            if (game.WifiCode != "") { }
            else if (code == "" && !found) Ui.At(ui.Button(c, "Train while waiting", Ui.Style.Normal, () => game.StartTraining(1), null, 20), 0.5f, 0, 130, -26, 240, 62);
            waitStage = s != null ? (int)s.State + (s.Accepted ? 100 : 0) + (s.Room != "" ? 200 : 0) : 0;
        }

        void TickWaiting()
        {
            if (Now != Page.Waiting) { waitStage = -1; return; }
            ServerMatch s = game.Server;
            int stage = s != null ? (int)s.State + (s.Accepted ? 100 : 0) + (s.Room != "" ? 200 : 0) : 0;
            if (stage != waitStage) Open(Page.Waiting);
            if (waitTime != null) waitTime.text = Ui.Time(Time.unscaledTime - waitStart);
        }
    }
}
