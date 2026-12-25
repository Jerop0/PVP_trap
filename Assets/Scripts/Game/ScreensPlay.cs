using System;
using System.Collections.Generic;
using System.Linq;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RuneTrap
{
    // Battles: choosing a mode, rooms with friends, the arsenal, scoreboard and results.
    public partial class Screens
    {
        static string ModeIcon(ModeDef m)
        {
            switch (m.Rule) { case Rule.Rounds: return "arena"; case Rule.Control: return "runes"; case Rule.Takedown: return "Hunter's Mark"; case Rule.Conquest: return "bell"; case Rule.Showdown: return "crown"; default: return "skull"; }
        }

        // The mode that was played last.
        ModeDef Chosen
        {
            get { return Modes.Get(PlayerPrefs.GetString("mode", "team")) ?? Modes.All[2]; }
            set { PlayerPrefs.SetString("mode", value.Key); }
        }

        float Wide { get { return ((RectTransform)ui.Canvas.transform).rect.width * (ui.Safe.anchorMax.x - ui.Safe.anchorMin.x); } }

        Js OnlineRating(ModeDef m) { return Net.SeasonInfo["ratings"].List.FirstOrDefault(r => r["mode"].Str == m.Key) ?? Js.Read("null"); }
        static int Games(Js r) { return r["wins"].Int + r["losses"].Int + r["draws"].Int; }

        void Play(ModeDef m) { Chosen = m; if (Net.SignedIn) game.StartServer(m.Key, ""); else game.StartBattle(m); }

        // ---------------- battles ----------------

        void ArenaPage(RectTransform all)
        {
            Shade(all, 0.82f);
            Header("Battles");
            const float side = 424;
            float w = (Wide - 32 - side - 14 - 24) / 3;
            for (int i = 0; i < Modes.All.Length; i++)
            {
                ModeDef m = Modes.All[i];
                bool on = m == Chosen;
                RectTransform c = Ui.At(Ui.Box(body, new Color(Ui.Panel.r, Ui.Panel.g, Ui.Panel.b, 0.94f), on ? Ui.Gold : new Color(0.4f, 0.5f, 0.65f, 0.45f)), 0, 1, 16 + i % 3 * (w + 12), 76 + i / 3 * 248, w, 238);
                ui.Press(c.GetComponent<Image>(), () => { Chosen = m; Open(Page.Arena); });
                Color tint = m.Rule == Rule.Raid ? Ui.Bad : on ? Ui.Gold : new Color(0.7f, 0.82f, 1f);
                Ui.At(Ui.Image(c, Art.Glow, new Color(tint.r, tint.g, tint.b, 0.28f)), 1, 1, 6, -6, 150, 150);
                Ui.At(Ui.Icon(c, ModeIcon(m), tint), 1, 1, -18, 18, 58, 58);
                Ui.Put(Ui.Title(c, m.Short, m.Short.Length > 6 ? 26 : 33, on ? Ui.Gold : Ui.Text), 20, 14, w - 84, 46).horizontalOverflow = HorizontalWrapMode.Overflow;
                Ui.Put(Ui.Label(c, m.Name, 21, Ui.Text, TextAnchor.MiddleLeft, true), 20, 60, w - 92, 28);
                Ui.Put(Ui.Label(c, m.Text, 18, Ui.Dim, TextAnchor.UpperLeft), 20, 94, w - 36, 90);
                if (m.Ladder)
                {
                    int r = P.League[m.Id];
                    Ui.At(Ui.Icon(c, "Guardian", Look.Rgb(Scoring.DivisionColor[Scoring.Division(r)])), 0, 0, 18, -14, 26, 26);
                    Ui.At(Ui.Label(c, Scoring.Divisions[Scoring.Division(r)] + "  " + r, 17, Ui.Dim, TextAnchor.MiddleLeft, true), 0, 0, 52, -12, w - 70, 30);
                }
                else Ui.At(Ui.Label(c, "Together, without rating", 17, Ui.Dim, TextAnchor.MiddleLeft), 0, 0, 20, -12, w - 40, 30);
            }
            ModeCard(Ui.At(Ui.Card(body), 1, 1, -16, 76, side, 486), Chosen, side);

            string[] names = { "Arena kit", "Boss hunt", "Shooting range", "Last battles" }, texts = { "Guns and skills for all battles", "Best: " + P.HuntBest + " bosses in a row", "Try every gun on targets", Net.SignedIn ? "Your online results" : "Needs a connection" }, icons = { "bullet", "skull", "Hunter's Mark", "rank" };
            Action[] run = { () => { heroTab = 1; arenaKit = true; Open(Page.Hero); }, HuntPopup, game.StartRange, () => { if (Net.SignedIn) HistoryPopup(); else Toast(Offline); } };
            float q = (Wide - 32 - 36) / 4;
            for (int i = 0; i < 4; i++)
            {
                Button b = Ui.At(ui.Button(body, "", Ui.Style.Quiet, run[i]), 0, 1, 16 + i * (q + 12), 576, q, 104);
                Ui.Put(Ui.Icon(b.transform, icons[i], i == 1 ? Ui.Bad : Ui.Gold), 18, 26, 50, 50);
                Ui.Put(Ui.Label(b.transform, names[i], 22, Ui.Text, TextAnchor.MiddleLeft, true), 84, 18, q - 94, 32);
                Ui.Put(Ui.Label(b.transform, texts[i], 17, Ui.Dim, TextAnchor.UpperLeft), 84, 50, q - 94, 46);
            }
        }

        void ModeCard(RectTransform c, ModeDef m, float w)
        {
            Ui.Put(Ui.Title(c, m.Name, 29, Ui.Gold), 24, 14, w - 48, 44);
            Ui.Put(Ui.Label(c, m.Seats + (m.Teams == 1 ? " heroes" : " players") + "   -   " + (m.Rule == Rule.Raid ? "five bosses" : string.Join(", ", m.Maps.Select(a => a.Name))), 17, Ui.Dim, TextAnchor.UpperLeft), 24, 58, w - 48, 46);
            bool on = Net.SignedIn;
            float y = 108;
            if (m.Ladder)
            {
                Js r = OnlineRating(m);
                int games = Games(r), rating = r.Empty ? Scoring.StartRating : r["rating"].Int;
                Rating(c, y, w, "Online", on ? (games < Scoring.Placements ? "Placement " + games + " / " + Scoring.Placements : Scoring.Divisions[Scoring.Division(rating)] + "  " + rating) : "Not connected", on ? "Won " + r["wins"].Int + ",  lost " + r["losses"].Int : "", on && games >= Scoring.Placements ? Scoring.Division(rating) : -1, "world");
                int league = P.League[m.Id];
                Rating(c, y + 66, w, "Bot league", Scoring.Divisions[Scoring.Division(league)] + "  " + league, "Won " + P.LeagueWins[m.Id] + " of " + P.LeagueGames[m.Id], Scoring.Division(league), "bot");
            }
            else Ui.Put(Ui.Label(c, "One hero alone cannot see every side. Stand apart, so the second hit comes from another angle and the rune trap snaps shut.", 18, Ui.Text, TextAnchor.UpperLeft), 24, y, w - 48, 110);
            Button a = Ui.Put(ui.Button(c, "Play online", on ? Ui.Style.Primary : Ui.Style.Quiet, () => { if (on) Play(m); else Toast(Offline); }, "world", 24), 24, 252, w - 48, 70);
            if (!on) a.GetComponent<Image>().color *= new Color(1, 1, 1, 0.6f);
            Ui.Put(ui.Button(c, "Against bots", on ? Ui.Style.Normal : Ui.Style.Primary, () => game.StartBattle(m), "bot", 23), 24, 332, w - 48, 66);
            Ui.Put(ui.Button(c, "With friends", Ui.Style.Normal, FriendsPopup, "people", 22), 24, 408, w - 48, 60);
        }

        static void Rating(RectTransform c, float y, float w, string name, string value, string games, int division, string icon)
        {
            RectTransform r = Ui.Put(Ui.Inner(c), 24, y, w - 48, 60);
            Ui.Put(Ui.Icon(r, icon, division < 0 ? Ui.Dim : Look.Rgb(Scoring.DivisionColor[division])), 12, 13, 34, 34);
            Ui.Put(Ui.Label(r, name, 17, Ui.Dim), 58, 5, 180, 24);
            Ui.Put(Ui.Label(r, value, 21, Ui.Text, TextAnchor.MiddleLeft, true), 58, 27, 220, 28);
            Ui.Put(Ui.Label(r, games, 16, Ui.Dim, TextAnchor.MiddleRight), w - 230, 16, 170, 28);
        }

        void FriendsPopup()
        {
            RectTransform c = Popup(660, 470);
            Ui.Put(Ui.Title(c, "Play with friends", 28, Ui.Gold, TextAnchor.MiddleCenter), 20, 16, 620, 42);
            Ui.Put(Ui.Label(c, "Up to 20 friends. Bots take the empty places. For fun: no rating.", 18, Ui.Dim, TextAnchor.MiddleCenter), 20, 56, 620, 28);
            Ui.Put(Ui.Icon(c, "signal", Ui.Good), 34, 100, 30, 30);
            Ui.Put(Ui.Label(c, "Same Wi-Fi", 22, Ui.Text, TextAnchor.MiddleLeft, true), 76, 98, 300, 34);
            Ui.Put(ui.Button(c, "Open a room", Ui.Style.Primary, () => { ClosePopup(); game.HostWifi(); }, null, 20), 34, 138, 230, 58);
            InputField f = Ui.Put(ui.Field(c, "Number", false, 15), 280, 138, 190, 58);
            f.contentType = InputField.ContentType.DecimalNumber;
            f.characterValidation = InputField.CharacterValidation.None;
            Ui.Put(ui.Button(c, "Join", Ui.Style.Normal, () => { string v = f.text.Trim(); ClosePopup(); game.JoinWifi(v); }, null, 20), 484, 138, 142, 58);
            Ui.Put(Ui.Icon(c, "world", Net.SignedIn ? Ui.Good : Ui.Dim), 34, 220, 30, 30);
            Ui.Put(Ui.Label(c, "Anywhere, with a code", 22, Net.SignedIn ? Ui.Text : Ui.Dim, TextAnchor.MiddleLeft, true), 76, 218, 400, 34);
            Button open = Ui.Put(ui.Button(c, "Open a room", Ui.Style.Primary, () => { ClosePopup(); game.StartServer("host", Chosen.Key); }, null, 20), 34, 258, 230, 58);
            InputField k = Ui.Put(ui.Field(c, "Code", false, 5), 280, 258, 190, 58);
            Button join = Ui.Put(ui.Button(c, "Join", Ui.Style.Normal, () => { string code = k.text.Trim(); if (code.Length != 5) { Toast("A room code has 5 letters."); return; } ClosePopup(); game.StartServer("join", code); }, null, 20), 484, 258, 142, 58);
            Ui.Enable(open, Net.SignedIn); Ui.Enable(join, Net.SignedIn);
            if (!Net.SignedIn) Ui.Put(Ui.Label(c, Offline, 17, Ui.Dim, TextAnchor.MiddleCenter), 34, 322, 592, 46);
            Ui.At(ui.Button(c, "Close", Ui.Style.Quiet, ClosePopup, null, 19), 0.5f, 0, 0, -20, 200, 52);
        }

        string Offline { get { return !Net.Configured ? "Online battles open when the game server is running. Bots and Wi-Fi rooms work now." : Net.Busy ? "Connecting..." : Net.Problem != "" ? Net.Problem : "You are offline."; } }

        void HistoryPopup()
        {
            RectTransform c = Popup(860, 580);
            Ui.Put(Ui.Title(c, "Last battles", 28, Ui.Gold), 28, 16, 500, 42);
            Ui.At(ui.Button(c, "", Ui.Style.Quiet, ClosePopup, "cross"), 1, 1, -16, 14, 50, 46);
            RectTransform rows = ScrollIn(c, 24, 72, 812, 484);
            Text wait = Ui.Put(Ui.Label(rows, "Loading...", 20, Ui.Dim), 8, 8, 400, 30);
            Net.Get("/v1/matches", j =>
            {
                if (wait == null) return;
                wait.text = j.List.Count == 0 ? Words.T("No battles yet.") : "";
                float y = 0;
                foreach (Js d in j.List)
                {
                    RectTransform r = Row(rows, y, 60); y += 66;
                    ModeDef m = Modes.Get(d["mode"].Str) ?? Modes.All[0];
                    double score = d["score"].Num;
                    int place = d["place"].Int, ch = d["change"].Int;
                    Ui.Put(Ui.Icon(r, ModeIcon(m), Ui.Dim), 14, 15, 30, 30);
                    Ui.Put(Ui.Label(r, m.Rule == Rule.Showdown && place > 0 ? "Place " + place : score == 1 ? "Victory" : score == 0 ? "Defeat" : "Draw", 20, score == 1 ? Ui.Good : score == 0 ? Ui.Bad : Ui.Dim, TextAnchor.MiddleLeft, true), 58, 0, 110, 60);
                    Ui.Put(Ui.Label(r, m.Short + (d["foe"].Str != "" ? "  against " + d["foe"].Str : "  " + d["map"].Str), 19, Ui.Text), 170, 0, 260, 60);
                    Ui.Put(Ui.Label(r, d["kills"].Int + " / " + d["deaths"].Int + " / " + d["assists"].Int, 18, Ui.Dim, TextAnchor.MiddleCenter), 430, 0, 110, 60);
                    Ui.Put(Ui.Label(r, d["friends"].Bool ? "friends" : !d["rated"].Bool ? "not rated" : (ch > 0 ? "+" : "") + ch, 19, ch > 0 ? Ui.Good : ch < 0 ? Ui.Bad : Ui.Dim, TextAnchor.MiddleRight, true), 544, 0, 100, 60);
                    Ui.Put(Ui.Label(r, d["at"].Date.ToLocalTime().ToString("d MMM HH:mm"), 17, Ui.Dim, TextAnchor.MiddleRight), 656, 0, 140, 60);
                }
                rows.sizeDelta = new Vector2(0, y);
            }, e => { if (wait != null) wait.text = Online.Words(e); });
        }

        // ---------------- waiting for players ----------------

        Text waitTime, waitBots;
        float waitStart;
        string waitKey = "";
        string WaitKey()
        {
            ServerMatch s = game.Server;
            if (game.Room != null) return "host" + game.Room.Mode.Id + string.Join("|", game.Room.Names());
            if (game.Wifi != null) return "guest" + (game.Wifi.Mode != null ? game.Wifi.Mode.Id : -1) + string.Join("|", game.Wifi.Names);
            return s == null ? "" : s.State + s.Search["people"].Str + s.Lobby["mode"].Str + string.Join("|", s.Lobby["names"].List.Select(n => n.Str));
        }

        void WaitingPage(RectTransform all)
        {
            Shade(all, 0.72f);
            if (waitKey == "") waitStart = Time.unscaledTime;
            waitKey = WaitKey();
            waitTime = waitBots = null;
            ServerMatch s = game.Server;
            if (game.Room != null) { RoomCard("Your Wi-Fi room", game.WifiCode, "Friends in the same Wi-Fi tap Battles, With friends, and type this number.", game.Room.Names(), game.Room.Mode, true); return; }
            if (game.Wifi != null && game.Wifi.Names.Count > 0) { RoomCard("Wi-Fi room", "", "", game.Wifi.Names, game.Wifi.Mode, false); return; }
            if (s != null && s.State == ServerMatch.Stage.Room) { RoomCard("Private room", s.Lobby["room"].Str, "Friends tap Battles, With friends, and type this code.", s.Lobby["names"].List.Select(n => n.Str).ToList(), Modes.Get(s.Lobby["mode"].Str), s.Lobby["host"].Bool); return; }

            RectTransform c = Ui.At(Ui.Card(body), 0.5f, 0.5f, 0, 0, 640, 390);
            ModeDef m = s != null ? Modes.Get(s.Mode) : null;
            bool queue = s != null && s.State == ServerMatch.Stage.Queue && m != null;
            Ui.Put(Ui.Title(c, queue ? "Looking for players" : "Connecting", 30, Ui.Gold, TextAnchor.MiddleCenter), 20, 24, 600, 46);
            if (m != null) Ui.Put(Ui.Label(c, Words.T(m.Short) + "   " + Words.T(m.Name), 22, Ui.Text, TextAnchor.MiddleCenter, true), 20, 72, 600, 32);
            if (queue)
            {
                int people = s.Search["people"].Int, seats = s.Search["seats"].Int;
                float size = Mathf.Min(40, 560f / seats - 6), x = 320 - seats * (size + 6) / 2 + 3;
                for (int i = 0; i < seats; i++) Ui.Put(Ui.Icon(c, "hero", i < people ? Ui.Good : new Color(0.25f, 0.32f, 0.43f)), x + i * (size + 6), 124, size, size);
                waitBots = Ui.Put(Ui.Label(c, "", 20, Ui.Dim, TextAnchor.MiddleCenter), 20, 176, 600, 32);
            }
            waitTime = Ui.Put(Ui.Label(c, "", 26, Ui.Dim, TextAnchor.MiddleCenter, true), 20, 214, 600, 36);
            Ui.At(ui.Button(c, "Cancel", Ui.Style.Quiet, () => { game.CancelSearch(); Open(Page.Arena); }), 0.5f, 0, 0, -26, 260, 66);
        }

        void RoomCard(string title, string code, string hint, List<string> names, ModeDef m, bool host)
        {
            m = m ?? Modes.All[2];
            RectTransform c = Ui.At(Ui.Card(body), 0.5f, 0.5f, 0, 0, 1000, 610);
            Ui.Put(Ui.Title(c, title, 30, Ui.Gold), 30, 18, 500, 46);
            if (code != "")
            {
                Ui.Put(Ui.Label(c, code, 84, Ui.Text, TextAnchor.MiddleCenter, true), 30, 72, 380, 108);
                Ui.Put(Ui.Label(c, hint, 18, Ui.Dim, TextAnchor.UpperCenter), 30, 184, 380, 70);
            }
            Ui.Put(Ui.Label(c, Words.T(m.Short) + "  " + Words.T(m.Name), 24, Ui.Text, TextAnchor.MiddleLeft, true), 30, 268, 380, 34);
            Ui.Put(Ui.Label(c, m.Text, 18, Ui.Dim, TextAnchor.UpperLeft), 30, 304, 380, 70);
            RectTransform list = Ui.Put(Ui.Inner(c), 440, 74, 530, 330);
            for (int i = 0; i < names.Count && i < 20; i++)
            {
                float x = 16 + i / 10 * 260, y = 10 + i % 10 * 31;
                Ui.Put(Ui.Icon(list, i == 0 ? "crown" : "hero", i == 0 ? Ui.Gold : Ui.Good), x, y + 4, 22, 22);
                Ui.Put(Ui.Label(list, names[i], 19, Ui.Text, TextAnchor.MiddleLeft, true), x + 32, y, 214, 30);
            }
            Ui.Put(Ui.Label(c, names.Count + " / " + m.Seats + (names.Count < m.Seats ? "   Bots take the empty places" : ""), 18, Ui.Dim, TextAnchor.MiddleRight), 440, 410, 530, 28);
            if (host)
            {
                RectTransform tabs = Ui.Put(Ui.Rect("Modes", c), 30, 450, 940, 48);
                ui.Tabs(tabs, Modes.All.Select(x => x.Short).ToArray(), m.Id, i => { game.ChangeRoom(Modes.All[i]); }, 940, 48);
                Ui.At(ui.Button(c, "Start", Ui.Style.Primary, game.StartRoom, "arena", 24), 1, 0, -30, -24, 420, 72);
            }
            else Ui.At(Ui.Label(c, "The host starts the battle.", 22, Ui.Gold, TextAnchor.MiddleCenter, true), 1, 0, -30, -30, 420, 60);
            Ui.At(ui.Button(c, "Leave room", Ui.Style.Quiet, () => { game.CancelSearch(); Open(Page.Arena); }), 0, 0, 30, -24, 260, 72);
        }

        void TickWaiting()
        {
            if (Now != Page.Waiting) { waitKey = ""; return; }
            if (WaitKey() != waitKey) { Open(Page.Waiting); return; }
            if (waitTime != null) waitTime.text = Ui.Time(Time.unscaledTime - waitStart);
            if (waitBots != null && game.Server != null) waitBots.text = Words.T("Bots take the empty places in") + " " + Mathf.CeilToInt(game.Server.SearchLeft) + " s";
        }

        // ---------------- arsenal ----------------

        bool arenaKit;
        int gunPick = -1;

        void KitSwitch()
        {
            RectTransform t = Ui.At(Ui.Rect("Kit", body), 0, 1, 16, 78, 340, 46);
            ui.Tabs(t, new[] { "For missions", "For battles" }, arenaKit ? 1 : 0, i => { arenaKit = i == 1; gunPick = -1; Loadout l = arenaKit ? P.Arena : P.Loadout; game.ShowGuns(l.Gun, l.Side); Open(Page.Hero); }, 340, 46);
            RectTransform hint = Ui.At(Ui.Box(body, new Color(0.06f, 0.09f, 0.15f, 0.93f), Color.clear, false), 0, 1, 16, 130, 400, 32);
            Ui.Fill(Ui.Label(hint, arenaKit ? "Everything is open, everybody is equally strong." : "Your level, your gear, your forged guns.", 17, Ui.Dim, TextAnchor.MiddleCenter), 10, 0, 10, 2);
        }

        void HeroGuns(RectTransform c)
        {
            Loadout now = arenaKit ? P.Arena : P.Loadout;
            if (gunPick < 0) gunPick = now.Gun;
            for (int i = 0; i < 2; i++)
            {
                GunDef g = Guns.Get(i == 0 ? now.Gun : now.Side);
                RectTransform s = Ui.Put(Ui.Box(c, Ui.Raised, g.Id == gunPick ? Ui.Gold : new Color(0.4f, 0.5f, 0.65f, 0.5f)), 18 + i * 348, 74, 336, 92);
                Ui.Put(Gun(s, g.Id, 1), 12, 10, 140, 70);
                Ui.Put(Ui.Label(s, i == 0 ? "Main gun" : "Light weapon", 16, Ui.Dim), 164, 12, 160, 22);
                Ui.Put(Ui.Label(s, g.Name, 22, Ui.Text, TextAnchor.MiddleLeft, true), 164, 34, 166, 28);
                if (!arenaKit && P.GunRank(g.Id) > 0) Ui.Put(Ui.Label(s, "Forged +" + P.GunRank(g.Id), 16, Ui.Gold), 164, 62, 160, 22);
                ui.Press(s.GetComponent<Image>(), () => { gunPick = g.Id; Open(Now); });
            }
            GunGrid(c, 178, now);
            GunBox(Ui.Put(Ui.Inner(c), 18, 384, 684, 232), Guns.Get(gunPick), now, arenaKit);
        }

        static Image Gun(Transform parent, int id, float bright) { Image i = Ui.Image(parent, GunArt.Picture(id), new Color(bright, bright, bright, 1)); i.preserveAspect = true; return i; }

        void GunGrid(RectTransform c, float y, Loadout now)
        {
            for (int i = 0; i < Guns.All.Length; i++)
            {
                GunDef g = Guns.All[i];
                bool own = arenaKit || P.OwnsGun(g.Id), used = now.Gun == g.Id || now.Side == g.Id;
                RectTransform t = Ui.Put(Ui.Box(c, own ? Ui.Raised : new Color(0.08f, 0.12f, 0.19f), g.Id == gunPick ? Color.white : used ? Ui.Gold : Color.clear), 18 + i % 6 * 115, y + i / 6 * 99, 109, 93);
                Ui.Put(Gun(t, g.Id, own ? 1 : 0.45f), 8, 8, 93, 46);
                Ui.Put(Ui.Label(t, g.Name, 15, own ? Ui.Text : Ui.Dim, TextAnchor.MiddleCenter, true), 2, 56, 105, 20);
                Ui.Put(Ui.Label(t, own ? (g.Side ? "light" : "") : P.Hero.Level < g.Level ? "Level " + g.Level : g.Price + " gold", 13, own ? Ui.Dim : P.Hero.Level < g.Level ? Ui.Bad : Ui.Gold, TextAnchor.MiddleCenter), 2, 74, 105, 16);
                if (used) Ui.At(Ui.Icon(t, "check", Ui.Good), 1, 1, -4, 4, 20, 20);
                ui.Press(t.GetComponent<Image>(), () => { gunPick = g.Id; Open(Now); });
            }
        }

        void GunBox(RectTransform b, GunDef g, Loadout now, bool arena)
        {
            bool own = arena || P.OwnsGun(g.Id), used = now.Gun == g.Id || now.Side == g.Id;
            Color glow = GunArt.Glow(g.Id);
            Ui.Put(Ui.Image(b, Art.Glow, new Color(glow.r, glow.g, glow.b, 0.35f)), -10, -10, 240, 170);
            Ui.Put(Gun(b, g.Id, 1), 14, 22, 196, 98);
            Ui.Put(Ui.Label(b, g.Name, 26, Ui.Gold, TextAnchor.MiddleLeft, true), 226, 8, 250, 34);
            Ui.Put(Ui.Label(b, g.Text, 18, Ui.Text, TextAnchor.UpperLeft), 226, 42, 444, 48);
            string[] names = { "Power", "Fire rate", "Range", "Handling" };
            float[] values = { g.ShowPower, g.ShowRate, g.ShowRange, g.ShowHandling };
            for (int i = 0; i < 4; i++)
            {
                float x = 226 + i % 2 * 226, y = 92 + i / 2 * 30;
                Ui.Put(Ui.Label(b, names[i], 17, Ui.Dim), x, y, 90, 26);
                Ui.Meter m = Ui.Bar(b, glow); Ui.Put(m.Root, x + 84, y + 7, 126, 13); m.Set(values[i], true);
            }
            int rank = arena ? 0 : P.GunRank(g.Id);
            string shot = (g.Damage * Guns.RankPower(rank)).ToString("0.#") + (g.Pellets > 1 ? " x " + g.Pellets : "");
            Ui.Put(Ui.Label(b, "Damage " + shot + "    " + (g.Magazine > 0 ? g.Magazine + " rounds    Reload " + g.Reload.ToString("0.#") + " s    " : "") + "Range " + g.Range.ToString("0.#") + " m", 17, Ui.Dim), 18, 146, 640, 26);
            if (!own)
            {
                Button buy = Ui.Put(ui.Button(b, P.Hero.Level < g.Level ? "Opens at level " + g.Level : "Buy  " + g.Price + " gold", Ui.Style.Primary, () => { if (P.BuyGun(g.Id)) { P.EquipGun(g.Id); game.Save(); game.Sounds.Play(game.Sounds.Ready); game.ShowGuns(P.Loadout.Gun, P.Loadout.Side); Toast(g.Name + " is yours."); } Open(Now); }, null, 20), 18, 176, 316, 48);
                Ui.Enable(buy, P.Hero.Level >= g.Level && P.Gold >= g.Price);
                Ui.Put(Ui.Label(b, "In battles you can use it already.", 17, Ui.Dim), 350, 176, 320, 48);
                return;
            }
            Button take = Ui.Put(ui.Button(b, used ? "In your hands" : "Take it", Ui.Style.Primary, () => { if (arena ? P.EquipArenaGun(g.Id) : P.EquipGun(g.Id)) { game.Save(); game.Sounds.Play(game.Sounds.Swap); Loadout l = arena ? P.Arena : P.Loadout; game.ShowGuns(l.Gun, l.Side); } Open(Now); }, null, 20), 18, 176, 220, 48);
            Ui.Enable(take, !used);
            if (arena) { Ui.Put(Ui.Label(b, "In battles every gun is open and equally strong for everybody.", 17, Ui.Dim), 256, 176, 414, 48); return; }
            bool max = rank >= Guns.MaxRank;
            Button forge = Ui.Put(ui.Button(b, max ? "Fully forged" : "Forge +" + (rank + 1) + "   " + Guns.RankGold(rank) + " gold, " + Guns.RankIron(rank) + " iron", Ui.Style.Normal, () => { if (P.ForgeGun(g.Id)) { game.Save(); game.Sounds.Play(game.Sounds.Hit, 0.5f); } Open(Now); }, null, 19), 254, 176, 412, 48);
            Ui.Enable(forge, !max && P.Gold >= Guns.RankGold(rank) && P.Iron >= Guns.RankIron(rank));
        }

        // ---------------- scoreboard and results ----------------

        public class BattleOutcome
        {
            public string Title, Text = "", Again, Ladder = "", Note = "";
            public bool Good;
            public int Rating, Change, Level, LevelBefore;
            public float XpFrom, XpTo;
            public Reward Reward;
            public BattleInfo Info;
            public Duel Duel;
            public bool[] Bots;
            public int[] Points;
            public Action Next, Lobby;
        }

        // Every player with takedowns, falls, assists and rune traps. Two teams stand side by side. Returns the height.
        float Board(RectTransform c, float x, float y, float w, BattleInfo info, Duel d, bool[] bots, Func<int, int> points, float row)
        {
            bool two = info.Mode.TwoSides;
            int most = -1, best = -1;
            for (int i = 0; i < bots.Length; i++) if (points(i) > most) { most = points(i); best = i; }
            float half = two ? (w - 14) / 2 : w, deep = 0;
            for (int t = 0; t < (two ? 2 : 1); t++)
            {
                float left = x + t * (half + 14), top = y;
                string[] head = { "Takedowns", "Falls", "Assists", "Traps", "Points" };
                float[] at = { 262, 212, 160, 108, 50 };
                string[] small = { "K", "D", "A", "T", "P" };
                bool narrow = half < 620;
                Ui.Put(Ui.Label(c, two ? (t == 0 ? "Your team" : "Enemy team") : info.Mode.Rule == Rule.Raid ? "Your team" : "Heroes", 18, t == 0 ? MatchHud.Blue : MatchHud.Red, TextAnchor.MiddleLeft, true), left + 8, top, 200, 26);
                for (int i = 0; i < 5; i++) Ui.Put(Ui.Label(c, narrow ? small[i] : head[i], 15, Ui.Dim, TextAnchor.MiddleCenter), left + half - (narrow ? at[i] : at[i] * 1.75f) - 44, top, 88, 26);
                top += 26;
                int team = t;
                foreach (int n in Enumerable.Range(0, bots.Length).Where(k => d.Find(k) != null && (!two || d.Find(k).Team == team)).OrderByDescending(points))
                {
                    Fighter f = d.Find(n);
                    RectTransform r = Ui.Put(Ui.Box(c, n == 0 ? new Color(0.35f, 0.29f, 0.14f) : new Color(0.13f, 0.19f, 0.29f, 0.95f), Color.clear, false), left, top, half, row - 3);
                    Ui.Put(Ui.Icon(r, f.Class.Name, Effects.ColorOf(f.Class.Abilities[0].Effect)), 8, (row - 25) / 2, 22, 22);
                    Text name = Ui.Put(Ui.Label(r, info.NameOf(n), 18, n == 0 ? Ui.Gold : Ui.Text, TextAnchor.MiddleLeft, true), 38, 0, 130, row - 3);
                    name.horizontalOverflow = HorizontalWrapMode.Overflow;
                    // Nobody has to guess who is real.
                    if (bots[n]) Ui.Put(Ui.Label(r, "BOT", 12, Ui.Dim, TextAnchor.MiddleLeft, true), 140, 0, 34, row - 3);
                    if (n == best && most > 0) Ui.Put(Ui.Icon(r, "star", Ui.Gold), 172, (row - 21) / 2, 18, 18);
                    int[] v = { f.Kills, f.Deaths, f.Assists, f.Traps, points(n) };
                    for (int i = 0; i < 5; i++) Ui.Put(Ui.Label(r, v[i].ToString(), 18, i == 4 ? Ui.Gold : Ui.Text, TextAnchor.MiddleCenter, true), half - (narrow ? at[i] : at[i] * 1.75f) - 34, 0, 68, row - 3);
                    top += row;
                }
                deep = Mathf.Max(deep, top - y);
            }
            return deep;
        }

        public void ShowBoard(BattleInfo info, Duel d, bool[] bots, Guest guest)
        {
            RectTransform c = Popup(1060, 470);
            Ui.Put(Ui.Title(c, info.Mode.Name, 26, Ui.Gold, TextAnchor.MiddleCenter), 20, 10, 1020, 40);
            float h = Board(c, 20, 54, 1020, info, d, bots, i => guest != null && i < guest.Points.Length ? guest.Points[i] : d.Find(i) != null ? Battle.Points(d.Find(i)) : 0, 32);
            c.sizeDelta = new Vector2(1060, h + 142);
            Ui.At(ui.Button(c, "Back to the fight", Ui.Style.Primary, ClosePopup, null, 20), 0.5f, 0, 0, -18, 300, 56);
        }

        Text ratingText;
        BattleOutcome battle;
        public void BattleResult(BattleOutcome o)
        {
            battle = o;
            outcome = new Outcome { Level = o.Level, LevelBefore = o.LevelBefore, XpFrom = o.XpFrom, XpTo = o.XpTo };
            resultAge = 0;
            resultStars.Clear();
            counters.Clear();
            ratingText = null;
            RectTransform c = Popup(1080, 660);
            Text title = Ui.Put(Ui.Title(c, o.Title, 46, o.Good ? Ui.Gold : Ui.Bad, TextAnchor.MiddleCenter), 340, 8, 400, 62);
            title.name = "Outcome";
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            ModeDef m = o.Info.Mode;
            Ui.Put(Ui.Label(c, m.Short + "   " + o.Info.Map.Name + "   " + Ui.Time(o.Duel.Time), 18, Ui.Dim), 26, 18, 320, 40);
            if (m.TwoSides) Ui.Put(Ui.Label(c, (int)o.Info.Score[0] + " : " + (int)o.Info.Score[1], 32, Ui.Text, TextAnchor.MiddleRight, true), 740, 14, 314, 48);
            float row = m.Size > 5 ? 29 : m.Size == 1 && m.TwoSides ? 44 : 38;
            float y = 74 + Board(c, 22, 74, 1036, o.Info, o.Duel, o.Bots, i => o.Points[i], row);

            // Rating on the left, rewards on the right.
            float low = Mathf.Max(y + 10, 430);
            RectTransform a = Ui.Put(Ui.Inner(c), 22, low, 400, 128), b = Ui.Put(Ui.Inner(c), 436, low, 622, 128);
            if (o.Ladder != "")
            {
                int division = Scoring.Division(o.Rating);
                RectTransform badge = Ui.Put(Ui.Rect("Badge", a), 18, 20, 86, 86);
                Ui.Fill(Ui.Image(badge, Art.Glow, new Color(1, 1, 1, 0.2f)), -14, -14, -14, -14);
                Ui.Fill(Ui.Icon(badge, "Guardian", Look.Rgb(Scoring.DivisionColor[division])));
                Ui.Put(Ui.Label(a, o.Ladder, 17, Ui.Dim), 124, 14, 260, 24);
                ratingText = Ui.Put(Ui.Label(a, "", 32, Ui.Text, TextAnchor.MiddleLeft, true), 124, 36, 130, 44);
                Ui.Put(Ui.Label(a, (o.Change >= 0 ? "+" : "") + o.Change, 26, o.Change > 0 ? Ui.Good : o.Change < 0 ? Ui.Bad : Ui.Dim, TextAnchor.MiddleLeft, true), 250, 38, 120, 40);
                Ui.Put(Ui.Label(a, Scoring.Divisions[division], 19, Look.Rgb(Scoring.DivisionColor[division]), TextAnchor.MiddleLeft, true), 124, 84, 260, 28);
            }
            else Ui.Fill(Ui.Label(a, o.Note != "" ? o.Note : m.Rule == Rule.Raid ? "Raids have no rating. They are for treasure." : "", 19, Ui.Dim, TextAnchor.MiddleCenter), 24, 0, 24, 0);
            string[] icons = { "gold", "iron", "dust" };
            int[] n = { o.Reward.Gold, o.Reward.Iron, o.Reward.Dust };
            Color[] colors = { Ui.Gold, new Color(0.75f, 0.8f, 0.88f), new Color(0.7f, 0.55f, 1f) };
            for (int i = 0; i < 3; i++)
            {
                Ui.Put(Ui.Icon(b, icons[i], colors[i]), 22 + i * 130, 16, 38, 38);
                Text v = Ui.Put(Ui.Label(b, "0", 24, Ui.Text, TextAnchor.MiddleLeft, true), 68 + i * 130, 14, 80, 42);
                counters.Add(new KeyValuePair<Text, int>(v, n[i]));
            }
            Ui.Put(Ui.Label(b, "+" + o.Reward.Xp + " XP", 22, Ui.Good, TextAnchor.MiddleRight, true), 440, 14, 160, 42);
            resultXp = Ui.Bar(b, Ui.Gold); Ui.Put(resultXp.Root, 20, 64, 582, 16); resultXp.Set(o.XpFrom, true);
            Ui.Put(Ui.Label(b, o.Text != "" ? o.Text : "Level " + o.Level, 18, o.Text != "" ? Ui.Gold : Ui.Dim), 22, 88, 580, 30);

            Ui.At(ui.Button(c, "Lobby", Ui.Style.Quiet, () => { resultAge = -1; ClosePopup(); o.Lobby(); }), 0, 0, 24, -20, 330, 68);
            Ui.At(ui.Button(c, o.Again, Ui.Style.Primary, () => { resultAge = -1; ClosePopup(); o.Next(); }, null, 24), 1, 0, -24, -20, 420, 68);
        }

        void TickBattleResult(float k) { if (ratingText != null && battle != null) ratingText.text = Mathf.RoundToInt(battle.Rating - battle.Change * (1 - k)).ToString(); }
    }
}
