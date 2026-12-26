using System;
using System.Collections.Generic;
using System.Linq;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RuneTrap
{
    // Tasks, ranking, settings and the results.
    public partial class Screens
    {
        // ---------------- tasks ----------------

        void TasksPage(RectTransform r)
        {
            float w = W - 36; ui.Tabs(Ui.Put(Ui.Rect("Tabs", r), 18, 0, w, 50), new[] { "Today", "This week", "Career" }, TabNow, Tab, w, 48);
            int list = TabNow, today = GameMain.Today; float top = 62;
            if (list == 0)
            {
                // seven days, seven gifts
                RectTransform d = Ui.Put(Ui.Box(r, Glass, Color.clear, false), 18, top, w, 132); int step = P.LoginStep(today); bool can = P.CanLogin(today); float dw = (w - 24 - 6 * 8 - 220) / 7;
                for (int i = 0; i < 7; i++)
                {
                    bool done = i < step || !can && i == step, now = can && i == step; RectTransform t = Ui.Put(Ui.Box(d, now ? new Color(0.28f, 0.18f, 0.06f) : new Color(0.12f, 0.15f, 0.19f, done ? 0.5f : 1), now ? Ui.Gold : Color.clear, false), 12 + i * (dw + 8), 10, dw, 112);
                    Ui.At(Ui.Label(t, "Day " + (i + 1), 16, Ui.Dim, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 6, dw, 20); Ui.At(Ui.Icon(t, done ? "check" : i == 6 ? "gift" : i == 3 ? "boost" : "coins", done ? Ui.Good : Ui.Gold), 0.5f, 0.5f, 0, -2, 42, 42); Ui.At(Ui.Label(t, Profile.LoginGold[i].ToString(), 19, done ? Ui.Dim : Color.white, TextAnchor.MiddleCenter, true), 0.5f, 0, 0, -6, dw, 24);
                }
                Button b = ui.Button(d, can ? "Take gift" : "Tomorrow", can ? Ui.Style.Primary : Ui.Style.Quiet, () => { Reward g = P.Login(today); game.Save(); Got(g); Open(Page.Tasks); }, "gift", 21); Ui.At(b, 1, 0.5f, -14, 0, 196, 66); Ui.Enable(b, can); top += 144;
            }
            RectTransform c = Scroll(r, 18, top, 18, 14); int count = list == 2 ? Goal.Career.Length : 3; float h = 84;
            var order = Enumerable.Range(0, count).OrderBy(i => P.Ready(list, i) ? 0 : P.Claimed(list, i) ? 2 : 1).ToArray();
            for (int k = 0; k < count; k++)
            {
                int i = order[k]; Goal g = P.GoalOf(list, i); int at = P.Progress(list, i); bool ready = P.Ready(list, i), done = P.Claimed(list, i);
                RectTransform t = Ui.Put(Ui.Box(c, new Color(0.10f, 0.13f, 0.165f, done ? 0.45f : 0.95f), ready ? Ui.Gold : Color.clear, false), 0, k * (h + 8), w, h);
                Ui.Put(Ui.Icon(t, g.Icon, done ? Ui.Dim : Ui.Gold), 18, 16, 52, 52); Ui.Put(Ui.Title(t, g.Text, 28, done ? Ui.Dim : Color.white), 90, 8, w * 0.4f, 38);
                Ui.Meter m = Ui.Bar(t, done ? Ui.Dim : Ui.Gold); Ui.Put(m.Root, 90, 52, w * 0.38f, 16); m.Set(at / (float)g.Amount, true); Ui.Put(Ui.Label(t, Num(at) + " / " + Num(g.Amount), 18, Ui.Text, TextAnchor.MiddleLeft, true), 104 + w * 0.38f, 46, 170, 28);
                float x = -210; if (g.Item >= 0) { Ui.At(Ui.Label(t, "\"" + Cosmetics.Get(g.Item).Name + "\"", 18, RarityColor(Cosmetics.Get(g.Item)), TextAnchor.MiddleRight, true), 1, 0.5f, x, 18, 200, 26); }
                if (g.Xp > 0) { Ui.At(Ui.Label(t, "+" + g.Xp + " XP", 20, Ui.Mana, TextAnchor.MiddleRight, true), 1, 0.5f, x, 0, 100, 40); x -= 106; }
                Ui.At(Ui.Label(t, "+" + Num(g.Gold), 20, Ui.Gold, TextAnchor.MiddleRight, true), 1, 0.5f, x, g.Item >= 0 ? -12 : 0, 80, 40); Ui.At(Ui.Icon(t, "coins", Ui.Gold), 1, 0.5f, x - 82, g.Item >= 0 ? -12 : 0, 24, 24);
                if (done) Ui.At(Ui.Icon(t, "check", Ui.Good), 1, 0.5f, -80, 0, 44, 44);
                else { Button b = ui.Button(t, ready ? "Take" : Mathf.FloorToInt(100f * at / g.Amount) + "%", ready ? Ui.Style.Primary : Ui.Style.Quiet, () => { Reward q = P.Claim(list, i); game.Save(); Got(q); Open(Page.Tasks); }, null, 21); Ui.At(b, 1, 0.5f, -16, 0, 176, 58); Ui.Enable(b, ready); }
            }
            Tall(c, count * (h + 8) + 34);
            if (list < 2) Ui.Put(Ui.Label(c, "New tasks in " + Ui.Left(list == 0 ? Ranks.End(Period.Day, Utc) - Utc : Ranks.End(Period.Week, Utc) - Utc), 17, Ui.Dim, TextAnchor.MiddleCenter), 0, count * (h + 8), w, 28);
        }

        void Got(Reward r)
        {
            if (r == null) return; game.Sounds.Play(game.Sounds.Pickup);
            Toast("+" + r.Gold + " gold" + (r.Xp > 0 ? "   +" + r.Xp + " XP" : "") + (r.LevelAfter > r.LevelBefore ? "   Level " + r.LevelAfter + "!" : "") + (r.News.Count > 0 ? "   " + string.Join(", ", r.News.ToArray()) : ""));
        }

        // ---------------- ranking: today, this week, this month, season ----------------

        static readonly string[] periods = { "day", "week", "month", "season" };
        string rankMode = "all"; string asked = "";

        void RankingPage(RectTransform r)
        {
            int t = TabNow; bool season = t == 3; float side = 356, w = W - 36 - side - 14; DateTime now = Utc;
            ui.Tabs(Ui.Put(Ui.Rect("Tabs", r), 18, 0, w, 50), new[] { "Today", "This week", "This month", "Season" }, t, n => { asked = ""; if (n == 3 && rankMode == "all") rankMode = Chosen.Key; Tab(n); }, w, 48);
            // one ranking for everything and one per mode
            var modes = new List<string>(); if (!season) modes.Add("all"); foreach (ModeDef m in Modes.All) if (m.Ladder) modes.Add(m.Key); if (!modes.Contains(rankMode)) rankMode = modes[0]; float mw = (w - (modes.Count - 1) * 6) / modes.Count;
            for (int i = 0; i < modes.Count; i++) { string key = modes[i]; ModeDef m = Modes.Get(key); bool on = key == rankMode; RectTransform b = Ui.Put(Tile(r, on, () => { rankMode = key; asked = ""; scrolled.Remove(Page.Ranking); scroll = null; Open(Page.Ranking); }), 18 + i * (mw + 6), 56, mw, 44); Ui.At(Ui.Icon(b, m == null ? "star" : m.Icon, on ? Ui.Gold : Ui.Dim), 0, 0.5f, 12, 0, 26, 26); Text l = Ui.Label(b, m == null ? "All modes" : m.Rule == Rule.Bomb ? "Bomb" : m.Short, 18, on ? Color.white : Ui.Dim, TextAnchor.MiddleLeft, true); Ui.Fill(l, 46, 0, 4, 0); }

            string id = periods[t] + "." + rankMode; Js table; Net.Tables.TryGetValue(id, out table);
            if (Net.SignedIn && asked != id) { asked = id; Net.Table(periods[t], rankMode); }
            // heads
            string[] head = season ? new[] { "RATING", "WINS", "MATCHES" } : new[] { "POINTS", "KILLS", "K/D", "WINS" }; float x0 = w - 14 - head.Length * 104, ty = 106;
            Ui.Put(Ui.Label(r, "PLAYER", 15, Ui.Dim, TextAnchor.MiddleLeft, true), 18 + 150, ty, 200, 24); for (int i = 0; i < head.Length; i++) Ui.Put(Ui.Label(r, head[i], 15, Ui.Dim, TextAnchor.MiddleRight, true), 18 + x0 + i * 104, ty, 100, 24);
            RectTransform c = Scroll(r, 18, ty + 26, 18 + side + 14, 78); List<Js> rows = table != null ? table["rows"].List : new List<Js>(); Js me = table != null ? table["me"] : Js.Read("null");
            for (int i = 0; i < rows.Count; i++) RankRow(Ui.Put(Ui.Rect("Row", c), 0, i * 58, w, 54), rows[i], season, w, x0, head.Length, !me.Empty && rows[i]["place"].Int == me["place"].Int && rows[i]["name"].Str == me["name"].Str);
            Tall(c, rows.Count * 58);
            if (rows.Count == 0) Ui.Fill(Ui.Label(scroll.transform, !Net.SignedIn ? (Net.Configured ? "Not connected. The ranking comes from the server." : "The ranking needs the game server. It lists only real players and real matches.") : table == null ? "Loading..." : "Nobody has played yet. Be the first!", 22, Ui.Dim, TextAnchor.MiddleCenter), 40, 0, 40, 0);
            RectTransform own = Ui.At(Ui.Rect("Me", r), 0, 0, 18, -14, w, 58);
            if (!me.Empty) RankRow(own, me, season, w, x0, head.Length, true); else { Ui.Fill(Ui.Image(own, Art.PanelSprite, new Color(0.30f, 0.19f, 0.06f, 0.9f))); Ui.Fill(Ui.Label(own, season ? "Play " + Scoring.Placements + " matches in this mode to enter the season ranking." : "Finish an online match to enter this ranking.", 19, Color.white, TextAnchor.MiddleCenter, true)); }

            // right side: time, rewards, event
            RectTransform s = Ui.At(Ui.Box(r, Glass, new Color(1, 1, 1, 0.10f)), 1, 1, -18, 0, side, H - 92); float y = 14; Period p = (Period)Mathf.Min(2, t);
            DateTime end = season ? Net.SeasonInfo["endsAt"].Date : Ranks.End(p, now); Ui.Put(Ui.Label(s, "ENDS IN", 15, Ui.Dim, TextAnchor.MiddleLeft, true), 20, y, 200, 20); Ui.Put(Ui.Title(s, season && Net.SeasonInfo.Empty ? "-" : Ui.Left(end - now), 38, Color.white), 20, y + 16, 300, 46); y += 72;
            Ui.Put(Ui.Label(s, "REWARDS", 15, Ui.Gold, TextAnchor.MiddleLeft, true), 20, y, 200, 20); y += 24;
            if (!season) foreach (PeriodReward q in Ranks.Rewards[t]) { Ui.Put(Ui.Label(s, q.From == q.To ? "Place " + q.From : "Place " + q.From + "-" + q.To, 19, Color.white, TextAnchor.MiddleLeft, true), 20, y, 130, 30); Ui.Put(Ui.Label(s, Num(q.Gold), 19, Ui.Gold, TextAnchor.MiddleRight, true), 140, y, 90, 30); Ui.Put(Ui.Icon(s, "coins", Ui.Gold), 234, y + 5, 20, 20); if (q.Runes > 0) { Ui.Put(Ui.Label(s, q.Runes.ToString(), 19, Ui.Mana, TextAnchor.MiddleRight, true), 254, y, 50, 30); Ui.Put(Ui.Icon(s, "rune", Ui.Mana), 308, y + 5, 20, 20); } y += 32; }
            else for (int i = Scoring.Divisions.Length - 1; i >= 0; i--) { Ui.Put(Ui.Icon(s, "medal", Look.Rgb(Scoring.DivisionColor[i])), 20, y + 2, 24, 24); Ui.Put(Ui.Label(s, Scoring.Divisions[i], 18, Look.Rgb(Scoring.DivisionColor[i]), TextAnchor.MiddleLeft, true), 54, y, 140, 28); Ui.Put(Ui.Label(s, i == 0 ? "" : (800 + i * 200) + "+", 17, Ui.Dim, TextAnchor.MiddleRight, true), 180, y, 74, 28); Ui.Put(Ui.Label(s, Scoring.SeasonRunes(i).ToString(), 18, Ui.Mana, TextAnchor.MiddleRight, true), 254, y, 50, 28); Ui.Put(Ui.Icon(s, "rune", Ui.Mana), 308, y + 4, 20, 20); y += 30; }
            y += 14; Line(s, 20, y, side - 40, new Color(1, 1, 1, 0.14f)); y += 12; Ui.Put(Ui.Label(s, "EVENTS", 15, Ui.Gold, TextAnchor.MiddleLeft, true), 20, y, 200, 20); y += 24;
            for (int i = 0; i < 3 && y < H - 92 - 62; i++)
            {
                DateTime day = now.AddDays(i); EventDef e = Events.On(day); RectTransform b = Ui.Put(Ui.Box(s, i == 0 ? new Color(0.28f, 0.18f, 0.06f, 0.95f) : new Color(1, 1, 1, 0.05f), i == 0 ? Ui.Gold : Color.clear, false), 14, y, side - 28, i == 0 ? 82 : 46);
                Ui.Put(Ui.Icon(b, e.Icon, i == 0 ? Ui.Gold : Ui.Dim), 12, i == 0 ? 18 : 9, i == 0 ? 44 : 28, i == 0 ? 44 : 28);
                if (i == 0) { Ui.Put(Ui.Title(b, e.Name, 25, Color.white), 68, 4, 240, 32); Ui.Put(Ui.Label(b, e.Text, 15, Ui.Text, TextAnchor.UpperLeft), 68, 36, side - 110, 40); } else { Ui.Put(Ui.Label(b, e.Name, 18, Ui.Text, TextAnchor.MiddleLeft, true), 52, 0, 180, 46); Ui.At(Ui.Label(b, i == 1 ? "Tomorrow" : day.DayOfWeek.ToString(), 15, Ui.Dim, TextAnchor.MiddleRight), 1, 1, -12, 0, 100, 46); }
                y += i == 0 ? 90 : 52;
            }
        }

        void RankRow(RectTransform t, Js q, bool season, float w, float x0, int columns, bool mine)
        {
            int place = q["place"].Int; float h = t.sizeDelta.y; Color medal = place == 1 ? Look.Rgb(0xFFD35A) : place == 2 ? Look.Rgb(0xD5DEE8) : place == 3 ? Look.Rgb(0xD9935A) : Ui.Dim;
            Ui.Fill(Ui.Image(t, Art.PanelSprite, mine ? new Color(0.34f, 0.21f, 0.06f, 0.96f) : new Color(0.10f, 0.13f, 0.165f, place % 2 == 0 ? 0.7f : 0.92f)));
            if (place <= 3) Ui.Put(Ui.Icon(t, "medal", medal), 12, (h - 34) / 2, 34, 34); Ui.Put(Ui.Title(t, place.ToString(), 28, medal, TextAnchor.MiddleCenter), place <= 3 ? 40 : 14, 0, 50, h);
            RectTransform pic = Ui.Put(Ui.Rect("Face", t), 98, 4, 40, h - 8); pic.gameObject.AddComponent<RectMask2D>(); Man m = Men.Get(q["man"].Int) ?? Men.All[Men.Starter]; Ui.At(Ui.Image(pic, Art.Portrait(m.Key), Color.white), 0.5f, 1, 0, 0, 44, 51);
            Ui.Put(Ui.Label(t, q["name"].Str, 22, Color.white, TextAnchor.MiddleLeft, true), 150, 0, x0 - 160, h);
            int d = q["deaths"].Int, k = q["kills"].Int; string[] v = season ? new[] { q["points"].Int.ToString(), q["wins"].Int.ToString(), q["matches"].Int.ToString() } : new[] { Num(q["points"].Num), Num(k), (k / (float)Mathf.Max(1, d)).ToString("0.0"), q["wins"].Int.ToString() };
            for (int i = 0; i < columns; i++) Ui.Put(Ui.Label(t, v[i], 21, i == 0 ? season ? Look.Rgb(Scoring.DivisionColor[Scoring.Division(q["points"].Int)]) : Ui.Gold : Ui.Text, TextAnchor.MiddleRight, true), x0 + i * 104, 0, 100, h);
        }

        // ---------------- settings ----------------

        void SettingsPage(RectTransform r)
        {
            float w = W - 36; ui.Tabs(Ui.Put(Ui.Rect("Tabs", r), 18, 0, w, 50), new[] { "Controls", "Crosshair", "Picture and sound", "Account" }, TabNow, Tab, w, 48);
            RectTransform a = Ui.Put(Ui.Box(r, Glass, Color.clear, false), 18, 62, (w - 14) / 2, H - 78 - 76), b = Ui.Put(Ui.Box(r, Glass, Color.clear, false), 18 + (w + 14) / 2, 62, (w - 14) / 2, H - 78 - 76); float cw = (w - 14) / 2 - 60;
            Action again = () => Open(Page.Settings);
            if (TabNow == 0)
            {
                Slide(a, 20, "Turning speed", Settings.CameraSpeed, 0.3f, 2.5f, v => Settings.CameraSpeed = v, cw); Slide(a, 74, "Turning speed while aiming", Settings.AimSpeed, 0.2f, 1.5f, v => Settings.AimSpeed = v, cw); Slide(a, 128, "Button size", Settings.ButtonSize, 0.75f, 1.3f, v => Settings.ButtonSize = v, cw); Slide(a, 182, "Stick dead zone", Settings.Dead, 0.02f, 0.35f, v => Settings.Dead = v, cw);
                Switch(a, 246, "Shoot by itself when an enemy is under the crosshair", Settings.AutoFire, v => { Settings.AutoFire = v; again(); }, cw); Switch(a, 302, "Slower turning over an enemy", Settings.Help, v => { Settings.Help = v; again(); }, cw); Switch(a, 358, "Left-handed: walk with the right thumb", Settings.LeftHanded, v => { Settings.LeftHanded = v; again(); }, cw); Switch(a, 414, "Camera closer to the soldier", Settings.Near, v => { Settings.Near = v; again(); }, cw);
                Ui.Put(Ui.Title(b, "COMPUTER AND CONTROLLER", 28, Ui.Gold), 30, 14, cw, 38);
                string[] k = { "Walk", "WASD, arrows  /  left stick", "Look", "Mouse  /  right stick", "Shoot, aim", "Mouse buttons  /  triggers", "Jump", "Space  /  A", "Kneel, lie down", "C, X  /  B", "Reload", "R  /  X", "Weapons", "1 2 3, wheel  /  Y", "Grenade, knife", "G, V  /  right stick press", "Skill, medkit", "F, H  /  LB", "Sprint", "Shift  /  left stick press", "Bomb", "Hold E  /  hold X" };
                for (int i = 0; i < k.Length; i += 2) { Ui.Put(Ui.Label(b, k[i], 19, Ui.Dim), 30, 58 + i * 20, cw * 0.4f, 34); Ui.Put(Ui.Label(b, k[i + 1], 19, Ui.Text, TextAnchor.MiddleRight, true), 30 + cw * 0.36f, 58 + i * 20, cw * 0.64f, 34); }
            }
            else if (TabNow == 1)
            {
                Ui.Put(Ui.Title(a, "SHAPE", 28, Ui.Gold), 30, 14, 300, 38); float s = Mathf.Min(110, (cw - 30) / 4);
                for (int i = 0; i < Art.Crosshairs; i++) { int n = i; RectTransform t = Ui.Put(Tile(a, Settings.Cross == i, () => { Settings.Cross = n; PlayerPrefs.Save(); again(); }), 30 + i % 4 * (s + 10), 58 + i / 4 * (s + 10), s, s); Cross(t, i, Look.Rgb(Hud.CrossColors[Mathf.Clamp(Settings.CrossColor, 0, 5)])); }
                Ui.Put(Ui.Title(b, "COLOUR", 28, Ui.Gold), 30, 14, 300, 38);
                for (int i = 0; i < Hud.CrossColors.Length; i++) { int n = i; RectTransform t = Ui.Put(Tile(b, Settings.CrossColor == i, () => { Settings.CrossColor = n; PlayerPrefs.Save(); again(); }), 30 + i * 78, 58, 68, 68); Ui.At(Ui.Image(t, Art.Disc, Look.Rgb(Hud.CrossColors[i])), 0.5f, 0.5f, 0, 0, 36, 36); }
                RectTransform see = Ui.Put(Ui.Rect("Look", b), 30, 146, cw, H - 78 - 76 - 176); see.gameObject.AddComponent<RectMask2D>(); Sprite map = Art.Map(0); if (map != null) { float iw = Mathf.Max(cw, (H - 330) * 16 / 9f); Ui.At(Ui.Image(see, map, Color.white), 0.5f, 0.5f, 0, 0, iw, iw * 9 / 16f); } else Ui.Fill(Ui.Image(see, Art.Square, new Color(0.4f, 0.42f, 0.4f))); RectTransform mid = Ui.At(Ui.Rect("Cross", see), 0.5f, 0.5f, 0, 0, 110, 110); Cross(mid, Settings.Cross, Look.Rgb(Hud.CrossColors[Mathf.Clamp(Settings.CrossColor, 0, 5)]));
            }
            else if (TabNow == 2)
            {
                Ui.Put(Ui.Title(a, "PICTURE", 28, Ui.Gold), 30, 14, 300, 38); string[] q = { "Automatic", "Low", "Medium", "High", "Ultra" };
                for (int i = 0; i < 5; i++) { int n = i; Ui.Put(ui.Button(a, q[i], Settings.Preset == i ? Ui.Style.Primary : Ui.Style.Quiet, () => { Settings.Preset = n; PlayerPrefs.Save(); again(); }, null, 19), 30 + i % 3 * (cw / 3), 60 + i / 3 * 60, cw / 3 - 10, 52); }
                Ui.Put(Ui.Label(a, "Now: " + Settings.Quality, 18, Ui.Dim, TextAnchor.MiddleRight), 30 + cw / 3 * 2, 120, cw / 3 - 10, 52); Switch(a, 200, "Save battery: 30 pictures per second", Settings.Thirty, v => { Settings.Thirty = v; again(); }, cw); Switch(a, 256, "Calm picture: no shaking", Settings.Calm, v => { Settings.Calm = v; again(); }, cw);
                Ui.Put(Ui.Title(b, "SOUND", 28, Ui.Gold), 30, 14, 300, 38); Slide(b, 58, "Loudness", Settings.Sound, 0, 1, v => Settings.Sound = v, cw); Ui.Put(ui.Button(b, "Listen", Ui.Style.Quiet, () => game.Sounds.Gun(Weapons.All[0], Vector3.zero, true), "sound", 20), 30, 116, 180, 54);
                Ui.Put(ui.Button(b, "Credits", Ui.Style.Quiet, () => Tell("Credits", "Soldiers and movements: Microsoft Rocketbox (MIT). Surfaces: ambientCG (CC0). Icons: game-icons.net (CC BY 3.0) and the project's own set. Fonts: Rajdhani and Teko (SIL OFL). Weapons, maps and sounds were made for this game. The full list is in CREDITS.md."), "info", 20), 30, 200, 200, 54); Ui.Put(Ui.Label(b, "Version " + Application.version + "  -  rules " + NetConfig.Version, 17, Ui.Dim), 30, 262, cw, 30);
            }
            else Account(a, b, cw);
        }

        static void Cross(RectTransform t, int n, Color c)
        {
            if (n > 3) { Ui.At(Ui.Image(t, Art.Crosshair(n), c), 0.5f, 0.5f, 0, 0, 58, 58); return; }
            if (n < 3) for (int i = n == 2 ? 1 : 0; i < 4; i++) { bool up = i % 2 == 0; float d = i == 0 ? -14 : i == 1 ? 14 : i == 2 ? 14 : -14; Ui.At(Ui.Image(t, Art.Square, c), 0.5f, 0.5f, up ? 0 : d, up ? d : 0, up ? 3 : 12, up ? 12 : 3); }
            if (n == 0 || n == 3) Ui.At(Ui.Image(t, Art.Disc, c), 0.5f, 0.5f, 0, 0, n == 3 ? 8 : 5, n == 3 ? 8 : 5);
        }

        void Account(RectTransform a, RectTransform b, float cw)
        {
            Action<string> after = e => { Toast(e == "" ? "Done." : e); Open(Now); };
            Ui.Put(Ui.Title(a, "PLAYER", 28, Ui.Gold), 30, 14, 300, 38); InputField name = Ui.Put(ui.Field(a, "Name", false, 16), 30, 56, cw - 150, 54); name.text = game.PlayerName; Ui.Put(ui.Button(a, "Save", Ui.Style.Normal, () => { string n = name.text.Trim(); if (n.Length < 3) { Toast("At least 3 letters."); return; } P.Started = true; Net.Rename(n, e => { game.Save(); after(e); }); }, null, 20), 30 + cw - 140, 56, 140, 54);
            string[] what = { "Matches", "Wins", "Kills", "Kills per death", "Headshots", "Knife kills", "Best streak", "Damage" }; int[] st = P.Stats; string[] val = { Num(st[0]), Num(st[1]), Num(st[2]), (st[2] / (float)Mathf.Max(1, st[3])).ToString("0.00"), Num(st[5]), Num(st[6]), Num(st[13]), Num(st[10]) };
            for (int i = 0; i < what.Length; i++) { Ui.Put(Ui.Label(a, what[i], 19, Ui.Dim), 30, 122 + i * 36, 220, 32); Ui.Put(Ui.Label(a, val[i], 20, Color.white, TextAnchor.MiddleRight, true), 30 + cw - 200, 122 + i * 36, 200, 32); }
            Ui.Put(Ui.Label(a, "No advertising, no tracking. Online play stores a random number, your player name, your progress and your results.", 16, Ui.Dim, TextAnchor.UpperLeft), 30, 418, cw, 50);

            Ui.Put(Ui.Title(b, "SERVER", 28, Ui.Gold), 30, 14, 300, 38); Ui.Put(Ui.Label(b, Net.SignedIn ? "Connected" : Net.Busy ? "Connecting..." : Net.Configured ? Net.Problem != "" ? Net.Problem : "Not connected" : "No address yet", 18, Net.SignedIn ? Ui.Good : Ui.Dim, TextAnchor.MiddleRight, true), 150, 18, cw - 120, 30);
            InputField url = Ui.Put(ui.Field(b, "https://...", false, 120), 30, 56, cw - 150, 54); url.text = Net.Url; Ui.Put(ui.Button(b, "Connect", Ui.Style.Primary, () => { string e = Net.Use(url.text); if (e != "") Toast(e); Open(Now); }, null, 20), 30 + cw - 140, 56, 140, 54);
            if (!Net.Configured) { Ui.Put(Ui.Label(b, "The address must start with https://. Everybody who should play together needs the same one.", 18, Ui.Dim, TextAnchor.UpperLeft), 30, 122, cw, 60); return; }
            string links = string.Join(", ", Net.Account["links"].List.Select(x => x.Str == "guest" ? "this phone" : x.Str == "google" ? "Google" : "user name").ToArray()); bool guestOnly = Net.SignedIn && !links.Contains("Google") && !links.Contains("user name");
            Ui.Put(Ui.Label(b, guestOnly ? "Only this phone knows your account. Add a user name, or a lost phone means a lost soldier." : Net.SignedIn ? "Sign-in: " + links : "Sign in with an account you already have.", 17, guestOnly ? Ui.Gold : Ui.Dim, TextAnchor.UpperLeft), 30, 120, cw, 46);
            InputField user = Ui.Put(ui.Field(b, "User name"), 30, 170, cw, 52), pass = Ui.Put(ui.Field(b, "Password (8 or more letters)", true, 64), 30, 230, cw, 52);
            if (Net.SignedIn) Ui.Put(ui.Button(b, "Add this sign-in", Ui.Style.Normal, () => Net.Link(user.text, pass.text, after), null, 20), 30, 292, cw, 54);
            else { Ui.Put(ui.Button(b, "Sign in", Ui.Style.Primary, () => Net.Login(user.text, pass.text, false, after), null, 20), 30, 292, cw / 2 - 5, 54); Ui.Put(ui.Button(b, "Create account", Ui.Style.Normal, () => Net.Login(user.text, pass.text, true, after), null, 20), 35 + cw / 2, 292, cw / 2 - 5, 54); }
            if (GoogleSignIn.Available(Net.GoogleClient)) Ui.Put(ui.Button(b, Net.SignedIn ? "Add Google" : "Sign in with Google", Ui.Style.Quiet, () => { if (Net.SignedIn) Net.LinkGoogle(after); else Net.GoogleLogin(after); }, null, 20), 30, 354, cw, 54);
            if (!Net.SignedIn) return;
            Ui.Put(ui.Button(b, "Sign out", Ui.Style.Quiet, () => Ask("Sign out?", guestOnly ? "This account can only be opened again on this phone." : "Your soldier stays on this phone and on the server.", "Sign out", () => { Net.Logout(); Open(Now); }), null, 19), 30, 416, cw / 2 - 5, 50);
            Ui.Put(ui.Button(b, "Delete account", Ui.Style.Danger, () => Ask("Delete the account?", "Ranking, runes and bought looks are gone for good. The progress on this phone stays.", "Delete", () => Net.DeleteAccount(after)), null, 19), 35 + cw / 2, 416, cw / 2 - 5, 50);
        }

        // ---------------- results ----------------

        public void ShowResult(ModeDef mode, Js r, Tally t, Reward gain, List<GameMain.BoardRow> rows, int own)
        {
            Open(Page.Result); ShowSoldier = false; double score = r["score"].Num; bool left = r["left"].Bool, won = score > 0.9 && !left, draw = score > 0.4 && !won && !left;
            root = Ui.Rect("Result", ui.Safe); root.SetAsFirstSibling(); Image d = Ui.Image(root, Art.Square, Dark, true); Ui.Fill(d, -200, -100, -200, -100); Color tone = won ? Ui.Gold : draw ? Color.white : Ui.Bad;
            Image g = Ui.At(Ui.Image(root, Art.Glow, new Color(tone.r, tone.g, tone.b, 0.25f)), 0.5f, 1, 0, -120, 900, 340); g.name = "Shine";
            Ui.At(Ui.Title(root, left ? "YOU LEFT" : won ? "VICTORY" : draw ? "DRAW" : "DEFEAT", 76, tone, TextAnchor.MiddleCenter), 0.5f, 1, 0, 6, 700, 86); Ui.At(Ui.Label(root, mode.Name + "  " + mode.Short, 20, Ui.Dim, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 86, 600, 26);
            float lw = 400, rw = W - 36 - lw - 14; RectTransform a = Ui.Put(Ui.Box(root, Glass, new Color(1, 1, 1, 0.10f), false), 18, 122, lw, H - 122 - 104);
            float y = 14; Action<string, string, Color> line = (n, v, c) => { Ui.Put(Ui.Label(a, n, 19, Ui.Dim), 22, y, 220, 30); Ui.Put(Ui.Label(a, v, 21, c, TextAnchor.MiddleRight, true), 200, y, lw - 222, 30); y += 32; };
            line("Kills / deaths / assists", t.Kills + " / " + t.Deaths + " / " + t.Assists, Color.white); line("Headshots", t.Headshots.ToString(), Color.white); line("Damage", Num(t.Damage), Color.white); if (t.Captures > 0) line("Places taken", t.Captures.ToString(), Color.white); if (t.Bombs > 0) line("Bomb", t.Bombs.ToString(), Color.white);
            y += 4; Line(a, 20, y, lw - 40, new Color(1, 1, 1, 0.14f)); y += 10;
            int pts = r["rankPoints"].Int; line(r["double"].Bool ? "Ranking points (event x2)" : "Ranking points", r["friends"].Bool ? "private room" : "+" + pts, Ui.Gold); if (r["place"].Int > 0) line("Place today", r["place"].Int.ToString(), Color.white);
            if (r["rated"].Bool && !left) { int ch = r["change"].Int, rt = r["rating"].Int; line("Season rating", rt + " (" + (ch >= 0 ? "+" : "") + ch + ")", ch >= 0 ? Ui.Good : Ui.Bad); line("Division", Scoring.Divisions[Scoring.Division(rt)], Look.Rgb(Scoring.DivisionColor[Scoring.Division(rt)])); }
            line("Gold" + (gain.DoubleGold ? " (double)" : "") + (gain.FirstWin ? " + first win" : ""), "+" + Num(gain.Gold), Ui.Gold); line("Experience" + (gain.DoubleXp ? " (double)" : ""), "+" + Num(gain.Xp), Ui.Mana);
            Ui.Meter xp = Ui.Bar(a, Ui.Mana, false, 15); Ui.At(xp.Root, 0.5f, 0, 0, -16, lw - 40, 24); xp.Set(P.Level >= Profile.MaxLevel ? 1 : P.Xp / (float)P.XpForNext, true); xp.Label.text = "Level " + P.Level + (gain.LevelAfter > gain.LevelBefore ? "  -  LEVEL UP!" : "");
            RectTransform b = Ui.Put(Ui.Rect("Board", root), 32 + lw, 122, rw, H - 122 - 104); Rows(b, rows, mode.TwoSides, own, rw);
            Ui.At(ui.Button(root, "Lobby", Ui.Style.Quiet, () => game.ToPages(Page.Lobby), "back", 24), 0, 0, 18, -18, 260, 72);
            int ready = P.ReadyCount; if (ready > 0) Ui.At(ui.Button(root, ready + " tasks done - take the rewards", Ui.Style.Normal, () => game.ToPages(Page.Tasks), "tasks", 21), 0.5f, 0, 0, -18, 420, 72);
            Ui.At(ui.Button(root, "PLAY AGAIN", Ui.Style.Primary, () => { game.ToPages(Page.Play); if (!r["friends"].Bool) game.StartServer(mode.Key, ""); }, "play", 26), 1, 0, -18, -18, 330, 72);
            if (gain.News.Count > 0) Toast("New: " + string.Join(", ", gain.News.ToArray())); Entrance.On(root);
        }

        public void DrillDone(int n, int points, int before, Reward r, Action again)
        {
            bool best = points > before; RectTransform c = Popup(620, 420, best ? "New record" : Training.Drills[n].Name); Ui.At(Ui.Icon(c, Training.Drills[n].Icon, Ui.Gold), 0.5f, 1, 0, 72, 84, 84);
            Ui.At(Ui.Title(c, Num(points), 76, Color.white, TextAnchor.MiddleCenter), 0.5f, 1, 0, 154, 500, 84); Ui.At(Ui.Label(c, best && before > 0 ? "Before: " + Num(before) : before > 0 ? "Your best: " + Num(before) : "points", 19, Ui.Dim, TextAnchor.MiddleCenter), 0.5f, 1, 0, 236, 500, 26); Ui.At(Ui.Label(c, "+" + r.Gold + " gold     +" + r.Xp + " XP", 22, Ui.Gold, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 268, 500, 32);
            Ui.At(ui.Button(c, "Free training", Ui.Style.Quiet, ClosePopup, "target", 21), 0, 0, 30, -28, 270, 66); Ui.At(ui.Button(c, "Again", Ui.Style.Primary, () => { ClosePopup(); again(); }, "reload", 22), 1, 0, -30, -28, 270, 66);
        }
    }
}
