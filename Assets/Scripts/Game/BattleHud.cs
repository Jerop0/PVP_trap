using System;
using System.Collections.Generic;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RuneTrap
{
    // Everything on the screen during a fight. The middle stays free.
    public class BattleHud
    {
        class Tag { public RectTransform Root; public Ui.Meter Bar, Ammo; public Text Name; }
        class Key { public RectTransform Root; public Image Face, Icon, Ring, Cool; public Text Time, Cost; public bool WasReady; public float Pop; }

        readonly Ui ui;
        readonly RectTransform root, world;
        readonly Ui.Meter hp, mana, foeHp, cast;
        readonly Text heroName, foeName, clock, task, banner, small, warning, ping, count;
        float countAge = 9;
        readonly Image[] phases = new Image[3];
        readonly RectTransform foePanel, stick, knob, cancel;
        readonly Image hurt;
        readonly Key[] keys = new Key[Controls.Buttons];
        readonly List<Tag> tags = new List<Tag>();
        readonly List<Text> numbers = new List<Text>();
        readonly RectTransform pointer;
        // the gun
        readonly RectTransform fire, fireKnob, card, load;
        readonly Image gunNow, gunOther, loadRing, hidden;
        readonly Text ammo;
        readonly Image[] arcs = new Image[3];
        readonly float[] arcAge = { 9, 9, 9 }, arcTurn = new float[3];
        int nextArc, shownGun = -1;
        float bannerLeft, hurtNow;
        int lastFoe = -1;
        public readonly MatchHud Match;             // only in battles
        readonly BattleInfo info;

        public BattleHud(Ui ui, Duel d, string name, Action pause, BattleInfo info = null)
        {
            this.ui = ui;
            this.info = info;
            root = Ui.Rect("Battle", ui.Safe);
            root.SetAsFirstSibling();
            world = Ui.Rect("Battle world", ui.Full);
            hurt = Ui.Image(world, Art.Hoop, new Color(1, 0.1f, 0.1f, 0));
            Ui.Fill(hurt, -260, -200, -260, -200);
            for (int i = 0; i < arcs.Length; i++) { arcs[i] = Ui.Image(world, Art.HurtArc, Color.clear); arcs[i].rectTransform.anchorMin = arcs[i].rectTransform.anchorMax = arcs[i].rectTransform.pivot = new Vector2(0.5f, 0.5f); arcs[i].rectTransform.sizeDelta = new Vector2(440, 440); }
            ClassInfo c = d.Fighters[0].Class;

            RectTransform me = Ui.Put(Ui.Box(root, new Color(0.06f, 0.09f, 0.15f, 0.92f), Color.clear, false), 14, 12, 352, 74);
            Ui.Put(Ui.Spell(me, c.Name, Effects.ColorOf(c.Abilities[0].Effect)), 8, 8, 58, 58);
            heroName = Ui.Put(Ui.Label(me, name + "  " + d.Fighters[0].Progress.Level, 17, Ui.Text, TextAnchor.MiddleLeft, true), 76, 5, 264, 20);
            hp = Ui.Bar(me, Ui.Good, true, 15); Ui.Put(hp.Root, 74, 27, 268, 22);
            mana = Ui.Bar(me, Ui.Mana); Ui.Put(mana.Root, 74, 52, 268, 13);

            foePanel = Ui.At(Ui.Rect("Foe", root), 0.5f, 1, info != null ? 0 : 40, info != null ? 74 : 10, 470, 84);
            foeName = Ui.Put(Ui.Label(foePanel, "", 20, Ui.Text, TextAnchor.MiddleCenter, true), 0, 0, 470, 24);
            Ui.Shade(foeName, 0.8f);
            foeHp = Ui.Bar(foePanel, Ui.Bad, true, 14); Ui.Put(foeHp.Root, 0, 26, 470, 20);
            for (int i = 0; i < 3; i++) phases[i] = Ui.Put(Ui.Image(foePanel, Art.Icon("skull"), Ui.Bad), 474 + i * 22, 27, 18, 18);
            cast = Ui.Bar(foePanel, new Color(1f, 0.6f, 0.25f), false, 14); Ui.Put(cast.Root, 85, 50, 300, 20);

            clock = Ui.At(Ui.Label(root, "", 24, Ui.Text, TextAnchor.MiddleRight, true), 1, 1, -84, 16, 90, 30);
            Ui.Shade(clock, 0.8f);
            ping = Ui.At(Ui.Label(root, "", 14, Ui.Dim, TextAnchor.MiddleRight), 1, 1, -16, 70, 160, 18);
            task = Ui.Put(Ui.Label(root, "", 19, Ui.Gold, TextAnchor.MiddleLeft, true), 18, 92, 430, 26);
            Ui.Shade(task, 0.9f);
            Ui.At(ui.Button(root, "", Ui.Style.Quiet, pause, "pause"), 1, 1, -14, 12, 54, 50);

            hidden = Ui.At(Ui.Icon(root, "eye", new Color(0.45f, 1f, 0.75f)), 0.5f, 0, 0, -26, 40, 40);
            if (info != null) { Match = new MatchHud(ui, root, info); clock.gameObject.SetActive(false); task.gameObject.SetActive(false); Ui.At(ping, 1, 1, -76, 28, 90, 18); }

            banner = Ui.At(Ui.Title(root, "", 60, Ui.Gold, TextAnchor.MiddleCenter), 0.5f, 1, 0, 170, 1000, 80);
            small = Ui.At(Ui.Label(root, "", 24, Ui.Text, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 246, 900, 60);
            Ui.Shade(small, 0.9f);
            count = Ui.At(Ui.Title(root, "", 120, Ui.Text, TextAnchor.MiddleCenter), 0.5f, 0.5f, 0, 60, 700, 160);
            warning = Ui.At(Ui.Label(root, "", 20, Ui.Bad, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 112, 700, 26);
            Ui.Shade(warning, 0.9f);

            stick = Round(world, Art.Hoop, new Color(1, 1, 1, 0.35f));
            Ui.Fill(Ui.Image(stick, Art.Disc, new Color(0.06f, 0.1f, 0.18f, 0.5f)));
            knob = Round(world, Art.Disc, new Color(0.85f, 0.92f, 1f, 0.55f));
            cancel = Round(world, Art.Disc, new Color(0.35f, 0.1f, 0.1f, 0.85f));
            Ui.Fill(Ui.Icon(cancel, "cross", Ui.Text), 22, 22, 22, 22);
            fire = Round(world, Art.Hoop, new Color(1, 1, 1, 0.4f));
            Ui.Fill(Ui.Image(fire, Art.Disc, new Color(0.16f, 0.08f, 0.05f, 0.5f)));
            fireKnob = Round(world, Art.Disc, new Color(1f, 0.72f, 0.5f, 0.6f));
            Ui.Fill(Ui.Icon(fireKnob, "Hunter's Mark", new Color(0.25f, 0.1f, 0.05f, 0.85f)), 14, 14, 14, 14);
            card = Round(world, Art.Disc, new Color(0.08f, 0.12f, 0.2f, 0.92f));
            Ui.Fill(Ui.Image(card, Art.Hoop, new Color(0.6f, 0.75f, 0.95f, 0.8f)));
            gunNow = Ui.At(Ui.Image(card, null, Color.white), 0.5f, 0.5f, 0, -12, 92, 46);
            ammo = Ui.At(Ui.Label(card, "", 25, Ui.Text, TextAnchor.MiddleCenter, true), 0.5f, 0, 0, -10, 90, 30); Ui.Shade(ammo, 0.9f);
            gunOther = Ui.At(Ui.Image(card, null, new Color(0.7f, 0.75f, 0.85f, 0.85f)), 0.5f, 1, 34, -10, 56, 28);
            load = Round(world, Art.Disc, new Color(0.08f, 0.12f, 0.2f, 0.92f));
            Ui.Fill(Ui.Icon(load, "reload", Ui.Text), 14, 14, 14, 14);
            loadRing = Ui.Fill(Ui.Image(load, Art.Hoop, Ui.Gold));
            loadRing.type = Image.Type.Filled; loadRing.fillMethod = Image.FillMethod.Radial360; loadRing.fillOrigin = 2;
            for (int i = 0; i < keys.Length; i++) keys[i] = MakeKey(d.Fighters[0].Kit[i], i);
            pointer = Round(world, Art.Icon("next"), Ui.Gold);
            pointer.sizeDelta = new Vector2(34, 34);
        }

        static RectTransform Round(Transform parent, Sprite s, Color c)
        {
            RectTransform r = Ui.Image(parent, s, c).rectTransform;
            r.anchorMin = r.anchorMax = Vector2.zero;
            r.pivot = new Vector2(0.5f, 0.5f);
            return r;
        }

        Key MakeKey(Ability a, int i)
        {
            Color c = i == Fighter.DodgeSlot ? new Color(0.75f, 0.85f, 1f) : i == Fighter.UltimateSlot ? Ui.Gold : Effects.ColorOf(a.Effect);
            var k = new Key { Root = Round(world, Art.Disc, new Color(c.r * 0.3f, c.g * 0.3f, c.b * 0.36f, 0.92f)) };
            k.Face = k.Root.GetComponent<Image>();
            k.Icon = Ui.Fill(Ui.Icon(k.Root, a.Name, Color.Lerp(c, Color.white, 0.4f)), 16, 14, 16, 18);
            k.Cool = Ui.Fill(Ui.Image(k.Root, Art.Disc, new Color(0.02f, 0.03f, 0.06f, 0.78f)));
            k.Cool.type = Image.Type.Filled; k.Cool.fillMethod = Image.FillMethod.Radial360; k.Cool.fillOrigin = 2; k.Cool.fillClockwise = false;
            k.Ring = Ui.Fill(Ui.Image(k.Root, Art.Hoop, c));
            k.Time = Ui.Label(k.Root, "", i == 4 ? 20 : 28, Ui.Text, TextAnchor.MiddleCenter, true); Ui.Shade(k.Time, 0.9f);
            k.Cost = Ui.Label(k.Root, a.Mana > 0 ? a.Mana.ToString("0") : "", 14, new Color(0.7f, 0.85f, 1f), TextAnchor.LowerCenter, true); Ui.Fill(k.Cost, 0, 0, 0, 6); Ui.Shade(k.Cost, 0.9f);
            return k;
        }

        public void Destroy() { if (Match != null) Match.Destroy(); UnityEngine.Object.Destroy(root.gameObject); UnityEngine.Object.Destroy(world.gameObject); }

        public void Banner(string title, string text, Color c, float seconds)
        {
            banner.text = Words.T(title); banner.color = c;
            small.text = text;
            bannerLeft = seconds;
            banner.transform.localScale = Vector3.one * (Settings.Calm ? 1 : 1.35f);
        }

        // The countdown in the middle.
        public void Count(string text) { count.text = Words.T(text); countAge = 0; }

        // from: where the hit came from, seen from the hero. An arc in the middle of the screen points there.
        public void HeroHurt(float share, Vector3 from)
        {
            hurtNow = Mathf.Min(1, hurtNow + 0.12f + share * 3);
            if (from.sqrMagnitude < 0.01f) return;
            float turn = -Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
            for (int i = 0; i < arcs.Length; i++) if (arcAge[i] < 0.9f && Mathf.Abs(Mathf.DeltaAngle(arcTurn[i], turn)) < 25) { arcAge[i] = 0; arcTurn[i] = turn; return; }
            arcAge[nextArc] = 0;
            arcTurn[nextArc] = turn;
            nextArc = (nextArc + 1) % arcs.Length;
        }

        Vector2 Place(Vector2 screen) { return screen / Mathf.Max(0.01f, ui.Canvas.scaleFactor); }

        // ---------------- every frame ----------------

        public void Draw(Duel d, Controls input, Camera cam, Dictionary<int, FighterView> views, Effects fx, FieldInfo field, float time, string note, int latency)
        {
            float scale = ui.Canvas.scaleFactor;
            Fighter me = d.Fighters[0];
            hp.Set(me.Hp / me.MaxHp);
            hp.Label.text = Mathf.CeilToInt(me.Hp) + " / " + Mathf.CeilToInt(me.MaxHp);
            hp.Front.color = me.Hp < me.MaxHp * 0.3f ? Color.Lerp(Ui.Bad, Color.white, Mathf.PingPong(Time.time * 3, 0.4f)) : Ui.Good;
            mana.Set(me.Mana / me.MaxMana, true);
            hurtNow = Mathf.Max(0, hurtNow - Time.deltaTime * 2.5f);
            hurt.color = new Color(1, 0.1f, 0.1f, hurtNow * 0.5f);
            for (int i = 0; i < arcs.Length; i++)
            {
                arcAge[i] += Time.deltaTime;
                arcs[i].color = new Color(1f, 0.32f, 0.26f, Mathf.Clamp01(1 - arcAge[i] / 0.9f) * 0.85f);
                arcs[i].rectTransform.localRotation = Quaternion.Euler(0, 0, arcTurn[i]);
            }
            hidden.enabled = me.Hidden && me.Alive;
            if (Match != null) Match.Draw(d);

            Fighter foe = Leader(d);
            if (info != null && (foe == null || !foe.Class.Boss)) foe = null;
            foePanel.gameObject.SetActive(foe != null);
            if (foe != null)
            {
                if (foe.Index != lastFoe) { lastFoe = foe.Index; foeHp.Set(1, true); }
                foeName.text = foe.Class.Name + "  " + foe.Progress.Level;
                foeHp.Set(foe.Hp / foe.MaxHp);
                foeHp.Label.text = foe.Has(Status.Fortress) ? Words.T("Protected") : Mathf.CeilToInt(foe.Hp / foe.MaxHp * 100) + "%";
                foeHp.Front.color = foe.Has(Status.Fortress) || foe.Has(Status.Immune) ? new Color(0.6f, 0.55f, 0.85f) : Ui.Bad;
                for (int i = 0; i < 3; i++) { phases[i].enabled = foe.Class.Boss; phases[i].color = i < foe.Phase ? Ui.Bad : new Color(0.3f, 0.35f, 0.45f, 0.8f); }
                bool casting = foe.Casting && foe.CastSlot < foe.Kit.Length;
                cast.Root.gameObject.SetActive(casting);
                if (casting) { cast.Set(1 - foe.CastTime / Mathf.Max(0.01f, foe.CastTotal), true); cast.Label.text = foe.Kit[foe.CastSlot].Name; }
            }
            clock.text = Ui.Time(time);
            ping.text = latency >= 0 ? latency + " ms" : "";
            ping.color = latency > 180 ? Ui.Bad : Ui.Dim;
            task.text = field != null ? field.Line : note;
            bool closing = d.Radius < d.Arena.Radius - 0.05f;
            warning.text = closing ? "The ring is closing!" : "";

            countAge += Time.deltaTime;
            SetAlpha(count, Mathf.Clamp01(1.8f - countAge * 2));
            count.transform.localScale = Vector3.one * (Settings.Calm ? 1 : 1 + 0.6f * Mathf.Clamp01(1 - countAge * 5));
            bannerLeft -= Time.deltaTime;
            float show = Mathf.Clamp01(bannerLeft * 3);
            SetAlpha(banner, show); SetAlpha(small, show);
            banner.transform.localScale = Vector3.one * Mathf.MoveTowards(banner.transform.localScale.x, 1, Time.deltaTime * 2.5f);

            Tags(d, cam, views, foe);
            Numbers(fx, cam);
            Point(field, cam, me);

            float r = input.StickRadius / scale;
            stick.anchoredPosition = Place(input.StickCentre); stick.sizeDelta = Vector2.one * r * 2;
            knob.anchoredPosition = Place(input.StickKnob); knob.sizeDelta = Vector2.one * r * 0.85f;
            stick.GetComponent<Image>().color = new Color(1, 1, 1, input.StickOn ? 0.6f : 0.28f);
            cancel.gameObject.SetActive(input.Aiming >= 0 && input.Dragging);
            cancel.anchoredPosition = Place(input.CancelPos); cancel.sizeDelta = Vector2.one * (input.CancelRadius / scale * (input.Cancelling ? 2.6f : 2));
            for (int i = 0; i < keys.Length; i++) DrawKey(keys[i], d, me, i, input, scale);
            DrawGun(me, input, scale);
        }

        void DrawGun(Fighter me, Controls input, float scale)
        {
            bool on = me.Armed;
            foreach (RectTransform t in new[] { fire, fireKnob, card, load }) if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
            if (!on) return;
            GunDef g = me.Gun;
            int left = me.Ammo[me.Held];
            bool dry = g.Magazine > 0 && (left == 0 || me.Reloading > 0);
            float r = input.FireRadius / scale;
            fire.anchoredPosition = Place(input.FireCentre); fire.sizeDelta = Vector2.one * r * 2;
            fire.GetComponent<Image>().color = dry ? new Color(1f, 0.45f, 0.35f, 0.7f) : new Color(1f, 0.85f, 0.7f, input.FireOn ? 0.75f : 0.45f);
            fireKnob.anchoredPosition = Place(input.FireKnob); fireKnob.sizeDelta = Vector2.one * r * 0.95f;
            card.anchoredPosition = Place(input.SwapPos); card.sizeDelta = Vector2.one * (input.SwapRadius / scale * 2);
            load.anchoredPosition = Place(input.ReloadPos); load.sizeDelta = Vector2.one * (input.ReloadRadius / scale * 2);
            int show = me.Arms[me.Held] * 100 + me.Arms[1 - me.Held];
            if (show != shownGun) { shownGun = show; gunNow.sprite = GunArt.Picture(me.Arms[me.Held]); gunOther.sprite = GunArt.Picture(me.Arms[1 - me.Held]); }
            ammo.text = g.Magazine == 0 ? "" : me.Reloading > 0 ? "..." : left.ToString();
            ammo.color = g.Magazine > 0 && left <= g.Magazine / 4 ? Ui.Bad : Ui.Text;
            load.gameObject.SetActive(g.Magazine > 0);
            loadRing.fillAmount = me.Reloading > 0 ? 1 - me.Reloading / Mathf.Max(0.1f, me.ReloadTotal) : g.Magazine > 0 ? left / (float)g.Magazine : 0;
            loadRing.color = me.Reloading > 0 ? Ui.Gold : dry ? Ui.Bad : new Color(0.6f, 0.85f, 1f, 0.9f);
        }

        static void SetAlpha(Text t, float a) { Color c = t.color; c.a = a; t.color = c; Shadow s = t.GetComponent<Shadow>(); if (s != null) s.enabled = a > 0.01f; }

        void DrawKey(Key k, Duel d, Fighter me, int i, Controls input, float scale)
        {
            Ability a = me.Kit[i];
            bool open = d.Unlocked(me, i), ready = open && d.Ready(me, i), poor = me.Mana < a.Mana;
            float cd = me.Cooldowns[i], full = Mathf.Max(0.1f, a.Cooldown);
            if (ready && !k.WasReady) k.Pop = 1;
            k.WasReady = ready;
            k.Pop = Mathf.Max(0, k.Pop - Time.deltaTime * 4);
            k.Root.gameObject.SetActive(open);
            k.Root.anchoredPosition = Place(input.ButtonPos[i]);
            k.Root.sizeDelta = Vector2.one * (input.ButtonRadius[i] / scale * 2 * (input.Aiming == i ? 1.1f : 1 + k.Pop * 0.1f));
            k.Cool.fillAmount = Mathf.Clamp01(cd / full);
            k.Time.text = cd > 0.05f ? (cd < 3 ? cd.ToString("0.0") : Mathf.CeilToInt(cd).ToString()) : "";
            Color c = k.Icon.color; c.a = cd > 0 ? 0.35f : poor ? 0.4f : 1; k.Icon.color = c;
            Color ring = k.Ring.color; ring.a = ready ? 1 : 0.35f; k.Ring.color = ring;
            k.Cost.color = poor ? Ui.Bad : new Color(0.7f, 0.85f, 1f);      // not enough mana looks different from waiting
        }

        // The enemy shown at the top: a boss first, then an elite, then the nearest.
        static Fighter Leader(Duel d)
        {
            Fighter best = null;
            float bestScore = float.MaxValue;
            foreach (Fighter f in d.Fighters)
            {
                if (f.Team == 0 || !f.Alive) continue;
                float s = (f.Pos - d.Fighters[0].Pos).Len + (f.Class.Boss ? -200 : f.Class.Elite ? -100 : f.Class.Fixed ? 50 : 0);
                if (s < bestScore) { bestScore = s; best = f; }
            }
            return best;
        }

        void Tags(Duel d, Camera cam, Dictionary<int, FighterView> views, Fighter leader)
        {
            int n = 0;
            foreach (Fighter f in d.Fighters)
            {
                FighterView v;
                if (!f.Alive || f.Class.Boss || f.Hidden && f.Team != 0 || !views.TryGetValue(f.Index, out v)) continue;
                Vector3 s = cam.WorldToScreenPoint(v.Root.position + Vector3.up * (v.Height + 0.55f));
                if (s.z < 0) continue;
                if (n == tags.Count)
                {
                    var made = new Tag { Root = Round(world, null, Color.clear) };
                    made.Root.sizeDelta = new Vector2(86, 12);
                    made.Bar = Ui.Bar(made.Root, Ui.Bad); Ui.Fill(made.Bar.Root);
                    made.Name = Ui.At(Ui.Label(made.Root, "", 13, Ui.Text, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, -15, 160, 16);
                    Ui.Shade(made.Name, 0.9f);
                    made.Ammo = Ui.Bar(made.Root, new Color(0.85f, 0.92f, 1f)); Ui.Put(made.Ammo.Root, 0, 13, 86, 8);
                    made.Root.SetAsFirstSibling();
                    tags.Add(made);
                }
                Tag t = tags[n++];
                t.Root.gameObject.SetActive(true);
                t.Root.anchoredPosition = Place(s);
                t.Bar.Set(f.Hp / f.MaxHp, true);
                bool own = f.Index == 0 && f.Armed && f.Gun.Magazine > 0;
                if (t.Ammo.Root.gameObject.activeSelf != own) t.Ammo.Root.gameObject.SetActive(own);
                if (own) { bool filling = f.Reloading > 0; t.Ammo.Set(filling ? 1 - f.Reloading / Mathf.Max(0.1f, f.ReloadTotal) : f.Ammo[f.Held] / (float)f.Gun.Magazine, true); t.Ammo.Front.color = filling ? Ui.Gold : new Color(0.85f, 0.92f, 1f); }
                t.Bar.Front.color = f.Team == 0 ? (f.Index == 0 ? Ui.Good : Ui.Mana) : f.Class.Elite ? new Color(1, 0.65f, 0.25f) : Ui.Bad;
                // A monster that prepares something says what it is.
                bool casting = f.Casting && f.Team == 1 && f.CastSlot < f.Kit.Length;
                t.Name.text = casting ? f.Kit[f.CastSlot].Name + "!" : info != null && !f.Class.Monster && f.Index != 0 ? info.NameOf(f.Index) : f.Class.Elite || f.Team == 0 && f.Index != 0 ? f.Class.Name : "";
                t.Name.color = casting ? new Color(1f, 0.7f, 0.35f) : info == null ? Ui.Text : f.Team == 0 ? MatchHud.Blue : MatchHud.Red;
            }
            for (int i = n; i < tags.Count; i++) tags[i].Root.gameObject.SetActive(false);
        }

        void Numbers(Effects fx, Camera cam)
        {
            for (int i = 0; i < fx.Numbers.Count; i++)
            {
                if (i == numbers.Count)
                {
                    Text made = Ui.Label(world, "", 26, Ui.Text, TextAnchor.MiddleCenter, true);
                    RectTransform q = made.rectTransform;
                    q.anchorMin = q.anchorMax = Vector2.zero; q.pivot = new Vector2(0.5f, 0.5f); q.sizeDelta = new Vector2(220, 40);
                    Ui.Shade(made, 0.85f);
                    numbers.Add(made);
                }
                Effects.Number n = fx.Numbers[i];
                Text t = numbers[i];
                t.gameObject.SetActive(true);
                t.text = n.Text;
                Color c = n.Color; c.a = Mathf.Clamp01((0.9f - n.Age) * 3);
                t.color = c;
                t.transform.localScale = Vector3.one * (n.Size * (1 + 0.5f * Mathf.Clamp01(1 - n.Age * 7)));
                t.rectTransform.anchoredPosition = Place(cam.WorldToScreenPoint(n.Pos));
            }
            for (int i = fx.Numbers.Count; i < numbers.Count; i++) numbers[i].gameObject.SetActive(false);
        }

        // An arrow at the edge of the screen shows the way to the next rune or gate.
        void Point(FieldInfo field, Camera cam, Fighter me)
        {
            Marker best = null;
            if (field != null)
                for (int i = 0; i < field.Markers.Count; i++)
                    if (!field.Markers[i].Done && (field.Open & (1 << i)) != 0 && (best == null || (field.Markers[i].Pos - me.Pos).Len < (best.Pos - me.Pos).Len)) best = field.Markers[i];
            Vector3 s = best == null ? Vector3.zero : cam.WorldToScreenPoint(FighterView.Pos(best.Pos));
            bool outside = best != null && (s.x < 0 || s.y < 0 || s.x > View.Width || s.y > View.Height);
            pointer.gameObject.SetActive(outside);
            if (!outside) return;
            Vector2 mid = new Vector2(View.Width, View.Height) / 2, dir = ((Vector2)s - mid).normalized;
            float k = Mathf.Min(mid.x * 0.86f / Mathf.Max(0.01f, Mathf.Abs(dir.x)), mid.y * 0.72f / Mathf.Max(0.01f, Mathf.Abs(dir.y)));
            pointer.anchoredPosition = Place(mid + dir * k);
            pointer.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        }
    }
}
