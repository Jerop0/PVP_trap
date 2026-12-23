using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // All 2D drawing: menu, bars, buttons and result screen. Designed for a 720-high landscape screen.
    public class Hud
    {
        float unit, width, low;     // low = extra space at the bottom on tall screens
        Texture2D circle, ring;
        GUIStyle text, button;

        static readonly Color Panel = new Color(0.07f, 0.08f, 0.13f, 0.86f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.4f);
        static readonly Color Dim = new Color(0.72f, 0.76f, 0.85f);

        public void Begin()
        {
            if (circle == null)
            {
                circle = Disc(0f);
                ring = Disc(0.88f);
                text = new GUIStyle(GUI.skin.label) { wordWrap = true, padding = new RectOffset(0, 0, 0, 0) };
                button = new GUIStyle { normal = { background = Texture2D.whiteTexture } };
            }
            unit = Mathf.Min(Screen.height / 720f, Screen.width / 1080f);
            width = Screen.width / unit;
            low = Screen.height / unit - 720;
            GUI.matrix = Matrix4x4.Scale(new Vector3(unit, unit, 1));
        }

        static Texture2D Disc(float hole)
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = new Vector2(x - n / 2 + 0.5f, y - n / 2 + 0.5f).magnitude / (n / 2 - 1);
                    float a = Mathf.Clamp01((1 - r) * 40);
                    if (hole > 0) a *= Mathf.Clamp01((r - hole) * 40);
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        void Box(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; }

        void Label(Rect r, string s, int size, Color c, TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = false)
        {
            text.fontSize = size;
            text.alignment = anchor;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.normal.textColor = text.hover.textColor = c;
            GUI.Label(r, s, text);
        }

        bool Button(Rect r, string s, int size, Color back, Color front)
        {
            GUI.color = back;
            bool hit = GUI.Button(r, GUIContent.none, button);
            GUI.color = Color.white;
            Label(r, s, size, front, TextAnchor.MiddleCenter, true);
            return hit;
        }

        // ---------------- menu ----------------

        public enum Tap { None, Missions, Hunt, Pvp, Train, Shop, Hero }
        public string EnemyTag = "Bot ";      // text before the enemy's class in a fight

        public Tap Menu(ref ClassId pick, Profile all)
        {
            Label(new Rect(Screen.safeArea.xMin / unit + 26, 14, 400, 56), "RUNE TRAP", 44, Gold, TextAnchor.MiddleLeft, true);
            Purse(all);

            float w = 236, gap = 14, x = (width - (w * 4 + gap * 3)) / 2, y = 416 + low;
            for (int i = 0; i < 4; i++)
            {
                ClassInfo c = Classes.All[i];
                Progress p = all.Heroes[i];
                var r = new Rect(x + i * (w + gap), y, w, 190);
                bool on = (int)pick == i;
                if (Card(r, on)) pick = c.Id;
                Label(new Rect(r.x, r.y + 8, w, 30), c.Name, 24, on ? Gold : Color.white, TextAnchor.MiddleCenter, true);
                Label(new Rect(r.x, r.y + 38, w, 24), c.Role, 16, Dim);
                Label(new Rect(r.x + 14, r.y + 68, w - 28, 22), "Level " + p.Level, 18, Color.white, TextAnchor.MiddleLeft, true);
                Label(new Rect(r.x + 14, r.y + 68, w - 28, 22), "HP " + (c.Hp + c.HpPerLevel * (p.Level - 1)).ToString("0") + "   MP " + (c.Mana + c.ManaPerLevel * (p.Level - 1)).ToString("0"), 16, Dim, TextAnchor.MiddleRight);
                Box(new Rect(r.x + 14, r.y + 95, w - 28, 6), new Color(1, 1, 1, 0.15f));
                Box(new Rect(r.x + 14, r.y + 95, (w - 28) * Mathf.Clamp01((float)p.Xp / p.XpForNext), 6), Gold);
                Label(new Rect(r.x + 14, r.y + 106, w - 28, 22), "Weapon skill " + p.WeaponSkill + "    Magic " + p.MagicSkill, 16, Dim, TextAnchor.MiddleLeft);
                Label(new Rect(r.x + 14, r.y + 130, w - 28, 50), c.Abilities[0].Name + ", " + c.Abilities[1].Name + ", " + c.Abilities[2].Name, 17, Color.white, TextAnchor.UpperLeft);
            }

            y = 628 + low;
            float full = w * 4 + gap * 3, big = 232, small = (full - big - 50) / 5;
            if (Button(new Rect(x, y, big, 66), "PVP 1v1", 30, FightRed, Color.white)) return Tap.Pvp;
            x += big + 10;
            if (Button(new Rect(x, y, small, 66), "MISSIONS", 20, new Color(0.75f, 0.42f, 0.15f), Color.white)) return Tap.Missions;
            if (Button(new Rect(x + (small + 10), y, small, 66), "BOSS\nHUNT", 20, new Color(0.5f, 0.25f, 0.65f), Color.white)) return Tap.Hunt;
            if (Button(new Rect(x + (small + 10) * 2, y, small, 66), "TRAIN\nWITH BOT", 20, new Color(0.2f, 0.4f, 0.65f), Color.white)) return Tap.Train;
            if (Button(new Rect(x + (small + 10) * 3, y, small, 66), "HERO\n& SKILLS", 20, new Color(0.16f, 0.5f, 0.42f), Color.white)) return Tap.Hero;
            if (Button(new Rect(x + (small + 10) * 4, y, small, 66), "SHOP", 20, Gold, Color.black)) return Tap.Shop;
            return Tap.None;
        }

        static readonly Color FightRed = new Color(0.86f, 0.25f, 0.2f);

        void Purse(Profile p)
        {
            float right = Screen.safeArea.xMax / unit;
            Label(new Rect(right - 320, 18, 296, 32), p.Gold + " gold", 26, Gold, TextAnchor.MiddleRight, true);
            Label(new Rect(right - 320, 50, 296, 24), "Boss trophies " + p.TrophyCount + " / 4", 16, Dim, TextAnchor.MiddleRight);
        }

        bool Card(Rect r, bool on)
        {
            if (on) Box(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), Gold);
            Box(r, on ? new Color(0.13f, 0.15f, 0.25f, 1f) : Panel);
            GUI.color = Color.clear;
            bool hit = GUI.Button(r, GUIContent.none, button);
            GUI.color = Color.white;
            return hit;
        }

        bool Back()
        {
            return Button(new Rect(Screen.safeArea.xMin / unit + 24, 20, 110, 48), "Back", 20, Panel, Color.white);
        }

        // ---------------- pvp ----------------

        public enum PvpTap { None, Back, Online, Host, Join, Train, Cancel }
        string code = "";
        bool typing;

        public string Code { get { return code; } }
        public void ResetPvp() { code = ""; typing = false; }

        // waiting = we are looking for a player. myCode = what a friend types to join on Wi-Fi ("" when online).
        public PvpTap Pvp(Profile p, bool online, bool waiting, string myCode, string error)
        {
            if (Back()) { if (typing) { ResetPvp(); return PvpTap.None; } return PvpTap.Back; }
            var r = new Rect(width / 2 - 360, 330 + low, 720, 360);
            Box(r, Panel);
            Label(new Rect(r.x, r.y + 12, r.width, 40), "PVP 1v1", 32, Gold, TextAnchor.MiddleCenter, true);
            if (waiting)
            {
                bool wifi = myCode != "";
                Label(new Rect(r.x, r.y + 62, r.width, 36), "Waiting for a player...", 26, Color.white, TextAnchor.MiddleCenter, true);
                if (wifi) Label(new Rect(r.x, r.y + 100, r.width, 66), "Code " + myCode, 50, Gold, TextAnchor.MiddleCenter, true);
                Label(new Rect(r.x + 30, r.y + 172, r.width - 60, 56), wifi ? "Your friend taps Join on Wi-Fi and types this code. Both phones must be on the same Wi-Fi."
                    : "You can train with the bot. The match starts by itself when somebody joins.", 19, Dim);
                if (Button(new Rect(r.x + 30, r.yMax - 96, 420, 68), "Train with bot while waiting", 23, new Color(0.2f, 0.4f, 0.65f), Color.white)) return PvpTap.Train;
                if (Button(new Rect(r.xMax - 240, r.yMax - 96, 210, 68), "Cancel", 23, new Color(0.25f, 0.28f, 0.4f), Color.white)) return PvpTap.Cancel;
                return PvpTap.None;
            }
            if (typing) return Keypad(r);

            Label(new Rect(r.x + 30, r.y + 56, r.width - 60, 50), "A real opponent. Everybody fights at level " + NetConfig.DuelLevel + " without gear power, so skill decides.", 19, Dim);
            Label(new Rect(r.x, r.y + 108, r.width, 26), error != "" ? error : "Wins " + p.PvpWins + "    Losses " + p.PvpLosses, 20, error != "" ? new Color(1f, 0.55f, 0.5f) : Color.white, TextAnchor.MiddleCenter, true);
            if (Button(new Rect(r.x + 30, r.y + 146, r.width - 60, 84), online ? "PLAY ONLINE" : "PLAY ONLINE (coming soon)", 30, online ? FightRed : new Color(0.22f, 0.23f, 0.3f), online ? Color.white : Dim) && online) return PvpTap.Online;
            if (Button(new Rect(r.x + 30, r.y + 248, 322, 84), "Host on Wi-Fi", 25, new Color(0.2f, 0.4f, 0.65f), Color.white)) return PvpTap.Host;
            if (Button(new Rect(r.xMax - 352, r.y + 248, 322, 84), "Join on Wi-Fi", 25, new Color(0.2f, 0.4f, 0.65f), Color.white)) { typing = true; code = ""; }
            return PvpTap.None;
        }

        PvpTap Keypad(Rect r)
        {
            Label(new Rect(r.x + 30, r.y + 66, 290, 60), "Type the code from your friend's screen", 21, Dim);
            Box(new Rect(r.x + 30, r.y + 138, 290, 74), new Color(0, 0, 0, 0.5f));
            Label(new Rect(r.x + 30, r.y + 138, 290, 74), code, code.Length > 6 ? 30 : 48, Color.white, TextAnchor.MiddleCenter, true);
            const string keys = "123456789.0<";
            for (int i = 0; i < 12; i++)
            {
                var k = new Rect(r.x + 350 + i % 3 * 116, r.y + 60 + i / 3 * 72, 108, 64);
                if (!Button(k, keys[i] == '<' ? "Del" : keys[i].ToString(), 28, new Color(0.25f, 0.28f, 0.4f), Color.white)) continue;
                if (keys[i] == '<') code = code.Length > 0 ? code.Substring(0, code.Length - 1) : "";
                else if (code.Length < 15) code += keys[i];
            }
            return Button(new Rect(r.x + 30, r.y + 248, 290, 84), "Join", 28, code != "" ? FightRed : new Color(0.22f, 0.23f, 0.3f), Color.white) && code != "" ? PvpTap.Join : PvpTap.None;
        }

        public void Searching(bool menu)
        {
            Label(new Rect(width / 2 - 200, menu ? 26 : 124, 400, 28), "Looking for a player...", 19, Gold, TextAnchor.MiddleCenter, true);
        }

        // ---------------- hero page ----------------

        // Returns true for back.
        public bool Hero(Profile all, ClassId id)
        {
            ClassInfo c = Classes.Get(id);
            Progress p = all.Heroes[(int)id];
            Power power = all.PowerOf(id);
            float w = Mathf.Min(720, width - 400), x = Screen.safeArea.xMax / unit - w - 20;
            Box(new Rect(x - 16, 84, w + 32, 616 + low), Panel);
            Label(new Rect(x, 14, w, 40), c.Name, 34, Color.white, TextAnchor.MiddleLeft, true);
            Label(new Rect(x, 52, w, 26), c.Role, 18, new Color(0.92f, 0.94f, 1f), TextAnchor.MiddleLeft);
            Purse(all);

            float half = (w - 20) / 2, y = 96;
            Meter(new Rect(x, y, half, 46), "Level " + p.Level, p.Level >= Progress.MaxLevel ? "Max" : p.Xp + " / " + p.XpForNext + " XP", (float)p.Xp / p.XpForNext, Gold);
            Meter(new Rect(x, y + 52, half, 46), "Weapon skill " + p.WeaponSkill, "trains when you hit", (float)p.WeaponTries / Progress.TriesForNext(p.WeaponSkill), new Color(1f, 0.5f, 0.35f));
            Meter(new Rect(x, y + 104, half, 46), "Magic skill " + p.MagicSkill, "trains when you cast", (float)p.MagicTries / Progress.TriesForNext(p.MagicSkill), new Color(0.45f, 0.65f, 1f));

            float x2 = x + half + 20;
            var me = new Fighter { Progress = p };
            Row(x2, y, half, "Health", (c.Hp + c.HpPerLevel * (p.Level - 1)).ToString("0"));
            Row(x2, y + 25, half, "Mana", (c.Mana + c.ManaPerLevel * (p.Level - 1)).ToString("0"));
            Row(x2, y + 50, half, "Attack", (c.AttackDamage * me.WeaponPower).ToString("0") + "  every " + c.AttackDelay.ToString("0.0") + "s");
            Row(x2, y + 75, half, "Walking speed", c.Speed.ToString("0.0"));
            Row(x2, y + 100, half, "Mission bonus", "+" + ((power.Damage - 1) * 100).ToString("0") + "% dmg  +" + ((power.Health - 1) * 100).ToString("0") + "% hp");
            Row(x2, y + 125, half, "PvP / best hunt", all.PvpWins + " W  " + all.PvpLosses + " L  /  " + all.HuntBest);

            Label(new Rect(x, 256, w, 30), "Skills", 23, Gold, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < 3; i++)
            {
                Ability a = c.Abilities[i];
                var r = new Rect(x, 292 + i * 133, w, 123);
                Box(r, new Color(0.13f, 0.15f, 0.25f, 1f));
                Color col = Effects.ColorOf(a.Effect);
                GUI.color = new Color(col.r * 0.55f, col.g * 0.55f, col.b * 0.55f);
                GUI.DrawTexture(new Rect(r.x + 14, r.y + 19, 84, 84), circle);
                GUI.color = col;
                GUI.DrawTexture(new Rect(r.x + 14, r.y + 19, 84, 84), ring);
                GUI.color = Color.white;
                Label(new Rect(r.x + 14, r.y + 19, 84, 84), (i + 1).ToString(), 36, Color.white, TextAnchor.MiddleCenter, true);
                Label(new Rect(r.x + 116, r.y + 10, w - 130, 30), a.Name, 23, Color.white, TextAnchor.MiddleLeft, true);
                Label(new Rect(r.x + 116, r.y + 42, w - 130, 44), Classes.Describe(a), 18, Dim, TextAnchor.UpperLeft);
                float s = Classes.Strength(a, p);
                string facts = "Mana " + a.Mana.ToString("0") + "     Cooldown " + a.Cooldown.ToString("0.#") + "s";
                if (s > 0) facts = (a.Effect == Effect.Heal ? "Heals " : a.Effect == Effect.TripleShot ? "Damage 3 x " : "Damage ") + s.ToString("0") + "     " + facts;
                Label(new Rect(r.x + 116, r.y + 90, w - 130, 26), facts, 17, new Color(0.65f, 0.85f, 1f), TextAnchor.MiddleLeft, true);
            }
            return Back();
        }

        void Row(float x, float y, float w, string name, string value)
        {
            Label(new Rect(x, y, w, 24), name, 17, Dim, TextAnchor.MiddleLeft);
            Label(new Rect(x, y, w, 24), value, 18, Color.white, TextAnchor.MiddleRight, true);
        }

        void Meter(Rect r, string name, string side, float v, Color c)
        {
            Label(new Rect(r.x, r.y, r.width, 26), name, 19, Color.white, TextAnchor.MiddleLeft, true);
            Label(new Rect(r.x, r.y, r.width, 26), side, 15, Dim, TextAnchor.MiddleRight);
            Bar(new Rect(r.x, r.y + 29, r.width, 9), v, c, false);
        }

        // Returns 0..2 for the difficulty, -1 for nothing, -2 for back.
        public int Train()
        {
            if (Back()) return -2;
            var r = new Rect(width / 2 - 360, 410 + low, 720, 230);
            Box(r, Panel);
            Label(new Rect(r.x, r.y + 14, r.width, 36), "Train with bot", 28, Gold, TextAnchor.MiddleCenter, true);
            Label(new Rect(r.x + 30, r.y + 52, r.width - 60, 50), "A random class at your level. Gear is switched off, so it is a fair duel.", 18, Dim);
            string[] names = { "Easy", "Normal", "Hard" };
            for (int i = 0; i < 3; i++)
                if (Button(new Rect(r.x + 30 + i * 225, r.y + 125, 210, 70), names[i], 24, i == 2 ? FightRed : new Color(0.2f, 0.4f, 0.65f), Color.white)) return i;
            return -1;
        }

        // Returns the mission number, -1 for nothing, -2 for back.
        public int MissionList(Profile p)
        {
            Box(new Rect(0, 0, width, 720 + low), new Color(0.03f, 0.04f, 0.08f, 0.8f));
            Label(new Rect(0, 18, width, 50), "MISSIONS", 38, Gold, TextAnchor.MiddleCenter, true);
            Purse(p);
            float w = 236, gap = 14, x = (width - (w * 4 + gap * 3)) / 2;
            for (int c = 0; c < 4; c++)
            {
                Label(new Rect(x + c * (w + gap), 100, w, 30), Missions.Chapters[c], 22, Color.white, TextAnchor.MiddleCenter, true);
                for (int i = 0; i < 3; i++)
                {
                    int n = c * 3 + i;
                    Mission m = Missions.All[n];
                    bool open = n <= p.MissionsDone, done = n < p.MissionsDone, boss = m.Boss >= 0;
                    var r = new Rect(x + c * (w + gap), 140 + i * 180, w, 164);
                    bool hit = Card(r, n == p.MissionsDone);
                    float a = open ? 1 : 0.35f;
                    Label(new Rect(r.x, r.y + 12, w, 24), boss ? "BOSS" : "Mission " + (n + 1), 17, boss ? new Color(1f, 0.45f, 0.4f, a) : new Color(Dim.r, Dim.g, Dim.b, a), TextAnchor.MiddleCenter, true);
                    Label(new Rect(r.x, r.y + 38, w, 34), m.Name, 25, new Color(1, 1, 1, a), TextAnchor.MiddleCenter, true);
                    Label(new Rect(r.x, r.y + 76, w, 24), "Enemy level " + m.Level, 17, new Color(Dim.r, Dim.g, Dim.b, a));
                    string state = !open ? "Locked" : done ? "Done. Replay: " + m.Gold / 2 + " gold" : m.Gold + " gold" + (boss ? " + trophy" : "");
                    Label(new Rect(r.x, r.y + 118, w, 26), state, 18, done ? new Color(0.45f, 0.9f, 0.5f) : new Color(Gold.r, Gold.g, Gold.b, a), TextAnchor.MiddleCenter, true);
                    if (hit && open) return n;
                }
            }
            return Back() ? -2 : -1;
        }

        // Returns 1 when something was bought or put on, 2 when there is not enough gold, -2 for back.
        public int ShopPage(Profile p, ClassId c)
        {
            float w = Mathf.Min(720, width - 400), x = Screen.safeArea.xMax / unit - w - 20;
            Box(new Rect(x - 16, 84, w + 32, 616 + low), Panel);
            Label(new Rect(x, 20, w, 50), Classes.Get(c).Name + " shop", 32, Color.white, TextAnchor.MiddleLeft, true);
            Purse(p);
            int result = 0;
            string[] titles = { "Weapons", "Armour", "Outfits (looks only)" };
            for (int k = 0; k < 3; k++)
            {
                var kind = (ShopKind)k;
                float y = 94 + k * 200;
                Label(new Rect(x, y, w, 28), titles[k], 21, Gold, TextAnchor.MiddleLeft, true);
                int n = kind == ShopKind.Weapon ? Shop.Weapons[(int)c].Length : kind == ShopKind.Armour ? Shop.Armours.Length : Shop.Outfits.Length;
                float cw = (w - 10 * (n - 1)) / n;
                for (int i = 0; i < n; i++)
                {
                    var r = new Rect(x + i * (cw + 10), y + 36, cw, 146);
                    bool on = p.Worn(c, kind) == i, own = p.Owns(c, kind, i);
                    int price = Profile.Price(c, kind, i);
                    bool hit = Card(r, on);
                    string name, info = "";
                    if (kind == ShopKind.Weapon) { name = Shop.Weapons[(int)c][i].Name; info = i == 0 ? "Basic" : "+" + Shop.Weapons[(int)c][i].Damage + "% damage"; }
                    else if (kind == ShopKind.Armour) { name = Shop.Armours[i].Name; info = i == 0 ? "Basic" : "+" + Shop.Armours[i].Health + "% health"; }
                    else { name = Shop.Outfits[i].Name; Box(new Rect(r.x + r.width / 2 - 20, r.y + 54, 40, 34), Look.Rgb(Shop.Outfits[i].Tint)); }
                    Label(new Rect(r.x + 4, r.y + 6, cw - 8, 46), name, 19, Color.white, TextAnchor.MiddleCenter, true);
                    Label(new Rect(r.x, r.y + 56, cw, 26), info, 17, Dim);
                    Label(new Rect(r.x, r.y + 104, cw, 28), on ? "Wearing" : own ? "Put on" : price + " gold", 18, on ? new Color(0.45f, 0.9f, 0.5f) : own ? Color.white : p.Gold >= price ? Gold : new Color(1f, 0.5f, 0.45f), TextAnchor.MiddleCenter, true);
                    if (hit && !on) result = p.BuyOrWear(c, kind, i) ? 1 : 2;
                }
            }
            return Back() ? -2 : result;
        }

        public void Notice(string s, float alpha)
        {
            Label(new Rect(0, 650 + low, width * 0.45f, 40), s, 22, new Color(1f, 0.6f, 0.5f, alpha), TextAnchor.MiddleCenter, true);
        }

        // ---------------- fight ----------------

        public void Fight(Duel d, Controls input, Camera cam, FighterView[] views, Effects fx, string note)
        {
            float left = Screen.safeArea.xMin / unit, right = Screen.safeArea.xMax / unit;
            Bars(d.Fighters[0], new Rect(left + 24, 18, 380, 70), false);
            Bars(d.Fighters[1], new Rect(right - 24 - 380, 18, 380, 70), true);
            Label(new Rect(0, 16, width, 40), Mathf.FloorToInt(d.Time) + "s", 28, d.Radius < Duel.StartRadius ? new Color(1f, 0.45f, 0.35f) : Color.white, TextAnchor.MiddleCenter, true);
            if (d.Radius >= Duel.StartRadius) Label(new Rect(0, 52, width, 24), note, 18, Dim);
            else Label(new Rect(0, 52, width, 24), "The ring is closing!", 18, new Color(1f, 0.6f, 0.5f));

            for (int i = 0; i < 2; i++)
            {
                Fighter f = d.Fighters[i];
                Vector3 s = cam.WorldToScreenPoint(views[i].Root.position + Vector3.up * (views[i].Height + 0.6f));
                if (!f.Alive || s.z < 0) continue;
                var r = new Rect(s.x / unit - 42, (Screen.height - s.y) / unit, 84, 9);
                Box(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0, 0, 0, 0.7f));
                Box(new Rect(r.x, r.y, r.width * f.Hp / f.MaxHp, r.height), i == 0 ? new Color(0.3f, 0.9f, 0.4f) : new Color(0.95f, 0.3f, 0.3f));
            }
            foreach (Effects.Number n in fx.Numbers)
            {
                Vector3 s = cam.WorldToScreenPoint(n.Pos);
                Color c = n.Color; c.a = 1 - n.Age / 0.8f;
                var r = new Rect(s.x / unit - 70, (Screen.height - s.y) / unit - 16, 140, 32);
                Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), n.Text, 26, new Color(0, 0, 0, c.a), TextAnchor.MiddleCenter, true);
                Label(r, n.Text, 26, c, TextAnchor.MiddleCenter, true);
            }

            Disk(input.StickCentre, input.StickRadius, ring, new Color(1, 1, 1, input.StickOn ? 0.6f : 0.3f));
            Disk(input.StickKnob, input.StickRadius * 0.42f, circle, new Color(1, 1, 1, input.StickOn ? 0.75f : 0.35f));
            Fighter me = d.Fighters[0];
            for (int i = 0; i < 3; i++)
            {
                Ability a = me.Class.Abilities[i];
                Color c = Effects.ColorOf(a.Effect);
                bool ready = d.Ready(me, i);
                Vector2 p = input.ButtonPos[i];
                Disk(p, input.ButtonRadius, circle, ready ? new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, 0.92f) : new Color(0.1f, 0.1f, 0.14f, 0.85f));
                Disk(p, input.ButtonRadius, ring, ready ? c : new Color(c.r, c.g, c.b, 0.3f));
                float rad = input.ButtonRadius / unit;
                var r = new Rect(p.x / unit - rad, (Screen.height - p.y) / unit - rad, rad * 2, rad * 2);
                if (me.Cooldowns[i] > 0) Label(r, me.Cooldowns[i].ToString("0.0"), 30, Color.white, TextAnchor.MiddleCenter, true);
                else Label(new Rect(r.x + 14, r.y, r.width - 28, r.height), a.Name, 19, ready ? Color.white : new Color(1, 1, 1, 0.4f), TextAnchor.MiddleCenter, true);
                Label(new Rect(r.x, r.yMax - 32, r.width, 20), a.Mana.ToString("0"), 14, new Color(0.6f, 0.8f, 1f, 0.9f));
            }
        }

        void Disk(Vector2 screen, float radius, Texture2D t, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(new Rect((screen.x - radius) / unit, (Screen.height - screen.y - radius) / unit, radius * 2 / unit, radius * 2 / unit), t);
            GUI.color = Color.white;
        }

        void Bars(Fighter f, Rect r, bool mirror)
        {
            Box(r, Panel);
            Label(new Rect(r.x + 10, r.y + 3, r.width - 20, 22), (!mirror ? "You: " : f.Class.Monster ? "" : EnemyTag) + f.Class.Name + "  Lv " + f.Progress.Level, 17, Color.white, mirror ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, true);
            Bar(new Rect(r.x + 10, r.y + 27, r.width - 20, 20), f.Hp / f.MaxHp, mirror ? new Color(0.88f, 0.27f, 0.27f) : new Color(0.25f, 0.75f, 0.35f), mirror);
            Label(new Rect(r.x + 10, r.y + 27, r.width - 20, 20), Mathf.CeilToInt(f.Hp) + " / " + Mathf.CeilToInt(f.MaxHp), 15, Color.white);
            Bar(new Rect(r.x + 10, r.y + 51, r.width - 20, 11), f.Mana / f.MaxMana, new Color(0.3f, 0.5f, 0.95f), mirror);
        }

        void Bar(Rect r, float v, Color c, bool mirror)
        {
            Box(r, new Color(0, 0, 0, 0.6f));
            float w = r.width * Mathf.Clamp01(v);
            Box(new Rect(mirror ? r.xMax - w : r.x, r.y, w, r.height), c);
        }

        public bool Quit()
        {
            return Button(new Rect(width / 2 - 45, 84, 90, 36), "Leave", 16, new Color(0, 0, 0, 0.45f), Dim);
        }

        public void Boss(string details)
        {
            Label(new Rect(0, 170, width, 60), "BOSS BEATEN", 50, Gold, TextAnchor.MiddleCenter, true);
            Label(new Rect(0, 235, width, 130), details + "\nNext boss is coming...", 22, Color.white, TextAnchor.UpperCenter);
        }

        public void Countdown(float left, string title)
        {
            Label(new Rect(0, 170, width, 50), title, 34, Color.white, TextAnchor.MiddleCenter, true);
            Label(new Rect(0, 230, width, 160), left > 0.6f ? Mathf.CeilToInt(left - 0.6f).ToString() : "FIGHT!", 110, Gold, TextAnchor.MiddleCenter, true);
        }

        // ---------------- result ---------------- (1 = again, 2 = menu)

        public int Result(string title, bool good, string details, string again)
        {
            var r = new Rect(width / 2 - 270, 180, 540, 350);
            Box(r, Panel);
            Label(new Rect(r.x, r.y + 18, r.width, 70), title, 56, good ? Gold : new Color(1f, 0.4f, 0.35f), TextAnchor.MiddleCenter, true);
            Label(new Rect(r.x + 30, r.y + 95, r.width - 60, 155), details, 20, Color.white);
            if (Button(new Rect(r.x + 30, r.yMax - 88, 230, 62), again, 22, FightRed, Color.white)) return 1;
            if (Button(new Rect(r.xMax - 260, r.yMax - 88, 230, 62), "Menu", 22, new Color(0.25f, 0.28f, 0.4f), Color.white)) return 2;
            return 0;
        }
    }
}
