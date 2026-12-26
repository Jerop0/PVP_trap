using System;
using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RuneTrap
{
    // Play, training, waiting, weapons, soldiers and shop.
    public partial class Screens
    {
        // ---------------- online modes ----------------

        void Play(RectTransform r)
        {
            float w = (W - 36 - 28) / 3, h = (H - 78 - 118 - 28) / 2; DateTime now = Utc;
            for (int i = 0; i < Modes.All.Length; i++)
            {
                ModeDef m = Modes.All[i]; bool on = m == Chosen, twice = Events.Factor(m.Key, now) > 1;
                RectTransform t = Ui.Put(Tile(r, on, () => { PlayerPrefs.SetInt("mode", m.Id); game.StartServer(m.Key, ""); }), 18 + i % 3 * (w + 14), i / 3 * (h + 14), w, h);
                MapPicture(t, m, 0.5f);
                Image fade = Ui.Image(t, Art.Fade, new Color(0, 0, 0, 0.85f)); Ui.Fill(fade, 2, h * 0.35f, 2, 2); fade.transform.localScale = new Vector3(1, -1, 1);
                Ui.Put(Ui.Icon(t, m.Icon, Color.white), 18, 16, 56, 56); Ui.Put(Ui.Title(t, m.Short, 48, Ui.Gold), 90, 14, 160, 56);
                Ui.At(Ui.Title(t, m.Name.ToUpperInvariant(), 34, Color.white), 0, 0, 18, -44, w - 36, 40); Ui.At(Ui.Label(t, m.Text, 18, Ui.Text), 0, 0, 18, -16, w - 36, 26);
                if (twice) { RectTransform b = Ui.At(Ui.Box(t, Ui.Gold, Color.clear, false), 1, 1, -12, 12, 132, 34); Ui.Fill(Ui.Label(b, "x2 POINTS", 19, Ui.Ink, TextAnchor.MiddleCenter, true)); }
                Js mine = Rating(m.Key); if (!mine.Empty) { int d = Scoring.Division(mine["rating"].Int); Ui.At(Ui.Label(t, Scoring.Divisions[d] + "  " + mine["rating"].Int, 18, Look.Rgb(Scoring.DivisionColor[d]), TextAnchor.MiddleRight, true), 1, 1, -16, twice ? 52 : 14, 240, 26); }
            }
            // private room
            RectTransform bar = Ui.At(Ui.Box(r, Glass, Color.clear, false), 0.5f, 0, 0, -14, W - 36, 86);
            Ui.Put(Ui.Icon(bar, "team", Color.white), 18, 22, 42, 42); Ui.Put(Ui.Title(bar, "PLAY WITH FRIENDS", 26, Color.white), 74, 12, 260, 34); Ui.Put(Ui.Label(bar, "A private room with a code. It does not count for the ranking.", 16, Ui.Dim), 74, 46, 420, 24);
            Ui.At(ui.Button(bar, "Create room", Ui.Style.Normal, () => game.StartServer("host", Chosen.Key), "plus", 20), 1, 0.5f, -436, 0, 210, 58);
            InputField code = Ui.At(ui.Field(bar, "Code", false, 6), 1, 0.5f, -170, 0, 250, 58); code.characterValidation = InputField.CharacterValidation.Alphanumeric;
            Ui.At(ui.Button(bar, "Join", Ui.Style.Primary, () => { if (code.text.Trim().Length < 3) Toast("Enter the code of the room."); else game.StartServer("join", code.text.Trim().ToUpperInvariant()); }, null, 20), 1, 0.5f, -14, 0, 146, 58);
        }
        Js Rating(string mode) { foreach (Js q in Net.SeasonInfo["ratings"].List) if (q["mode"].Str == mode) return q; return Js.Read("null"); }

        // ---------------- searching and private rooms ----------------

        Text waitText, waitTime; RectTransform spinner;

        void WaitingPage(RectTransform r)
        {
            ServerMatch s = game.Server; waitText = waitTime = null; spinner = null;
            if (s == null) { Open(Page.Play); return; }
            bool room = s.State == ServerMatch.Stage.Room; ModeDef m = Modes.Get(room ? s.Lobby["mode"].Str : s.Mode) ?? Chosen;
            if (!room)
            {
                RectTransform c = Ui.At(Ui.Box(r, Glass, new Color(1, 0.62f, 0.18f, 0.5f)), 0.5f, 0.5f, 0, -10, 640, 470);
                RectTransform hub = Ui.At(Ui.Rect("Search", c), 0.5f, 1, 0, 34, 120, 120); spinner = Ui.At(Ui.Icon(hub, "scope", Ui.Gold), 0.5f, 0.5f, 0, 0, 120, 120).rectTransform; Ui.At(Ui.Title(c, m.Short + "   " + m.Name.ToUpperInvariant(), 40, Color.white, TextAnchor.MiddleCenter), 0.5f, 1, 0, 168, 600, 50);
                waitText = Ui.At(Ui.Label(c, "", 23, Ui.Text, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 226, 600, 34); waitTime = Ui.At(Ui.Label(c, "", 19, Ui.Dim, TextAnchor.UpperCenter), 0.5f, 1, 0, 264, 560, 60);
                Ui.At(ui.Button(c, "Train while waiting", Ui.Style.Normal, () => game.StartTraining(-1, true), "target", 21), 0, 0, 34, -34, 290, 66); Ui.At(ui.Button(c, "Cancel", Ui.Style.Quiet, () => { game.CancelSearch(); Open(Page.Play); }, "cross", 21), 1, 0, -34, -34, 260, 66);
                TickWaiting(); return;
            }
            bool host = s.Lobby["host"].Bool; List<Js> names = s.Lobby["names"].List;
            RectTransform b = Ui.At(Ui.Box(r, Glass, new Color(1, 0.62f, 0.18f, 0.5f)), 0.5f, 0.5f, 0, -6, Mathf.Min(W - 40, 1120), 600); float bw = b.sizeDelta.x;
            Ui.Put(Ui.Label(b, "PRIVATE ROOM - TELL YOUR FRIENDS THIS CODE", 18, Ui.Dim, TextAnchor.MiddleLeft, true), 34, 22, 560, 24); Ui.Put(Ui.Title(b, s.Lobby["code"].Str, 84, Ui.Gold), 32, 42, 500, 92);
            Ui.Put(Ui.Label(b, names.Count + " / " + m.Seats + " players", 21, Ui.Text, TextAnchor.MiddleLeft, true), 34, 140, 400, 28);
            for (int i = 0; i < names.Count && i < 20; i++) { RectTransform n = Ui.Put(Ui.Box(b, new Color(0.12f, 0.15f, 0.19f), Color.clear, false), 34 + i % 2 * 250, 176 + i / 2 * 32, 242, 28); Text t = Ui.Label(n, names[i].Str, 18, Color.white, TextAnchor.MiddleLeft, true); Ui.Fill(t, 12, 0, 8, 0); }
            for (int i = 0; i < Modes.All.Length; i++) { ModeDef q = Modes.All[i]; RectTransform t = Ui.Put(Tile(b, q == m, host ? () => s.ChangeRoom(q.Id) : (Action)null), bw - 480, 34 + i * 66, 446, 58); Ui.Put(Ui.Icon(t, q.Icon, Color.white), 14, 11, 36, 36); Ui.Put(Ui.Title(t, q.Short, 28, Ui.Gold), 66, 8, 90, 42); Ui.Put(Ui.Title(t, q.Name, 26, Color.white), 160, 8, 270, 42); }
            Ui.At(ui.Button(b, "Leave room", Ui.Style.Quiet, () => { game.CancelSearch(); Open(Page.Play); }, "exit", 21), 0, 0, 34, -30, 260, 68);
            Button go = ui.Button(b, host ? "START" : "The host starts", host ? Ui.Style.Primary : Ui.Style.Quiet, s.StartRoom, host ? "play" : null, 24); Ui.At(go, 1, 0, -34, -30, 446, 68); Ui.Enable(go, host && names.Count >= 2);
        }

        void TickWaiting()
        {
            ServerMatch s = game.Server; if (s == null) return;
            if (s.Fresh) { s.Fresh = false; if (s.State == ServerMatch.Stage.Room || waitText == null) { Open(Page.Waiting); return; } }
            if (waitText == null) return;
            spinner.localRotation = Quaternion.Euler(0, 0, -Time.unscaledTime * 70);
            int found = s.Search["found"].Int, need = s.Search["need"].Int; waitText.text = s.State == ServerMatch.Stage.Connecting ? "Connecting..." : "Searching for players:  " + Mathf.Max(1, found) + " of " + need;
            waitTime.text = Ui.Time(s.Waited) + (s.Waited > 25 ? "\nOnly real players here. The match starts as soon as enough are online." : "");
        }

        // ---------------- training ----------------

        void TrainingPage(RectTransform r)
        {
            string[] names = { "Free training", Training.Drills[0].Name, Training.Drills[1].Name, Training.Drills[2].Name }, texts = { "All weapons, all skills, all boosts. Targets show the damage and never shoot back.", Training.Drills[0].Text, Training.Drills[1].Text, Training.Drills[2].Text }, icons = { "target", Training.Drills[0].Icon, Training.Drills[1].Icon, Training.Drills[2].Icon };
            float w = (W - 36 - 42) / 4, h = Mathf.Min(520, H - 78 - 30);
            for (int i = 0; i < 4; i++)
            {
                int n = i; RectTransform t = Ui.Put(Tile(r, false, () => game.StartTraining(n - 1)), 18 + i * (w + 14), 10, w, h);
                Image glow = Ui.At(Ui.Image(t, Art.Glow, new Color(1, 0.6f, 0.2f, 0.22f)), 0.5f, 1, 0, 14, 250, 190); glow.name = "Glow"; Ui.At(Ui.Icon(t, icons[i], Ui.Gold), 0.5f, 1, 0, 44, 120, 120);
                Ui.At(Ui.Title(t, names[i].ToUpperInvariant(), 34, Color.white, TextAnchor.MiddleCenter), 0.5f, 1, 0, 188, w - 24, 44); Ui.At(Ui.Label(t, texts[i], 19, Ui.Dim, TextAnchor.UpperCenter), 0.5f, 1, 0, 236, w - 44, 110);
                if (i > 0) { Ui.At(Ui.Label(t, "YOUR BEST", 15, Ui.Dim, TextAnchor.MiddleCenter, true), 0.5f, 0, 0, -124, 200, 20); Ui.At(Ui.Title(t, P.Best[i - 1] > 0 ? Num(P.Best[i - 1]) : "-", 40, Color.white, TextAnchor.MiddleCenter), 0.5f, 0, 0, -82, 240, 44); }
                Image go = Ui.At(Ui.Image(t, Art.ButtonSprite, Ui.Gold), 0.5f, 0, 0, -18, w - 40, 56); Ui.Fill(Ui.Title(go.transform, "START", 32, Ui.Ink, TextAnchor.MiddleCenter));
            }
        }

        // ---------------- weapons ----------------

        int gun = -1, preview = -1;             // the weapon that is looked at, and a skin that is only tried on

        void WeaponsPage(RectTransform r)
        {
            string[] tabs = { "Primary", "Pistols", "Melee", "Throw" }; int slot = TabNow; float right = Mathf.Min(W * 0.46f, 760), mid = 372, x = W - right - 18;
            ui.Tabs(Ui.Put(Ui.Rect("Tabs", r), x, 0, right, 50), tabs, slot, n => { gun = -1; preview = -1; Tab(n); }, right, 48);
            Weapon w = Weapons.Get(gun); if (w == null || w.Slot != slot) { w = Weapons.All[P.Arms[slot]]; gun = w.Id; }
            ShowGun(w);

            var list = new List<Weapon>(); foreach (Weapon q in Weapons.All) if (q.Slot == slot) list.Add(q);
            RectTransform c = Scroll(r, x, 60, 18, 14); int cols = right > 640 ? 3 : 2; float cw = (right - (cols - 1) * 10) / cols, ch = cw * 0.66f;
            for (int i = 0; i < list.Count; i++)
            {
                Weapon q = list[i]; bool own = P.OwnsWeapon(q.Id), used = P.Arms[slot] == q.Id; RectTransform t = Ui.Put(Tile(c, q == w, () => { gun = q.Id; preview = -1; Open(Page.Weapons); }), i % cols * (cw + 10), i / cols * (ch + 10), cw, ch);
                Image glow = Ui.Image(t, Art.Glow, new Color(0.55f, 0.65f, 0.75f, 0.20f)); Ui.Fill(glow, 10, 16, 10, 24); Image pic = Ui.Image(t, Art.Weapon(q.Key), own ? Color.white : new Color(1, 1, 1, 0.55f)); Ui.Fill(pic, 14, 24, 14, 34); pic.preserveAspect = true;
                Ui.Put(Ui.Label(t, q.Type, 14, Ui.Dim, TextAnchor.MiddleLeft, true), 12, 7, 130, 18); Ui.At(Ui.Title(t, q.Name, 26, Color.white), 0, 0, 12, -5, cw * 0.6f, 32);
                if (used) { RectTransform b = Ui.At(Ui.Box(t, Ui.Gold, Color.clear, false), 1, 1, -8, 8, 72, 24); Ui.Fill(Ui.Label(b, "IN USE", 14, Ui.Ink, TextAnchor.MiddleCenter, true)); }
                if (!own) { bool level = P.Level >= q.Level; Ui.At(Ui.Icon(t, level ? "coins" : "lock", level ? Ui.Gold : Ui.Bad), 1, 0, -70, -10, 22, 22); Ui.At(Ui.Label(t, level ? Num(q.Price) : "Lv " + q.Level, 18, level ? Ui.Gold : Ui.Bad, TextAnchor.MiddleRight, true), 1, 0, -10, -8, 60, 26); }
            }
            Tall(c, Mathf.Ceil(list.Count / (float)cols) * (ch + 10));

            // everything about the chosen one
            RectTransform d = Ui.Put(Ui.Box(r, Glass, new Color(1, 1, 1, 0.12f)), x - mid - 14, 0, mid, H - 92); bool have = P.OwnsWeapon(w.Id);
            Ui.Put(Ui.Label(d, w.Type, 16, Ui.Gold, TextAnchor.MiddleLeft, true), 20, 12, 200, 20); Ui.Put(Ui.Title(d, w.Name, 42, Color.white), 20, 28, mid - 40, 52); Ui.Put(Ui.Label(d, w.Text, 18, Ui.Dim, TextAnchor.UpperLeft), 20, 80, mid - 40, 46);
            string[] what; float[] value; string[] text; Values(w, out what, out value, out text);
            for (int i = 0; i < what.Length; i++) { float y = 130 + i * 34; Ui.Put(Ui.Label(d, what[i], 18, Ui.Text), 20, y, 110, 28); Image back = Ui.Put(Ui.Image(d, Art.Square, new Color(1, 1, 1, 0.12f)), 132, y + 10, 150, 8), fill = Ui.Image(back.transform, Art.Square, Ui.Gold); Ui.Fill(fill); fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value[i]), 1); Ui.Put(Ui.Label(d, text[i], 18, Color.white, TextAnchor.MiddleRight, true), 286, y, mid - 306, 28); }
            float sy = 130 + what.Length * 34 + 10;
            if (slot < 3)
            {
                Ui.Put(Ui.Label(d, "SKINS", 16, Ui.Gold, TextAnchor.MiddleLeft, true), 20, sy, 200, 22); int n = 0;
                foreach (Cosmetic k in Cosmetics.All)
                {
                    if (k.Kind != CosmeticKind.Skin) continue; bool mine = P.Owned.Contains(k.Id), on = preview >= 0 ? preview == k.Id : P.Skins[w.Id] == k.Id; Cosmetic kk = k;
                    RectTransform t = Ui.Put(Tile(d, on, () => { preview = kk.Id; if (P.Owned.Contains(kk.Id)) { P.Paint(w.Id, kk.Id); preview = -1; game.Save(); } Open(Page.Weapons); }), 20 + n % 6 * 56, sy + 26 + n / 6 * 50, 50, 44); Swatch(t, k, 6, 6, 38, 32); if (!mine) Ui.At(Ui.Icon(t, "lock", new Color(1, 1, 1, 0.9f)), 1, 0, -3, -3, 16, 16); n++;
                }
                if (preview >= 0) { Cosmetic k = Cosmetics.Get(preview); Ui.Put(Ui.Label(d, k.Name + (k.Earn != "" ? " - " + k.Earn : k.Gold > 0 ? " - " + Num(k.Gold) + " gold" : " - " + k.Runes + " runes"), 17, RarityColor(k), TextAnchor.MiddleLeft, true), 20, sy + 128, mid - 40, 24); }
            }
            if (preview >= 0 && Cosmetics.Get(preview).Earn == "") Ui.At(ui.Button(d, "Buy skin", Ui.Style.Primary, () => BuyCosmetic(preview, () => { P.Paint(w.Id, preview); preview = -1; }), "shop", 22), 0.5f, 0, 0, -16, mid - 36, 62);
            else if (!have) { string why = P.WhyNot(w.Price, w.Level); Button b = ui.Button(d, why != "" ? why : "Buy   " + Num(w.Price), Ui.Style.Primary, () => { if (P.BuyWeapon(w.Id)) { P.Take(w.Id); game.Save(); game.Sounds.Play(game.Sounds.Pickup); Toast(w.Name + " is yours"); Open(Page.Weapons); } }, why == "" ? "coins" : "lock", 22); Ui.At(b, 0.5f, 0, 0, -16, mid - 36, 62); Ui.Enable(b, why == ""); }
            else { bool used = P.Arms[slot] == w.Id; Button b = ui.Button(d, used ? "In use" : "Use this weapon", used ? Ui.Style.Quiet : Ui.Style.Primary, () => { P.Take(w.Id); game.Save(); game.Sounds.Play(game.Sounds.Swap); Open(Page.Weapons); }, used ? "check" : null, 22); Ui.At(b, 0.5f, 0, 0, -16, mid - 36, 62); Ui.Enable(b, !used); }
        }

        // The soldier in the background holds it.
        void ShowGun(Weapon w)
        {
            PlayerInfo i = game.Mine; int s = w.Slot; if (s == 3) { game.Show(i); game.ShowSlot(0); return; }
            i.Arms[s] = w.Id; i.Skins[s] = preview >= 0 ? preview : P.Skins[w.Id]; game.Show(i); game.ShowSlot(s);
        }

        static void Values(Weapon w, out string[] what, out float[] v, out string[] t)
        {
            if (w.Kind == Kind.Knife) { what = new[] { "Damage", "Speed", "Reach", "Legs" }; v = new[] { w.Damage / 100, w.Rate / 3, w.Full / 2.6f, (w.Walk - 0.9f) / 0.3f }; t = new[] { w.Damage.ToString("0"), w.Rate.ToString("0.0") + "/s", w.Full.ToString("0.0") + " m", "+" + Mathf.RoundToInt((w.Walk - 1) * 100) + "%" }; return; }
            if (w.Kind == Kind.Throw) { what = new[] { "Damage", "Radius", "Pieces" }; v = new[] { w.Damage / 140, w.Full / 16, w.Magazine / 3f }; t = new[] { w.Damage > 0 ? w.Damage.ToString("0") : "-", w.Full.ToString("0.0") + " m", w.Magazine.ToString() }; return; }
            what = new[] { "Damage", "Rate", "Range", "Accuracy", "Control", "Mobility", "Magazine" };
            v = new[] { w.Damage * w.Pellets / 125, Mathf.Sqrt(w.Rate / 22), Mathf.Sqrt(w.Full / 130), 1 - Mathf.Clamp01(w.Aimed / 3), 1 - Mathf.Clamp01((w.Kick + w.Side) / 3.6f), (w.Walk - 0.62f) / 0.5f, Mathf.Sqrt(w.Magazine / 200f) };
            t = new[] { w.Pellets > 1 ? w.Pellets + "x" + w.Damage.ToString("0") : w.Damage.ToString("0"), w.Rate.ToString("0.0") + "/s", w.Full.ToString("0") + " m", Mathf.RoundToInt(100 * v[3]).ToString(), Mathf.RoundToInt(100 * v[4]).ToString(), Mathf.RoundToInt(w.Walk * 100) + "%", w.Magazine.ToString() };
        }

        // Gold is spent on the phone, runes on the server.
        void BuyCosmetic(int id, Action after)
        {
            Cosmetic c = Cosmetics.Get(id); if (c == null || P.Owned.Contains(id)) return;
            if (c.Gold > 0) { if (!P.Buy(id)) { Toast("Not enough gold"); return; } Bought(c, after); return; }
            if (!Net.SignedIn) { NoServer(); return; }
            Ask(c.Name, "Buy this for " + c.Runes + " runes? It changes the look and nothing else.", "Buy", () => Net.Post("/v1/shop/look", Js.Write("id", id), j => { P.Owned.Add(id); Net.Refresh(); Bought(c, after); }, e => Toast(Online.Words(e))));
        }
        void Bought(Cosmetic c, Action after) { if (after != null) after(); game.Save(); game.Sounds.Play(game.Sounds.Pickup); Toast(c.Name + " is yours"); Open(Now); }

        // ---------------- soldiers ----------------

        int man = -1, tryOutfit = -1, tryDance = -1;

        void SoldiersPage(RectTransform r)
        {
            if (man < 0) man = P.Man; Man m = Men.All[man]; float cw = 124, ch = 142; int cols = H > 800 ? 3 : 3;
            PlayerInfo i = game.Mine; i.Man = man; i.Outfit = tryOutfit >= 0 ? tryOutfit : P.Outfits[man]; game.Show(i, tryDance >= 0 ? Cosmetics.Dances[tryDance - 140] : null); game.ShowSlot(0);
            RectTransform c = Scroll(r, 18, 0, W - 18 - cols * (cw + 8), 14);
            foreach (Man q in Men.All)
            {
                int n = q.Id; bool own = P.OwnsMan(n); RectTransform t = Ui.Put(Tile(c, n == man, () => { man = n; tryOutfit = tryDance = -1; Open(Page.Soldiers); }), n % cols * (cw + 8), n / cols * (ch + 8), cw, ch);
                RectTransform pic = Ui.Fill(Ui.Rect("Face", t), 3, 3, 3, 30); pic.gameObject.AddComponent<RectMask2D>(); Ui.At(Ui.Image(pic, Art.Portrait(q.Key), own ? Color.white : new Color(0.55f, 0.58f, 0.62f)), 0.5f, 1, 0, 0, cw - 4, (cw - 4) * 448 / 384f);
                Ui.At(Ui.Title(t, q.Name, 23, Color.white), 0, 0, 9, -2, 84, 28); if (P.Man == n) Ui.At(Ui.Icon(t, "check", Ui.Gold), 1, 0, -8, -6, 20, 20); else if (!own) Ui.At(Ui.Icon(t, "lock", Ui.Dim), 1, 0, -8, -6, 18, 18);
            }
            Tall(c, Mathf.Ceil(Men.All.Length / (float)cols) * (ch + 8));

            float dw = 400; RectTransform d = Ui.At(Ui.Box(r, Glass, new Color(1, 1, 1, 0.12f)), 1, 1, -18, 0, dw, H - 92); SkillDef s = Men.Of(man);
            Ui.Put(Ui.Title(d, m.Name.ToUpperInvariant(), 44, Color.white), 22, 10, dw - 44, 54); Ui.Put(Ui.Label(d, m.Text, 18, Ui.Dim), 22, 60, dw - 44, 26);
            RectTransform sk = Ui.Put(Ui.Box(d, new Color(1, 0.6f, 0.2f, 0.12f), new Color(1, 0.6f, 0.2f, 0.4f), false), 18, 94, dw - 36, 104); Ui.Put(Ui.Icon(sk, s.Icon, Ui.Gold), 14, 22, 58, 58); Ui.Put(Ui.Title(sk, s.Name, 27, Color.white), 88, 6, 250, 34); Ui.Put(Ui.Label(sk, s.Text, 17, Ui.Text, TextAnchor.UpperLeft), 88, 38, dw - 140, 44); Ui.Put(Ui.Label(sk, "Again after " + s.Wait.ToString("0") + " s", 15, Ui.Gold, TextAnchor.MiddleLeft, true), 88, 80, 240, 20);
            ui.Tabs(Ui.Put(Ui.Rect("Tabs", d), 18, 210, dw - 36, 44), new[] { "Outfit", "Dance", "Title" }, TabNow, n => { tryOutfit = tryDance = -1; Tab(n); }, dw - 36, 42);
            CosmeticKind kind = TabNow == 0 ? CosmeticKind.Outfit : TabNow == 1 ? CosmeticKind.Dance : CosmeticKind.Title; ScrollRect keep = scroll; ScrollRect sc; RectTransform list = Ui.Scroll(d, out sc); Ui.Fill(sc, 18, 262, 18, 92); scroll = keep; int k = 0;
            foreach (Cosmetic q in Cosmetics.All)
            {
                if (q.Kind != kind) continue; Cosmetic z = q; bool own = P.Owned.Contains(q.Id), on = kind == CosmeticKind.Outfit ? (tryOutfit >= 0 ? tryOutfit : P.Outfits[man]) == q.Id : kind == CosmeticKind.Dance ? (tryDance >= 0 ? tryDance : P.Dance) == q.Id : P.Title == q.Id;
                RectTransform t = Ui.Put(Tile(list, on, () =>
                {
                    if (kind == CosmeticKind.Outfit) { tryOutfit = z.Id; if (P.WearOutfit(man, z.Id)) { tryOutfit = -1; game.Save(); } }
                    else if (kind == CosmeticKind.Dance) { tryDance = z.Id; if (P.Wear(z.Id)) game.Save(); }
                    else if (P.Wear(z.Id)) game.Save(); else Toast(z.Earn != "" ? "Earn it: " + z.Earn : "Not yours yet");
                    Open(Page.Soldiers);
                }), 0, k * 52, dw - 36, 46);
                if (kind == CosmeticKind.Outfit) Swatch(t, q, 10, 9, 54, 28); else Ui.Put(Ui.Icon(t, kind == CosmeticKind.Dance ? "dance" : "medal", RarityColor(q)), 22, 9, 28, 28);
                Ui.Put(Ui.Label(t, q.Name, 20, own ? Color.white : Ui.Dim, TextAnchor.MiddleLeft, true), 78, 0, 160, 46); Ui.At(Ui.Label(t, own ? on ? "On" : "" : q.Earn != "" ? q.Earn : q.Gold > 0 ? Num(q.Gold) + " gold" : q.Runes + " runes", 16, own ? Ui.Gold : RarityColor(q), TextAnchor.MiddleRight, true), 1, 1, -12, 0, 130, 46); k++;
            }
            Tall(list, k * 52);
            int want = tryOutfit >= 0 ? tryOutfit : tryDance >= 0 && !P.Owned.Contains(tryDance) ? tryDance : -1; Button b;
            if (!P.OwnsMan(man)) { string why = P.WhyNot(m.Price, m.Level); b = ui.Button(d, why != "" ? why : "Hire   " + Num(m.Price), Ui.Style.Primary, () => { if (P.BuyMan(man)) { P.UseMan(man); game.Save(); game.Sounds.Play(game.Sounds.Pickup); Toast(m.Name + " joins you"); Open(Page.Soldiers); } }, why == "" ? "coins" : "lock", 22); Ui.Enable(b, why == ""); }
            else if (want >= 0) b = ui.Button(d, Cosmetics.Get(want).Earn != "" ? "Earn it: " + Cosmetics.Get(want).Earn : "Buy", Ui.Style.Primary, () => BuyCosmetic(want, () => { if (!P.WearOutfit(man, want)) P.Wear(want); tryOutfit = tryDance = -1; }), "shop", 22);
            else { b = ui.Button(d, P.Man == man ? "Your soldier" : "Take " + m.Name, P.Man == man ? Ui.Style.Quiet : Ui.Style.Primary, () => { P.UseMan(man); game.Save(); Open(Page.Soldiers); }, P.Man == man ? "check" : null, 22); Ui.Enable(b, P.Man != man); }
            Ui.At(b, 0.5f, 0, 0, -16, dw - 36, 62);
        }

        // ---------------- shop ----------------

        void ShopPage(RectTransform r)
        {
            string[] tabs = { "Skins", "Outfits", "Dances", "Boosts", "Runes" }; int t = TabNow; float w = W - 36;
            ui.Tabs(Ui.Put(Ui.Rect("Tabs", r), 18, 0, w, 50), tabs, t, Tab, w, 48);
            RectTransform c = Scroll(r, 18, 62, 18, 14); int cols = Mathf.Max(4, (int)(w / 290)); float cw = (w - (cols - 1) * 12) / cols, ch = 214; int n = 0;
            Func<bool, Action, RectTransform> card = (on, run) => { RectTransform q = Ui.Put(Tile(c, on, run), n % cols * (cw + 12), n / cols * (ch + 12), cw, ch); n++; return q; };
            CosmeticKind[] kinds = { CosmeticKind.Skin, CosmeticKind.Outfit, CosmeticKind.Dance };
            if (t < 3)
                foreach (Cosmetic k in Cosmetics.All)
                {
                    if (k.Kind != kinds[t] || k.Free) continue; Cosmetic z = k; bool own = P.Owned.Contains(k.Id); Color rare = RarityColor(k);
                    RectTransform q = card(false, () => { if (own) Toast("You have this. Put it on under Weapons or Soldiers."); else if (z.Earn != "") Toast("Earn it: " + z.Earn); else if (z.Gold > 0) Ask(z.Name, "Buy this for " + Num(z.Gold) + " gold?", "Buy", () => BuyCosmetic(z.Id, null)); else BuyCosmetic(z.Id, null); });
                    Ui.Fill(Ui.Image(q, Art.Glow, new Color(rare.r, rare.g, rare.b, 0.34f)), 6, 4, 6, 44); Sprite pic = Art.Item(k.Id);
                    if (pic != null) { Image im = Ui.Image(q, pic, Color.white); Ui.Fill(im, 14, 14, 14, 56); im.preserveAspect = true; } else if (t == 2) Ui.At(Ui.Icon(q, "dance", rare), 0.5f, 1, 0, 28, 96, 96); else Swatch(q, k, cw / 2 - 70, 40, 140, 84);
                    Ui.Put(Ui.Label(q, Cosmetics.RarityNames[(int)k.Rarity].ToUpperInvariant(), 14, rare, TextAnchor.MiddleLeft, true), 12, 8, 140, 18); Ui.At(Ui.Title(q, k.Name, 26, Color.white), 0, 0, 14, -10, cw * 0.6f, 34);
                    Price(q, own, k.Earn, k.Gold, k.Runes);
                }
            else if (t == 3)
            {
                RectTransform a = card(false, () => { if (P.BuyBoost(true)) { game.Save(); Toast("Double XP for " + Profile.BoostMatches + " matches"); Open(Page.Shop); } else Toast("Not enough gold"); }); Ui.At(Ui.Icon(a, "boost", Ui.Mana), 0.5f, 1, 0, 22, 100, 100); Ui.At(Ui.Title(a, "Double XP", 26, Color.white), 0, 0, 14, -30, cw * 0.6f, 34); Ui.At(Ui.Label(a, Profile.BoostMatches + " matches - you have " + P.XpBoost, 16, Ui.Dim), 0, 0, 14, -8, cw * 0.7f, 22); Price(a, false, "", Profile.BoostPrice, 0);
                RectTransform b = card(false, () => { if (P.BuyBoost(false)) { game.Save(); Toast("Double gold for " + Profile.BoostMatches + " matches"); Open(Page.Shop); } else Toast("Not enough gold"); }); Ui.At(Ui.Icon(b, "coins", Ui.Gold), 0.5f, 1, 0, 22, 100, 100); Ui.At(Ui.Title(b, "Double gold", 26, Color.white), 0, 0, 14, -30, cw * 0.6f, 34); Ui.At(Ui.Label(b, Profile.BoostMatches + " matches - you have " + P.GoldBoost, 16, Ui.Dim), 0, 0, 14, -8, cw * 0.7f, 22); Price(b, false, "", Profile.BoostPrice, 0);
            }
            else
            {
                bool open = game.Store.Ready; List<Js> packs = Net.Shop["packs"].List;
                foreach (Js p in packs) { string sku = p["sku"].Str, price = open ? game.Store.Price(sku) : ""; RectTransform q = card(false, () => { if (open) game.Store.Buy(sku); else Toast("Buying runes is not open yet."); }); Ui.Fill(Ui.Image(q, Art.Glow, new Color(0.3f, 0.7f, 1, 0.3f)), 6, 4, 6, 44); Ui.At(Ui.Icon(q, "rune", Ui.Mana), 0.5f, 1, 0, 26, 92, 92); Ui.At(Ui.Title(q, Num(p["runes"].Num) + " runes", 28, Color.white), 0, 0, 14, -10, cw * 0.6f, 36); Ui.At(Ui.Label(q, price != "" ? price : "Soon", 19, Ui.Gold, TextAnchor.MiddleRight, true), 1, 0, -12, -12, 110, 30); }
                Text note = Ui.Put(Ui.Label(c, open ? "Runes buy looks only. Nobody can buy strength." : "Buying runes is not open yet. You also win runes in the weekly and monthly ranking.", 19, Ui.Dim, TextAnchor.UpperLeft), 4, Mathf.Ceil(packs.Count / (float)cols) * (ch + 12) + 6, w - 20, 60); note.name = "Note"; if (game.Store.Message != "") note.text += "\n" + game.Store.Message;
            }
            Tall(c, Mathf.Ceil(n / (float)cols) * (ch + 12) + (t == 4 ? 70 : 0));
        }

        static void Price(RectTransform q, bool own, string earn, int gold, int runes)
        {
            if (own || earn != "") { Ui.At(Ui.Label(q, own ? "OWNED" : earn, 16, own ? Ui.Good : Ui.Dim, TextAnchor.MiddleRight, true), 1, 0, -12, -12, 150, 28); return; }
            Ui.At(Ui.Label(q, Num(gold > 0 ? gold : runes), 21, gold > 0 ? Ui.Gold : Ui.Mana, TextAnchor.MiddleRight, true), 1, 0, -12, -11, 80, 30); Ui.At(Ui.Icon(q, gold > 0 ? "coins" : "rune", gold > 0 ? Ui.Gold : Ui.Mana), 1, 0, gold > 999 ? -72 : -58, -15, 22, 22);
        }
    }
}
