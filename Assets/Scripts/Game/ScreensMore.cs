using System;
using System.Collections.Generic;
using System.Linq;
using RuneTrap.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RuneTrap
{
    public partial class Screens
    {
        static string Percent(float v) { return (v >= 0 ? "+" : "") + (v * 100).ToString("0.#") + "%"; }

        // One line for what an item gives.
        static string Gives(Power p)
        {
            var l = new List<string>();
            if (p.Damage > 1.0001f) l.Add(Percent(p.Damage - 1) + " damage");
            if (p.Health > 1.0001f) l.Add(Percent(p.Health - 1) + " health");
            if (p.Armor > 0) l.Add(Percent(p.Armor) + " armour");
            if (p.Resist > 0) l.Add(Percent(p.Resist) + " resistance");
            if (p.Speed > 0) l.Add(Percent(p.Speed) + " speed");
            if (p.Crit > 0) l.Add(Percent(p.Crit) + " critical chance");
            if (p.CritDamage > 0) l.Add(Percent(p.CritDamage) + " critical damage");
            if (p.Cooldown > 0) l.Add(Percent(p.Cooldown) + " cooldown speed");
            if (p.Healing > 0) l.Add(Percent(p.Healing) + " healing");
            return l.Count == 0 ? "Basic" : string.Join(", ", l);
        }

        RectTransform Side(float width) { return Ui.At(Ui.Card(body), 1, 1, -16, 74, width, 632); }

        // ---------------- hero ----------------

        int heroTab, bagPick;
        public void HeroTab(int i) { heroTab = i; bagPick = 0; }
        void HeroPage(RectTransform all)
        {
            Header(game.HeroName);
            RectTransform c = Side(720);
            RectTransform tabs = Ui.Put(Ui.Rect("Tabs", c), 18, 16, 684, 48);
            ui.Tabs(tabs, new[] { "Skills", "Guns", "Equipment", "Talents", "Looks" }, heroTab, i => { heroTab = i; bagPick = -1; gunPick = -1; Open(Page.Hero); }, 684);
            if (heroTab == 0) HeroSkills(c); else if (heroTab == 1) HeroGuns(c); else if (heroTab == 2) HeroGear(c); else if (heroTab == 3) HeroTalents(c); else HeroLooks(c);
            if (heroTab < 2) KitSwitch();
            HeroStats();
        }

        void HeroStats()
        {
            ClassInfo c = Classes.Get(P.Class);
            Progress p = P.Hero;
            Power w = P.TotalPower();
            var f = new Fighter { Progress = p, Gear = w };
            RectTransform r = Ui.At(Ui.Box(body, new Color(0.06f, 0.09f, 0.15f, 0.93f), Color.clear), 0, 0, 16, -16, 400, 262);
            Ui.Put(Ui.Label(r, c.Name + ", level " + p.Level, 21, Ui.Text, TextAnchor.MiddleLeft, true), 18, 8, 240, 28);
            Ui.Put(Ui.Label(r, p.Level >= Progress.MaxLevel ? "Highest level" : p.Xp + " / " + p.XpForNext + " XP", 17, Ui.Dim, TextAnchor.MiddleRight), 200, 8, 182, 28);
            Ui.Meter xp = Ui.Bar(r, Ui.Gold); Ui.Put(xp.Root, 16, 40, 368, 12); xp.Set(p.Level >= Progress.MaxLevel ? 1 : p.Xp / (float)p.XpForNext, true);
            string[] left = { "Health", "Mana", "Attack", "Magic", "Speed", "Weapon mastery" }, right = { "Armour", "Resistance", "Critical", "Cooldown", "Healing", "Magic mastery" };
            string[] a = { ((c.Hp + c.HpPerLevel * (p.Level - 1)) * w.Health).ToString("0"), (c.Mana + c.ManaPerLevel * (p.Level - 1)).ToString("0"), (c.AttackDamage * f.WeaponPower).ToString("0"), (f.MagicPower * 100).ToString("0") + "%", (c.Speed * (1 + w.Speed)).ToString("0.0"), p.WeaponSkill.ToString() };
            string[] b = { Percent(w.Armor), Percent(w.Resist), Percent(w.Crit), Percent(w.Cooldown), Percent(w.Healing), p.MagicSkill.ToString() };
            for (int i = 0; i < 6; i++)
            {
                float y = 62 + i * 32;
                Ui.Put(Ui.Label(r, left[i], 18, Ui.Dim), 18, y, 130, 28); Ui.Put(Ui.Label(r, a[i], 19, Ui.Text, TextAnchor.MiddleRight, true), 110, y, 78, 28);
                Ui.Put(Ui.Label(r, right[i], 18, Ui.Dim), 208, y, 130, 28); Ui.Put(Ui.Label(r, b[i], 19, Ui.Text, TextAnchor.MiddleRight, true), 300, y, 82, 28);
            }
        }

        int skillPick;
        void HeroSkills(RectTransform c)
        {
            if (arenaKit) SkillPicker(c, P.Arena, NetConfig.DuelLevel, (s, a) => { skillPick = a; return P.EquipArena(s, a); }, n => P.ArenaPassive(n), 78);
            else SkillPicker(c, P.Loadout, P.Hero.Level, (s, a) => { skillPick = a; return P.Equip(s, a); }, n => P.ChoosePassive(n), 78);
            ClassInfo k = Classes.Get(P.Class);
            RectTransform tabs = Ui.Put(Ui.Rect("Info", c), 18, 320, 684, 40);
            for (int i = 0; i < 7; i++)
            {
                int n = i;
                RectTransform s = Ui.Put(Ui.Spell(tabs, i < 6 ? k.Abilities[i].Name : k.Ultimate.Name, i == skillPick ? Ui.Gold : new Color(0.4f, 0.5f, 0.65f)), 6 + i * 52, 0, 44, 44);
                ui.Press(s.GetChild(0).GetComponent<Image>(), () => { skillPick = n; Open(Page.Hero); });
            }
            Ability a2 = skillPick < 6 ? k.Abilities[skillPick] : k.Ultimate;
            int rank = arenaKit ? 0 : P.Ranks[skillPick];
            bool open = arenaKit || a2.Unlock <= P.Hero.Level;
            RectTransform box = Ui.Put(Ui.Inner(c), 18, 376, 684, 240);
            Ui.Put(Ui.Spell(box, a2.Name, Effects.ColorOf(a2.Effect), open), 18, 18, 84, 84);
            Ui.Put(Ui.Label(box, a2.Name, 26, Ui.Gold, TextAnchor.MiddleLeft, true), 120, 12, 380, 34);
            Ui.Put(Ui.Label(box, arenaKit ? "Equal for everybody" : open ? "Rank " + rank + " / " + Classes.MaxRank : "Opens at level " + a2.Unlock, 19, open ? Ui.Text : Ui.Bad, TextAnchor.MiddleRight, true), 480, 14, 186, 30);
            Ui.Put(Ui.Label(box, a2.Text, 20, Ui.Text, TextAnchor.UpperLeft), 120, 48, 546, 58);
            Progress who = arenaKit ? Progress.Typical(NetConfig.DuelLevel) : P.Hero;
            float gear = arenaKit ? 1 : P.TotalPower().Damage, now = Classes.Strength(a2, who, rank) * gear, next = Classes.Strength(a2, who, rank + 1) * gear;
            Ui.Put(Ui.Label(box, Facts(a2) + (now > 0 ? "    " + (a2.Heals ? "Heals " : a2.Count > 1 ? "Damage " + a2.Count + " x " : "Damage ") + now.ToString("0") : ""), 18, Ui.Dim), 18, 116, 650, 28);
            if (!open || arenaKit) return;
            if (rank < Classes.MaxRank)
            {
                Ui.Put(Ui.Label(box, now > 0 ? now.ToString("0.0") + "  to  " + next.ToString("0.0") : "Shows more power in its effect", 19, Ui.Good), 18, 172, 330, 40);
                Button b = Ui.At(ui.Button(box, "Train  " + Profile.RankGold(rank) + " gold, " + Profile.RankDust(rank) + " dust", Ui.Style.Primary, () => { if (P.Train(skillPick)) { game.Save(); game.Sounds.Play(game.Sounds.Win, 0.4f); } Open(Page.Hero); }, null, 20), 1, 0, -16, -16, 320, 62);
                Ui.Enable(b, P.Gold >= Profile.RankGold(rank) && P.Dust >= Profile.RankDust(rank) && (now > 0));
            }
            else Ui.Put(Ui.Label(box, "Fully trained", 20, Ui.Good, TextAnchor.MiddleLeft, true), 18, 172, 330, 40);
        }

        RectTransform ItemTile(Transform parent, Item i, bool on, Action run)
        {
            Color c = Look.Rgb(Items.RarityColor[(int)i.Info.Rarity]);
            RectTransform t = Ui.Box(parent, new Color(c.r * 0.22f, c.g * 0.22f, c.b * 0.26f, 1), on ? Color.white : new Color(c.r, c.g, c.b, 0.85f));
            Ui.Fill(Ui.Icon(t, i.Info.Slot.ToString(), Color.Lerp(c, Color.white, 0.3f)), 15, 13, 15, 17);
            if (i.Plus > 0) { Text p = Ui.Fill(Ui.Label(t, "+" + i.Plus, 17, Ui.Text, TextAnchor.LowerRight, true), 0, 0, 8, 4); Ui.Shade(p, 0.9f); }
            if (run != null) ui.Press(t.GetComponent<Image>(), run);
            return t;
        }

        void HeroGear(RectTransform c)
        {
            for (int s = 0; s < Items.Slots; s++)
            {
                int n = s;
                Item? w = P.WornIn((ItemSlot)s);
                if (w.HasValue) Ui.Put(ItemTile(c, w.Value, false, () => { bagPick = P.Worn[n] - 1; Open(Page.Hero); }), 20 + s * 98, 80, 84, 84);
                else { RectTransform e = Ui.Put(Ui.Box(c, new Color(0.06f, 0.09f, 0.15f), new Color(0.3f, 0.38f, 0.5f, 0.7f)), 20 + s * 98, 80, 84, 84); Ui.Fill(Ui.Icon(e, ((ItemSlot)s).ToString(), new Color(0.24f, 0.3f, 0.4f)), 20, 20, 20, 20); }
                Ui.Put(Ui.Label(c, ((ItemSlot)s).ToString(), 15, Ui.Dim, TextAnchor.MiddleCenter), 20 + s * 98, 165, 84, 20);
            }
            Ui.Put(Ui.Label(c, "Bag  " + P.Bag.Count + " / " + Profile.MaxItems, 19, Ui.Text, TextAnchor.MiddleLeft, true), 22, 192, 200, 28);
            Ui.Put(ui.Button(c, "Craft", Ui.Style.Quiet, () => { shopTab = 1; craft = true; Open(Page.Shop); }, "iron", 18), 572, 190, 130, 40);
            RectTransform rows = ScrollIn(c, 18, 236, 336, 380);
            List<int> order = Enumerable.Range(0, P.Bag.Count).OrderByDescending(i => P.Bag[i].Score).ToList();
            for (int k = 0; k < order.Count; k++)
            {
                int n = order[k];
                RectTransform t = Ui.Put(ItemTile(rows, P.Bag[n], n == bagPick, () => { bagPick = n; Open(Page.Hero); }), k % 4 * 82, k / 4 * 82, 76, 76);
                if (P.IsWorn(n)) Ui.At(Ui.Icon(t, "check", Ui.Good), 0, 1, 5, 5, 20, 20);
            }
            rows.sizeDelta = new Vector2(0, (order.Count + 3) / 4 * 82);

            RectTransform d = Ui.Put(Ui.Inner(c), 368, 240, 334, 376);
            if (bagPick < 0 || bagPick >= P.Bag.Count) { Ui.Fill(Ui.Label(d, "Tap an item to see what it does.", 20, Ui.Dim, TextAnchor.MiddleCenter), 30, 0, 30, 0); return; }
            Item it = P.Bag[bagPick];
            ItemDef info = it.Info;
            bool worn = P.IsWorn(bagPick), fits = Items.Fits(info, P.Class, P.Hero.Level);
            Ui.Put(Ui.Label(d, info.Name + (it.Plus > 0 ? " +" + it.Plus : ""), 22, Look.Rgb(Items.RarityColor[(int)info.Rarity]), TextAnchor.MiddleLeft, true), 16, 8, 304, 30);
            Ui.Put(Ui.Label(d, info.Rarity + " " + info.Slot.ToString().ToLowerInvariant() + ", level " + info.Level, 17, fits ? Ui.Dim : Ui.Bad), 16, 36, 304, 24);
            Ui.Put(Ui.Label(d, Gives(it.Stats) + (info.Slot == ItemSlot.Weapon ? " for every gun, and the look of your Runeblade" : ""), 19, Ui.Text, TextAnchor.UpperLeft), 16, 66, 304, 50);
            Item? other = P.WornIn(info.Slot);
            if (!worn && other.HasValue)
            {
                int diff = it.Score - other.Value.Score;
                Ui.Put(Ui.Label(d, "Worn now: " + other.Value.Info.Name + (other.Value.Plus > 0 ? " +" + other.Value.Plus : "") + "\n" + Gives(other.Value.Stats), 17, Ui.Dim, TextAnchor.UpperLeft), 16, 118, 304, 62);
                Ui.Put(Ui.Label(d, diff == 0 ? "Same strength" : diff > 0 ? "Stronger by " + diff : "Weaker by " + -diff, 19, diff > 0 ? Ui.Good : diff < 0 ? Ui.Bad : Ui.Dim, TextAnchor.MiddleLeft, true), 16, 182, 304, 26);
            }
            Button wear = Ui.Put(ui.Button(d, worn ? "Worn" : "Wear", Ui.Style.Primary, () => { if (P.Wear(bagPick)) { game.Save(); game.ShowHero(P.Class); } Open(Page.Hero); }, null, 20), 14, 216, 306, 48);
            Ui.Enable(wear, !worn && fits);
            bool max = it.Plus >= Items.MaxPlus;
            Button up = Ui.Put(ui.Button(d, max ? "Fully upgraded" : "Upgrade  " + Items.UpgradeGold(it) + " gold, " + Items.UpgradeIron(it) + " iron", Ui.Style.Normal, () => { if (P.Upgrade(bagPick)) { game.Save(); game.Sounds.Play(game.Sounds.Hit, 0.5f); } Open(Page.Hero); }, null, 18), 14, 268, 306, 48);
            Ui.Enable(up, !max && P.Gold >= Items.UpgradeGold(it) && P.Iron >= Items.UpgradeIron(it));
            Button melt = Ui.Put(ui.Button(d, "Salvage  +" + Items.SalvageIron(it) + " iron", Ui.Style.Quiet, () => Ask("Salvage " + info.Name + "?", "The item is gone, you get " + Items.SalvageIron(it) + " iron.", "Salvage", () => { P.Salvage(bagPick); bagPick = -1; game.Save(); Open(Page.Hero); }, true), null, 18), 14, 320, 306, 46);
            Ui.Enable(melt, !worn);
        }

        void HeroTalents(RectTransform c)
        {
            int[] levels = { Classes.TalentLevel, Classes.Talent2Level, Classes.FocusLevel }, now = { P.Talent1, P.Talent2, P.Focus };
            for (int t = 0; t < 3; t++)
            {
                int tier = t;
                bool open = P.Hero.Level >= levels[t];
                Ui.Put(Ui.Label(c, (t == 2 ? "Specialisation" : "Talent") + (open ? "" : "  -  level " + levels[t]), 20, open ? Ui.Text : Ui.Dim, TextAnchor.MiddleLeft, true), 24, 82 + t * 112, 400, 28);
                for (int k = 0; k < 2; k++)
                {
                    int choice = k + 1;
                    Button b = Ui.Put(ui.Button(c, Classes.Talents[t][k * 2] + "\n" + Classes.Talents[t][k * 2 + 1], now[t] == choice ? Ui.Style.Primary : Ui.Style.Quiet, () => { P.ChooseTalent(tier, choice); game.Save(); Open(Page.Hero); }, null, 19), 20 + k * 345, 112 + t * 112, 335, 66);
                    Ui.Enable(b, open);
                }
            }
            Ui.Put(Ui.Label(c, "Mastery", 22, Ui.Gold, TextAnchor.MiddleLeft, true), 24, 424, 300, 30);
            int[] at = { 20, 40, 50, 75, 100 };
            string[] text = { "Rune light around the hero", "Hero mastery: +4% health and damage", "Weapon light, +3% critical chance", "Legendary: +5% health and damage, golden aura", "+4% critical chance, +5% cooldown speed" };
            for (int i = 0; i < 5; i++)
            {
                bool done = P.Hero.Level >= at[i];
                Ui.Put(Ui.Icon(c, done ? "check" : "lock", done ? Ui.Good : Ui.Dim), 26, 462 + i * 31, 20, 20);
                Ui.Put(Ui.Label(c, "Level " + at[i], 18, done ? Ui.Text : Ui.Dim, TextAnchor.MiddleLeft, true), 58, 458 + i * 31, 100, 28);
                Ui.Put(Ui.Label(c, text[i], 18, done ? Ui.Text : Ui.Dim), 160, 458 + i * 31, 530, 28);
            }
        }

        CosmeticKind lookKind;
        void HeroLooks(RectTransform c) { LookList(c, 76, 540, false); }

        // Every look of one kind: wear it, or buy it with gold, threads or runes.
        void LookList(RectTransform c, float y, float h, bool onlySale)
        {
            string[] kinds = Enum.GetNames(typeof(CosmeticKind));
            RectTransform tabs = Ui.Put(Ui.Rect("Kinds", c), 18, y, 684, 42);
            ui.Tabs(tabs, kinds, (int)lookKind, i => { lookKind = (CosmeticKind)i; Open(Now); }, 684, 42);
            RectTransform rows = ScrollIn(c, 18, y + 54, 684, h - 54);
            List<Cosmetic> all = Cosmetics.All.Where(l => l.Kind == lookKind && (!onlySale || l.Gold > 0 || l.Runes > 0)).ToList();
            for (int i = 0; i < all.Count; i++)
            {
                Cosmetic l = all[i];
                bool own = P.OwnsLook(l.Id), worn = P.Wears[(int)l.Kind] == l.Id;
                RectTransform t = Ui.Put(Ui.Box(rows, Ui.Raised, worn ? Ui.Gold : Color.clear), i % 3 * 226, i / 3 * 172, 218, 164);
                Color tint = l.Tint == 0 ? new Color(0.35f, 0.4f, 0.5f) : Look.Rgb(l.Tint);
                Ui.At(Ui.Image(t, Art.Glow, new Color(tint.r, tint.g, tint.b, 0.6f)), 0.5f, 1, 0, 4, 110, 76);
                Ui.At(Ui.Icon(t, LookIcon(l.Kind), tint), 0.5f, 1, 0, 16, 50, 50);
                Ui.At(Ui.Label(t, l.Name, 19, Ui.Text, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 74, 210, 26);
                string text = worn ? "Worn" : own ? "Wear" : l.Runes > 0 ? l.Runes + " runes" : l.Gold > 0 ? l.Gold + " gold" : l.Earn;
                Button b = Ui.At(ui.Button(t, text, worn ? Ui.Style.Quiet : own ? Ui.Style.Primary : Ui.Style.Normal, () => UseLook(l), !own && l.Runes > 0 ? "runes" : !own && l.Gold > 0 ? "gold" : null, 18), 0.5f, 0, 0, -10, 196, 46);
                Ui.Enable(b, !worn && (own || l.Runes > 0 || l.Gold > 0));
            }
            rows.sizeDelta = new Vector2(0, (all.Count + 2) / 3 * 172);
        }

        static string LookIcon(CosmeticKind k)
        {
            switch (k) { case CosmeticKind.Outfit: return "Armor"; case CosmeticKind.Wings: return "Falcon Dive"; case CosmeticKind.Aura: return "Solar Collapse"; case CosmeticKind.Frame: return "Ember Seal"; case CosmeticKind.Victory: return "crown"; case CosmeticKind.Spells: return "dust"; case CosmeticKind.Gun: return "bullet"; default: return "flag"; }
        }

        void UseLook(Cosmetic l)
        {
            if (P.OwnsLook(l.Id)) { P.WearLook(l.Id); game.Save(); game.ShowHero(P.Class); Open(Now); return; }
            if (l.Runes > 0)
            {
                if (!Net.SignedIn) { Toast("Runes need an online account."); return; }
                if (Net.Shop["runes"].Int < l.Runes) { Ask("Not enough runes", l.Name + " costs " + l.Runes + " runes. You have " + Net.Shop["runes"].Int + ".", "Get runes", () => { shopTab = 4; Open(Page.Shop); }); return; }
                Ask("Buy " + l.Name + "?", "For " + l.Runes + " runes. It only changes how you look, never your strength.", "Buy", () => Net.Post("/v1/shop/look", Js.Write("id", l.Id), j => { P.Owned.Add(l.Id); P.WearLook(l.Id); game.Save(); game.ShowHero(P.Class); Net.Refresh(); Toast(l.Name + " is yours."); Open(Now); }, e => Toast(Online.Words(e))));
                return;
            }
            bool threads = P.Threads >= Profile.ThreadsPerLook;
            if (!threads && P.Gold < l.Gold) { Toast("Not enough gold. You also have " + P.Threads + " of " + Profile.ThreadsPerLook + " threads."); return; }
            Ask("Buy " + l.Name + "?", threads ? "For " + Profile.ThreadsPerLook + " threads. Side missions and bosses give threads." : "For " + l.Gold + " gold.", "Buy", () => { if (threads ? P.WeaveLook(l.Id) : P.BuyLook(l.Id)) { P.WearLook(l.Id); game.Save(); game.ShowHero(P.Class); } Open(Now); });
        }

        // ---------------- shop ----------------

        int shopTab;
        bool craft;
        int shopSlot;
        void ShopPage(RectTransform all)
        {
            Header("Shop");
            game.Store.Open();
            RectTransform c = Side(720);
            RectTransform tabs = Ui.Put(Ui.Rect("Tabs", c), 18, 16, 684, 48);
            ui.Tabs(tabs, new[] { "Guns", "Equipment", "Looks", "Featured", "Runes" }, shopTab, i => { shopTab = i; gunPick = -1; Open(Page.Shop); }, 684);
            if (shopTab == 0) { arenaKit = false; HeroGuns(c); } else if (shopTab == 1) ShopGear(c); else if (shopTab == 2) LookList(c, 76, 540, true); else if (shopTab == 3) ShopFeatured(c); else ShopRunes(c);
        }

        void ShopGear(RectTransform c)
        {
            RectTransform tabs = Ui.Put(Ui.Rect("Slots", c), 18, 74, 684, 42);
            ui.Tabs(tabs, Enum.GetNames(typeof(ItemSlot)), shopSlot, i => { shopSlot = i; Open(Page.Shop); }, 684, 42);
            for (int t = 0; t < Items.Tiers; t++)
            {
                ItemDef d = Items.All[Items.IdOf((ItemSlot)shopSlot, t, P.Class)];
                bool fits = P.Hero.Level >= d.Level, have = P.Bag.Any(b => b.Def == d.Id);
                Color col = Look.Rgb(Items.RarityColor[t]);
                RectTransform r = Ui.Put(Ui.Inner(c), 18, 126 + t * 72, 684, 66);
                Ui.Put(ItemTile(r, new Item(d.Id, 0), false, null), 6, 5, 56, 56);
                Ui.Put(Ui.Label(r, d.Name, 21, col, TextAnchor.MiddleLeft, true), 76, 5, 300, 30);
                Ui.Put(Ui.Label(r, (fits ? "" : "Level " + d.Level + "   ") + Gives(d.Base), 17, fits ? Ui.Dim : Ui.Bad), 76, 33, 330, 26);
                int gold = craft ? Items.CraftGold(d) : d.Price, iron = craft ? Items.CraftIron(d) : 0;
                string price = have ? "Owned" : gold == 0 && iron == 0 ? "Free" : gold + " gold" + (iron > 0 ? ", " + iron + " iron" : "");
                Button b = Ui.At(ui.Button(r, price, Ui.Style.Primary, () => { if (P.Buy(d.Id, craft)) { P.Wear(P.Bag.Count - 1); game.Save(); game.ShowHero(P.Class); game.Sounds.Play(game.Sounds.Heal, 0.4f); Toast(d.Name + " is in your bag."); } Open(Page.Shop); }, null, 18), 1, 0.5f, -8, 0, 236, 50);
                Ui.Enable(b, fits && !have && P.Gold >= gold && P.Iron >= iron && P.Bag.Count < Profile.MaxItems);
            }
            Ui.Put(ui.Button(c, craft ? "Pay with gold" : "Craft with iron", Ui.Style.Quiet, () => { craft = !craft; Open(Page.Shop); }, craft ? "gold" : "iron", 19), 18, 566, 240, 50);
            Ui.Put(Ui.Label(c, "All equipment is earned by playing. Battles never use it.", 18, Ui.Dim, TextAnchor.MiddleRight), 270, 566, 430, 50);
        }

        void ShopFeatured(RectTransform c)
        {
            Js s = Net.SeasonInfo;
            RectTransform pass = Ui.Put(Ui.Box(c, new Color(0.2f, 0.15f, 0.32f), new Color(0.75f, 0.5f, 1f, 0.8f)), 18, 78, 684, 200);
            Ui.Put(Ui.Icon(pass, "bell", Ui.Gold), 26, 30, 110, 110);
            Ui.Put(Ui.Title(pass, "Season pass", 30, Ui.Gold), 160, 20, 400, 42);
            Ui.Put(Ui.Label(pass, "A second row of rewards: the season frame, the Bell Light aura, the Void outfit, 240 runes and more. No power.", 20, Ui.Text, TextAnchor.UpperLeft), 160, 64, 500, 60);
            bool own = s["premium"].Bool;
            Button b = Ui.At(ui.Button(pass, own ? "Yours this season" : Net.SignedIn ? Net.Shop["passPrice"].Int + " runes" : "Needs an online account", Ui.Style.Primary, BuyPass, own ? "check" : "runes"), 0, 0, 160, -16, 300, 56);
            Ui.Enable(b, Net.SignedIn && !own);
            Ui.At(ui.Button(pass, "Rewards", Ui.Style.Quiet, () => { seasonTab = 1; Open(Page.Season); }), 1, 0, -20, -16, 170, 56);

            Ui.Put(Ui.Label(c, "This week", 22, Ui.Text, TextAnchor.MiddleLeft, true), 24, 292, 300, 32);
            int week = (int)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays / 7;
            List<Cosmetic> sale = Cosmetics.All.Where(l => l.Runes > 0 || l.Gold > 0).ToList();
            for (int i = 0; i < 3; i++)
            {
                Cosmetic l = sale[(week * 3 + i * 5) % sale.Count];
                Color tint = Look.Rgb(l.Tint);
                RectTransform t = Ui.Put(Ui.Box(c, Ui.Raised, new Color(tint.r, tint.g, tint.b, 0.6f)), 18 + i * 231, 334, 222, 280);
                Ui.At(Ui.Image(t, Art.Glow, new Color(tint.r, tint.g, tint.b, 0.7f)), 0.5f, 1, 0, 16, 200, 140);
                Ui.At(Ui.Icon(t, LookIcon(l.Kind), tint), 0.5f, 1, 0, 40, 90, 90);
                Ui.At(Ui.Label(t, l.Name, 21, Ui.Text, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 160, 210, 30);
                Ui.At(Ui.Label(t, l.Kind.ToString(), 17, Ui.Dim, TextAnchor.MiddleCenter), 0.5f, 1, 0, 188, 210, 24);
                Ui.At(ui.Button(t, P.OwnsLook(l.Id) ? "Wear" : l.Runes > 0 ? l.Runes + " runes" : l.Gold + " gold", Ui.Style.Normal, () => UseLook(l), null, 19), 0.5f, 0, 0, -12, 198, 50);
            }
        }

        void BuyPass()
        {
            int price = Net.Shop["passPrice"].Int;
            if (Net.Shop["runes"].Int < price) { Ask("Not enough runes", "The pass costs " + price + " runes. You have " + Net.Shop["runes"].Int + ".", "Get runes", () => { shopTab = 4; Open(Page.Shop); }); return; }
            Ask("Buy the season pass?", "For " + price + " runes, until this season ends in " + Ui.Left(Net.SeasonInfo["endsAt"].Date - DateTime.UtcNow) + ".", "Buy", () => Net.Post("/v1/pass/buy", "{}", j => { Toast("The season pass is yours."); Net.Refresh(); }, e => Toast(Online.Words(e))));
        }

        void ShopRunes(RectTransform c)
        {
            Ui.Put(Ui.Label(c, "Runes buy looks and the season pass. They never buy strength.", 19, Ui.Dim, TextAnchor.MiddleCenter), 30, 76, 660, 30);
            List<Js> packs = Net.Shop["packs"].List;
            if (packs.Count == 0) { Ui.Put(Ui.Label(c, Net.SignedIn ? "Nothing on sale right now." : "Runes are sold when you are connected to the game server.", 21, Ui.Text, TextAnchor.MiddleCenter), 60, 240, 600, 60); return; }
            for (int i = 0; i < packs.Count && i < 6; i++)
            {
                Js p = packs[i];
                string sku = p["sku"].Str, price = game.Store.Price(sku);
                RectTransform t = Ui.Put(Ui.Box(c, Ui.Raised, new Color(0.5f, 0.65f, 1f, 0.5f)), 18 + i % 3 * 231, 116 + i / 3 * 216, 222, 206);
                Ui.At(Ui.Image(t, Art.Glow, new Color(0.45f, 0.6f, 1f, 0.3f + i * 0.12f)), 0.5f, 1, 0, 0, 190, 120);
                Ui.At(Ui.Icon(t, "runes", new Color(0.7f, 0.82f, 1f)), 0.5f, 1, 0, 16, 56 + i * 5, 56 + i * 5);
                Ui.At(Ui.Label(t, p["title"].Str, 23, Ui.Text, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 100, 210, 32);
                Button b = Ui.At(ui.Button(t, price != "" ? price : "Not available", Ui.Style.Primary, () => game.Store.Buy(sku), null, 20), 0.5f, 0, 0, -12, 198, 52);
                Ui.Enable(b, price != "" && game.Store.Ready);
            }
            Ui.Put(Ui.Label(c, game.Store.Message != "" ? game.Store.Message : !Net.Billing ? "Purchases are switched off on this server." : "", 18, Ui.Gold), 24, 556, 400, 60);
            Ui.Put(ui.Button(c, "History", Ui.Style.Quiet, PurchasePopup, null, 18), 440, 564, 126, 50);
            Ui.Put(ui.Button(c, "Restore", Ui.Style.Quiet, () => game.Store.Restore(), null, 18), 576, 564, 126, 50);
        }

        void PurchasePopup()
        {
            RectTransform c = Popup(640, 480);
            Ui.Put(Ui.Title(c, "Purchase history", 28, Ui.Gold), 28, 16, 460, 42);
            Ui.At(ui.Button(c, "", Ui.Style.Quiet, ClosePopup, "cross"), 1, 1, -16, 14, 50, 46);
            RectTransform rows = ScrollIn(c, 24, 72, 592, 384);
            Text wait = Ui.Put(Ui.Label(rows, Net.SignedIn ? "Loading..." : "Sign in first.", 20, Ui.Dim), 8, 8, 400, 30);
            if (!Net.SignedIn) return;
            Net.Get("/v1/purchases", j =>
            {
                if (wait == null) return;
                wait.text = j.List.Count == 0 ? "No purchases yet." : "";
                float y = 0;
                foreach (Js p in j.List)
                {
                    RectTransform r = Row(rows, y, 54); y += 60;
                    Ui.Put(Ui.Label(r, p["title"].Str, 20, Ui.Text, TextAnchor.MiddleLeft, true), 16, 0, 220, 54);
                    Ui.Put(Ui.Label(r, p["state"].Str, 19, p["state"].Str == "granted" ? Ui.Good : Ui.Dim), 240, 0, 140, 54);
                    Ui.Put(Ui.Label(r, p["at"].Date.ToLocalTime().ToString("d MMM yyyy HH:mm"), 17, Ui.Dim, TextAnchor.MiddleRight), 380, 0, 190, 54);
                }
                rows.sizeDelta = new Vector2(0, y);
            }, e => { if (wait != null) wait.text = Online.Words(e); });
        }

        // ---------------- rankings ----------------

        static readonly string[] boards = { "overall", "duel", "squad", "team", "war", "showdown", "missions", "hunt", "hall" };
        string BoardName { get { return boards[Mathf.Clamp(rankTab, 0, boards.Length - 1)]; } }
        bool Hall { get { return BoardName == "hall"; } }
        bool LadderTab { get { return Modes.Get(BoardName) != null; } }
        int rankTab, rankClass = -1;
        Js board = Js.Read("null");
        string boardKey = "", boardError = "";
        void RankPage(RectTransform all)
        {
            Shade(all, 0.88f);
            Header("Rankings");
            string[] names = { "Overall", "1v1", "3v3", "5v5", "10v10", "Showdown", "Trials", "Boss hunt", "Hall of Fame" };
            float w = Mathf.Min(1400, ((RectTransform)ui.Canvas.transform).rect.width * (ui.Safe.anchorMax.x - ui.Safe.anchorMin.x) - 32);
            RectTransform tabs = Ui.At(Ui.Rect("Tabs", body), 0, 1, 16, 76, w, 50);
            ui.Tabs(tabs, names, rankTab, i => { rankTab = i; Open(Page.Rankings); }, w, 50);
            RectTransform c = Ui.At(Ui.Card(body), 0, 1, 16, 138, w - 356, 566), side = Ui.At(Ui.Card(body), 0, 1, w - 324, 138, 340, 566);
            if (!Net.SignedIn)
            {
                Ui.Fill(Ui.Label(c, "Rankings show real players only. They open when you are connected to the game server.", 22, Ui.Text, TextAnchor.MiddleCenter), 80, 0, 80, 0);
                RankRules(side);
                return;
            }
            string key = BoardName + "?vocation=" + rankClass;
            if (boardKey != key)
            {
                boardKey = key; board = Js.Read("null"); boardError = "";
                Net.Get(Hall ? "/v1/hall" : "/v1/rankings/" + key, j => { if (boardKey != key) return; board = j; if (Now == Page.Rankings) Open(Page.Rankings); }, e => { boardError = Online.Words(e); if (Now == Page.Rankings) Open(Page.Rankings); });
            }
            RectTransform rows = ScrollIn(c, 16, 16, w - 388, 534);
            List<Js> list = Hall ? board.List : board["top"].List;
            if (list.Count == 0) Ui.Put(Ui.Label(rows, boardError != "" ? boardError : board.Empty ? "Loading..." : "Nobody is ranked yet. Be the first!", 21, Ui.Dim), 12, 12, 600, 40);
            float y = 0;
            foreach (Js e in list) { RankRow(rows, e, y, w - 394); y += 56; }
            rows.sizeDelta = new Vector2(0, y);
            if (Hall) { RankRules(side); return; }

            Js me = board["me"];
            Ui.Put(Ui.Label(side, "Ends in " + Ui.Left(board["endsAt"].Date - DateTime.UtcNow), 18, Ui.Dim, TextAnchor.MiddleCenter), 16, 10, 308, 28);
            Ui.Put(Ui.Title(side, me.Empty ? "Not ranked yet" : "Place " + me["rank"].Int, 28, Ui.Gold, TextAnchor.MiddleCenter), 16, 38, 308, 42);
            Ui.Put(Ui.Label(side, me.Empty ? (LadderTab ? "Play five rated battles." : "Play a season trial.") : Score(me["score"].Int), 21, Ui.Text, TextAnchor.MiddleCenter, true), 16, 80, 308, 30);
            float ny = 120;
            foreach (Js e in board["near"].List)
            {
                if (ny > 300) break;
                bool mine = e["accountId"].Str == Net.Account["accountId"].Str;
                Ui.Put(Ui.Label(side, e["rank"].Int + "   " + e["name"].Str, 18, mine ? Ui.Gold : Ui.Dim, TextAnchor.MiddleLeft, mine), 24, ny, 200, 26);
                Ui.Put(Ui.Label(side, e["score"].Int.ToString(), 18, mine ? Ui.Gold : Ui.Dim, TextAnchor.MiddleRight, mine), 216, ny, 100, 26);
                ny += 28;
            }
            for (int i = -1; i < 4; i++)
            {
                int n = i;
                RectTransform s = Ui.Put(Ui.Spell(side, i < 0 ? "world" : ((ClassId)i).ToString(), rankClass == i ? Ui.Gold : new Color(0.4f, 0.5f, 0.65f)), 20 + (i + 1) * 61, 340, 54, 54);
                ui.Press(s.GetChild(0).GetComponent<Image>(), () => { rankClass = n; Open(Page.Rankings); });
            }
            Ui.Put(Ui.Label(side, RankRule(), 17, Ui.Dim, TextAnchor.UpperLeft), 22, 408, 300, 146);
        }

        string Score(int v) { return LadderTab ? Scoring.Divisions[Scoring.Division(v)] + "  " + v : BoardName == "hunt" ? v + " bosses" : v + " points"; }
        string RankRule()
        {
            switch (BoardName)
            {
                case "overall": return "45% trials, 40% battles (your best mode counts), 15% boss hunt. The best 100 win extra runes when the season ends.";
                case "missions": return "Your best result in each of twelve trials, up to 1000 points each. Repeating an easy one adds nothing.";
                case "hunt": return "Most bosses in one weekly hunt. Everybody meets the same bosses with the same hero strength.";
                case "hall": return "Winners of past seasons stay here for good.";
                case "showdown": return "Compared with every other real player of the battle. Next season starts halfway back to 1000.";
                default: return "Real players only. A battle counts when both teams have the same number of them. Next season starts halfway back to 1000.";
            }
        }

        void RankRules(RectTransform side)
        {
            Ui.Put(Ui.Title(side, "Divisions", 24, Ui.Gold), 22, 16, 290, 36);
            for (int i = 7; i >= 0; i--)
            {
                float y = 62 + (7 - i) * 40;
                Ui.Put(Ui.Icon(side, "Guardian", Look.Rgb(Scoring.DivisionColor[i])), 24, y, 28, 28);
                Ui.Put(Ui.Label(side, Scoring.Divisions[i], 19, Ui.Text, TextAnchor.MiddleLeft, true), 64, y, 150, 28);
                Ui.Put(Ui.Label(side, i == 0 ? "below 1000" : (800 + i * 200) + (i == 7 ? "+" : ""), 18, Ui.Dim, TextAnchor.MiddleRight), 190, y, 130, 28);
            }
            Ui.Put(Ui.Label(side, RankRule(), 17, Ui.Dim, TextAnchor.UpperLeft), 22, 400, 300, 150);
        }

        void RankRow(RectTransform rows, Js e, float y, float w)
        {
            RectTransform r = Row(rows, y, 50);
            int vocation = Mathf.Clamp(e["vocation"].Int, 0, 3);
            if (Hall)
            {
                Ui.Put(Ui.Icon(r, "crown", Ui.Gold), 14, 11, 28, 28);
                Ui.Put(Ui.Label(r, e["name"].Str, 21, Ui.Text, TextAnchor.MiddleLeft, true), 58, 0, 240, 50);
                Ui.Put(Ui.Label(r, e["season"].Str + ", " + e["category"].Str, 18, Ui.Dim), 300, 0, 320, 50);
                Ui.At(Ui.Label(r, e["score"].Int.ToString(), 20, Ui.Gold, TextAnchor.MiddleRight, true), 1, 0.5f, -16, 0, 120, 50);
                return;
            }
            int rank = e["rank"].Int, before = e["previousRank"].Int;
            bool mine = e["accountId"].Str == Net.Account["accountId"].Str;
            if (mine) r.GetComponent<Image>().color = new Color(0.35f, 0.29f, 0.14f);
            Ui.Put(Ui.Label(r, rank.ToString(), 22, rank == 1 ? Ui.Gold : rank == 2 ? Look.Rgb(0xC8D4E4) : rank == 3 ? Look.Rgb(0xD09060) : Ui.Dim, TextAnchor.MiddleCenter, true), 6, 0, 60, 50);
            if (before > 0 && before != rank) Ui.Put(Ui.Label(r, before > rank ? "+" + (before - rank) : "-" + (rank - before), 16, before > rank ? Ui.Good : Ui.Bad, TextAnchor.MiddleCenter, true), 64, 0, 42, 50);
            Ui.Put(Ui.Icon(r, ((ClassId)vocation).ToString(), Effects.ColorOf(Classes.All[vocation].Abilities[0].Effect)), 112, 11, 28, 28);
            Ui.Put(Ui.Label(r, e["name"].Str, 21, mine ? Ui.Gold : Ui.Text, TextAnchor.MiddleLeft, true), 154, 0, 300, 50);
            Ui.At(Ui.Label(r, Score(e["score"].Int), 20, Ui.Text, TextAnchor.MiddleRight, true), 1, 0.5f, -16, 0, 260, 50);
        }

        // ---------------- season ----------------

        int seasonTab;
        void SeasonPage(RectTransform all)
        {
            Shade(all, 0.85f);
            Header("The Fifth Bell");
            Js s = Net.SeasonInfo;
            float full = ((RectTransform)ui.Canvas.transform).rect.width * (ui.Safe.anchorMax.x - ui.Safe.anchorMin.x) - 32;
            if (!Net.SignedIn || s.Empty)
            {
                RectTransform o = Ui.At(Ui.Card(body), 0.5f, 0.5f, 0, 20, 860, 420);
                Ui.Put(Ui.Title(o, "The invasion never sleeps", 30, Ui.Gold, TextAnchor.MiddleCenter), 20, 26, 820, 46);
                Ui.Put(Ui.Label(o, "For 28 days, all players defend the world together. Every week opens three trials in a new land, and in the last week the capital itself is under attack.", 21, Ui.Text, TextAnchor.MiddleCenter), 60, 80, 740, 90);
                for (int i = 0; i < 4; i++) { RectTransform wk = Ui.Put(Ui.Inner(o), 30 + i * 202, 190, 194, 120); Ui.At(Ui.Icon(wk, new[] { "skull", "Fireball", "Frost Bolt", "crown" }[i], Ui.Gold), 0.5f, 1, 0, 14, 44, 44); Ui.At(Ui.Label(wk, Season.WeekNames[i], 18, Ui.Text, TextAnchor.MiddleCenter, true), 0.5f, 0, 0, -8, 186, 46); }
                Ui.Put(Ui.Label(o, Net.Configured ? Offline : "The season starts when the game server is running.", 19, Ui.Dim, TextAnchor.MiddleCenter), 60, 330, 740, 50);
                return;
            }
            float share = (float)(s["contribution"].Num / Math.Max(1, s["target"].Num));
            RectTransform top = Ui.At(Ui.Card(body), 0, 1, 16, 74, full, 122);
            Ui.Put(Ui.Title(top, "Week " + s["week"].Int + ": " + Season.WeekNames[Mathf.Clamp(s["week"].Int, 1, 4) - 1], 26, Ui.Gold), 24, 12, 600, 38);
            Ui.At(Ui.Label(top, "Ends in " + Ui.Left(s["endsAt"].Date - DateTime.UtcNow), 20, Ui.Text, TextAnchor.MiddleRight, true), 1, 1, -24, 14, 260, 32);
            Ui.Meter m = Ui.Bar(top, Color.Lerp(Ui.Bad, Ui.Good, share), false, 16); Ui.At(m.Root, 0, 1, 24, 54, full - 48, 26); m.Set(share, true);
            m.Label.text = "World defence " + (share * 100).ToString("0.0") + "%        Invasion " + Mathf.Max(0, 100 - share * 100).ToString("0.0") + "%";
            Ui.Put(Ui.Label(top, "You: " + s["mine"].Int + " points        All players: " + s["contribution"].Str + " / " + s["target"].Str, 18, Ui.Dim), 26, 86, 800, 26);
            RectTransform tabs = Ui.At(Ui.Rect("Tabs", body), 0, 1, 16, 206, 460, 46);
            ui.Tabs(tabs, new[] { "Trials", "Rewards" }, seasonTab, i => { seasonTab = i; Open(Page.Season); }, 460, 46);
            if (seasonTab == 1) { Pass(s, full); return; }

            float w = (full - 5 * 10) / 6;
            for (int i = 0; i < 12; i++)
            {
                int n = i;
                Mission t = Season.Trials[i];
                bool open = Season.TrialOpen(i, s["week"].Int);
                Js best = s["trials"].List.FirstOrDefault(x => x["id"].Int == n) ?? Js.Read("null");
                Button b = Ui.At(ui.Button(body, "", Ui.Style.Quiet, () => TrialPopup(n, best)), 0, 1, 16 + i % 6 * (w + 10), 262 + i / 6 * 166, w, 156);
                Ui.Enable(b, open);
                Ui.At(Ui.Icon(b.transform, open ? (t.Boss >= 0 ? "skull" : Sign(t.Objective)) : "lock", open ? (t.Boss >= 0 ? Ui.Bad : Ui.Gold) : Ui.Dim), 0.5f, 1, 0, 12, 42, 42);
                Ui.At(Ui.Label(b.transform, t.Name, 18, open ? Ui.Text : Ui.Dim, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 58, w - 12, 44);
                Ui.At(Ui.Label(b.transform, !open ? "Week " + (i / 3 + 1) : best.Empty ? "New" : best["score"].Int + " / 1000", 18, best.Empty ? Ui.Dim : Ui.Good, TextAnchor.MiddleCenter, true), 0.5f, 0, 0, -12, w - 12, 28);
            }
            bool done = s["defended"].Bool;
            Button d = Ui.At(ui.Button(body, done ? "Defended today" : "Daily defence  +40", Ui.Style.Primary, () => game.StartServer("defense", ""), done ? "check" : "Citadel", 22), 0, 1, 16, 602, 400, 78);
            Ui.At(ui.Button(body, "Weekly boss hunt", Ui.Style.Normal, () => game.StartServer("hunt", ""), "skull", 22), 0, 1, 428, 602, 360, 78);
            if (done) d.GetComponent<Image>().color = new Color(0.45f, 0.6f, 0.5f);
        }

        void TrialPopup(int n, Js best)
        {
            Mission t = Season.Trials[n];
            RectTransform c = Popup(600, 420);
            Ui.Put(Ui.Title(c, t.Name, 28, Ui.Gold, TextAnchor.MiddleCenter), 20, 18, 560, 42);
            Ui.Put(Ui.Label(c, t.Story + " " + t.Task + ".", 20, Ui.Text, TextAnchor.MiddleCenter), 40, 62, 520, 60);
            string[] rows = { "Victory", t.Second.Text, t.Third.Text, "Finish within " + t.Limit.ToString("0") + " seconds" }, points = { "600", "+150", "+150", "up to +100" };
            for (int i = 0; i < 4; i++) { Ui.Put(Ui.Label(c, rows[i], 19, Ui.Dim), 60, 136 + i * 32, 360, 30); Ui.Put(Ui.Label(c, points[i], 19, Ui.Gold, TextAnchor.MiddleRight, true), 400, 136 + i * 32, 140, 30); }
            Ui.Put(Ui.Label(c, "Your best: " + (best.Empty ? "none" : best["score"].Int + " points") + ". Everybody plays with a level 10 hero.", 18, Ui.Text, TextAnchor.MiddleCenter), 40, 274, 520, 40);
            Ui.At(ui.Button(c, "Cancel", Ui.Style.Quiet, ClosePopup), 0, 0, 30, -26, 250, 64);
            Ui.At(ui.Button(c, "Enter battle", Ui.Style.Primary, () => { ClosePopup(); game.StartServer("trial", n.ToString()); }, "arena"), 1, 0, -30, -26, 270, 64);
        }

        void Pass(Js s, float full)
        {
            int xp = s["passXp"].Int, tier = Mathf.Min(Season.PassTiers, xp / Season.PassTier);
            var claimed = new HashSet<string>(s["claimed"].List.Select(x => x.Str));
            Ui.At(Ui.Label(body, "Step " + tier + " / " + Season.PassTiers + "     " + xp % Season.PassTier + " / " + Season.PassTier + " season XP to the next", 20, Ui.Text, TextAnchor.MiddleLeft, true), 0, 1, 496, 206, 600, 46);
            Image area = Ui.At(Ui.Image(body, null, new Color(0, 0, 0, 0.001f), true), 0, 1, 16, 262, full, 420);
            area.gameObject.AddComponent<RectMask2D>();
            ScrollRect sr = area.gameObject.AddComponent<ScrollRect>();
            sr.vertical = false;
            RectTransform strip = Ui.Put(Ui.Rect("Strip", area.transform), 0, 0, Season.PassTiers * 158, 420);
            sr.content = strip;
            for (int t = 1; t <= Season.PassTiers; t++)
                for (int k = 0; k < 2; k++)
                {
                    bool premium = k == 1;
                    int at = t;
                    PassReward r = PassReward.Get(t, premium);
                    string key = "pass." + s["id"].Int + "." + (premium ? "premium" : "free") + "." + t;
                    bool have = claimed.Contains(key), can = !have && t <= tier && (!premium || s["premium"].Bool);
                    RectTransform b = Ui.Put(Ui.Box(strip, premium ? new Color(0.24f, 0.18f, 0.36f) : Ui.Raised, can ? Ui.Gold : Color.clear), (t - 1) * 158, 34 + k * 196, 150, 188);
                    if (k == 0) Ui.Put(Ui.Label(strip, t.ToString(), 20, t <= tier ? Ui.Gold : Ui.Dim, TextAnchor.MiddleCenter, true), (t - 1) * 158, 0, 150, 30);
                    string icon = r.Kind == PassKind.Cosmetic ? LookIcon(Cosmetics.Get(r.Amount).Kind) : r.Kind.ToString().ToLowerInvariant();
                    Ui.At(Ui.Icon(b, icon, r.Kind == PassKind.Runes ? new Color(0.6f, 0.75f, 1f) : r.Kind == PassKind.Cosmetic ? Look.Rgb(Cosmetics.Get(r.Amount).Tint) : Ui.Gold), 0.5f, 1, 0, 16, 58, 58);
                    Ui.At(Ui.Label(b, r.Text, 18, Ui.Text, TextAnchor.MiddleCenter, true), 0.5f, 1, 0, 80, 140, 44);
                    if (have) Ui.At(Ui.Icon(b, "check", Ui.Good), 0.5f, 0, 0, -14, 30, 30);
                    else if (can) Ui.At(ui.Button(b, "Claim", Ui.Style.Primary, () => Net.Post("/v1/pass/claim", Js.Write("tier", at, "premium", premium), j => { game.Sounds.Play(game.Sounds.Win, 0.4f); Net.Refresh(); }, e => Toast(Online.Words(e))), null, 18), 0.5f, 0, 0, -10, 130, 44);
                    else Ui.At(Ui.Icon(b, "lock", Ui.Dim), 0.5f, 0, 0, -16, 26, 26);
                }
            strip.anchoredPosition = new Vector2(-Mathf.Clamp((tier - 2) * 158, 0, Mathf.Max(0, Season.PassTiers * 158 - full)), 0);
        }

        // ---------------- daily things ----------------

        int questTab;
        void QuestPage(RectTransform all)
        {
            Shade(all, 0.85f);
            Header("Tasks and rewards");
            RectTransform days = Ui.At(Ui.Card(body), 0.5f, 1, 0, 74, 1080, 170);
            Ui.Put(Ui.Label(days, "Come back every day", 21, Ui.Text, TextAnchor.MiddleLeft, true), 24, 10, 400, 30);
            int today = P.CanLogin ? (P.QuestDay == P.LoginDay + 1 ? P.LoginStreak + 1 : 0) % 7 : P.LoginStreak % 7;
            for (int i = 0; i < 7; i++)
            {
                bool past = i < today || i == today && !P.CanLogin;
                RectTransform d = Ui.Put(Ui.Box(days, Ui.Raised, i == today && P.CanLogin ? Ui.Gold : Color.clear), 22 + i * 118, 46, 110, 108);
                Ui.At(Ui.Label(d, "Day " + (i + 1), 16, Ui.Dim, TextAnchor.MiddleCenter), 0.5f, 1, 0, 4, 100, 22);
                Ui.At(Ui.Icon(d, past ? "check" : "gold", past ? Ui.Good : Ui.Gold), 0.5f, 1, 0, 28, 38, 38);
                Ui.At(Ui.Label(d, Profile.LoginGold[i].ToString(), 19, Ui.Text, TextAnchor.MiddleCenter, true), 0.5f, 0, 0, -6, 100, 28);
            }
            Button claim = Ui.Put(ui.Button(days, P.CanLogin ? "Claim" : "Claimed", Ui.Style.Primary, () => { int g = P.ClaimLogin(); if (g > 0) { game.Save(); game.Sounds.Play(game.Sounds.Win, 0.5f); Toast("+" + g + " gold"); } Open(Page.Quests); }), 862, 70, 194, 62);
            Ui.Enable(claim, P.CanLogin);

            RectTransform c = Ui.At(Ui.Card(body), 0.5f, 1, 0, 256, 1080, 450);
            RectTransform tabs = Ui.Put(Ui.Rect("Tabs", c), 20, 14, 520, 46);
            ui.Tabs(tabs, new[] { "Daily", "Weekly", "Achievements" }, questTab, i => { questTab = i; Open(Page.Quests); }, 520, 46);
            Ui.Put(Ui.Label(c, P.QuestDay > P.WinDay ? "First win today: +75 gold" : "First win of the day: done", 18, Ui.Dim, TextAnchor.MiddleRight), 640, 14, 416, 46);
            RectTransform rows = ScrollIn(c, 20, 72, 1040, 362);
            float y = 0;
            if (questTab < 2)
                for (int i = questTab == 0 ? 0 : 3; i < (questTab == 0 ? 3 : 5); i++)
                {
                    int n = i;
                    Quest q = Quest.Get(i, Math.Max(0, P.QuestDay));
                    Task(rows, y, q.Text, P.QuestDone(i), q.Need, "+" + q.Gold + " gold, +" + q.Dust + " dust", (P.QuestClaimed & (1 << i)) != 0, () => P.ClaimQuest(n));
                    y += 82;
                }
            else
                foreach (int i in Enumerable.Range(0, Achievement.All.Length).OrderBy(i => P.CanClaim(i) ? 0 : (P.Claimed & (1 << i)) != 0 ? 2 : 1))
                {
                    int n = i;
                    Achievement a = Achievement.All[i];
                    Task(rows, y, a.Name + ": " + a.Text, Mathf.Min(a.Need, P.Stats[(int)a.Stat]), a.Need, "+" + a.Gold + " gold" + (a.Cosmetic >= 0 ? ", title" : ""), (P.Claimed & (1 << i)) != 0, () => P.ClaimAchievement(n));
                    y += 82;
                }
            rows.sizeDelta = new Vector2(0, y);
        }

        void Task(RectTransform rows, float y, string text, int done, int need, string reward, bool claimed, Func<bool> claim)
        {
            RectTransform r = Row(rows, y, 74);
            Ui.Put(Ui.Label(r, text, 20, claimed ? Ui.Dim : Ui.Text, TextAnchor.MiddleLeft, true), 18, 6, 560, 30);
            Ui.Meter m = Ui.Bar(r, claimed ? Ui.Dim : Ui.Good, false, 14); Ui.Put(m.Root, 18, 42, 420, 20); m.Set(done / (float)need, true); m.Label.text = done + " / " + need;
            Ui.Put(Ui.Label(r, reward, 18, Ui.Gold, TextAnchor.MiddleRight), 580, 0, 250, 74);
            Button b = Ui.At(ui.Button(r, claimed ? "Claimed" : "Claim", Ui.Style.Primary, () => { if (claim()) { game.Save(); game.Sounds.Play(game.Sounds.Win, 0.4f); Toast(reward); } Open(Page.Quests); }, null, 19), 1, 0.5f, -12, 0, 160, 52);
            Ui.Enable(b, !claimed && done >= need);
        }

        // ---------------- settings ----------------

        void SettingsPage(RectTransform all)
        {
            Shade(all, 0.88f);
            Header("Settings");
            RectTransform a = Ui.At(Ui.Card(body), 0, 1, 16, 76, 610, 620), b = Ui.At(Ui.Card(body), 1, 1, -16, 76, 610, 620);
            Ui.Put(Ui.Title(a, "Graphics", 24, Ui.Gold), 24, 12, 300, 38);
            RectTransform g = Ui.Put(Ui.Rect("Presets", a), 22, 56, 566, 46);
            ui.Tabs(g, new[] { "Auto", "Low", "Medium", "High", "Ultra" }, Settings.Preset, i => { Settings.Preset = i; game.Rebuild(); Open(Page.Settings); }, 566, 46);
            Ui.Put(Ui.Label(a, "In use: " + Settings.Quality + ". Danger marks are shown on every level.", 17, Ui.Dim), 24, 106, 560, 26);
            Switch(a, 142, "Save battery (30 frames)", Settings.Thirty, v => Settings.Thirty = v);
            Switch(a, 194, "Calm camera, less motion", Settings.Calm, v => Settings.Calm = v);
            Ui.Put(Ui.Title(a, "Sound", 24, Ui.Gold), 24, 250, 300, 38);
            Slide(a, 292, "Volume", Settings.Sound, 0, 1, v => Settings.Sound = v);
            Ui.Put(Ui.Title(a, "Language", 24, Ui.Gold), 24, 356, 300, 38);
            RectTransform l = Ui.Put(Ui.Rect("Languages", a), 22, 400, 566, 46);
            ui.Tabs(l, Words.Languages, Words.Language, i => { Words.Language = i; Open(Page.Settings); }, 566, 46);
            Ui.Put(Ui.Label(a, "Menus are translated. Story and descriptions are in English.", 17, Ui.Dim), 24, 450, 560, 26);

            Ui.Put(Ui.Title(b, "Controls", 24, Ui.Gold), 24, 12, 300, 38);
            Slide(b, 52, "Button size", Settings.ButtonSize, 0.8f, 1.2f, v => Settings.ButtonSize = v);
            Slide(b, 102, "Stick dead zone", Settings.Dead, 0.02f, 0.35f, v => Settings.Dead = v);
            Slide(b, 152, "Camera speed", Settings.CameraSpeed, 0.4f, 2f, v => Settings.CameraSpeed = v);
            Switch(b, 206, "Fire by itself at enemies in reach", Settings.AutoFire, v => Settings.AutoFire = v);
            Switch(b, 256, "Left-handed: walk with the right thumb", Settings.LeftHanded, v => Settings.LeftHanded = v);
            Ui.Put(Ui.Title(b, "Privacy and help", 24, Ui.Gold), 24, 306, 500, 38);
            Ui.Put(Ui.Label(b, "The game shows no advertising and does not track you. Online play stores a random account number, your hero name, your progress and your results. Google sign-in stores only an anonymous number, never your email address.", 18, Ui.Dim, TextAnchor.UpperLeft), 24, 346, 562, 108);
            Ui.Put(ui.Button(b, "Account", Ui.Style.Normal, () => Open(Page.Account), "hero", 20), 24, 462, 270, 58);
            Ui.Put(ui.Button(b, "Story again", Ui.Style.Quiet, () => Talk(Story.Opening, null), "bell", 20), 308, 462, 278, 58);
            Ui.Put(ui.Button(b, "Credits", Ui.Style.Quiet, () => Tell("Credits", "Characters and dungeon pieces: Kay Lousberg (CC0). Fonts: Cinzel and Alegreya Sans (SIL Open Font License). Guns, maps, sounds and everything else were made for this game."), null, 20), 24, 532, 270, 58);
            Ui.Put(Ui.Label(b, "Version " + Application.version + "  -  rules " + NetConfig.Version, 17, Ui.Dim, TextAnchor.MiddleRight), 308, 532, 278, 58);
        }

        void Switch(RectTransform c, float y, string text, bool on, Action<bool> set)
        {
            Ui.Put(Ui.Label(c, text, 20, Ui.Text), 24, y, 400, 44);
            Ui.Put(ui.Button(c, on ? "On" : "Off", on ? Ui.Style.Primary : Ui.Style.Quiet, () => { set(!on); PlayerPrefs.Save(); Open(Page.Settings); }, null, 19), 466, y, 120, 44);
        }

        void Slide(RectTransform c, float y, string text, float v, float min, float max, Action<float> set)
        {
            Ui.Put(Ui.Label(c, text, 20, Ui.Text), 24, y, 220, 46);
            ui.Slider(Ui.Put(Ui.Rect("Slide", c), 250, y, 334, 46), v, min, max, set);
        }

        // ---------------- account ----------------

        void AccountPage(RectTransform all)
        {
            Shade(all, 0.88f);
            Header("Account");
            RectTransform a = Ui.At(Ui.Card(body), 0, 1, 16, 76, 610, 620), b = Ui.At(Ui.Card(body), 1, 1, -16, 76, 610, 620);
            if (P.Vocation >= 0)
            {
                Ui.Put(Ui.Title(a, game.HeroName, 28, Ui.Gold), 24, 14, 500, 42);
                Ui.Put(Ui.Label(a, P.Class + ", level " + P.Hero.Level, 20, Ui.Dim), 24, 54, 500, 28);
                string[] names = { "Missions won", "Stars", "Battles won", "Rivals taken down", "Rune traps", "Bosses beaten", "Best boss hunt", "Against real players", "Spells cast", "Damage dealt" };
                string[] values = { P.Stats[0].ToString(), P.StarCount + " / 90", P.Stats[(int)Stat.Battles].ToString(), P.Stats[(int)Stat.Takedowns].ToString(), P.Stats[(int)Stat.Traps].ToString(), P.Stats[4].ToString(), P.HuntBest.ToString(), P.PvpWins + " won, " + P.PvpLosses + " lost", P.Stats[2].ToString(), P.Stats[7].ToString("N0") };
                for (int i = 0; i < names.Length; i++) { Ui.Put(Ui.Label(a, names[i], 20, Ui.Dim), 26, 98 + i * 42, 300, 36); Ui.Put(Ui.Label(a, values[i], 21, Ui.Text, TextAnchor.MiddleRight, true), 330, 98 + i * 42, 254, 36); }
                Ui.Put(ui.Button(a, "Change looks", Ui.Style.Normal, () => { heroTab = 4; Open(Page.Hero); }, "Armor", 20), 24, 540, 270, 58);
            }
            else Ui.Fill(Ui.Label(a, "Sign in to load a hero you already have, or go back and create a new one.", 21, Ui.Text, TextAnchor.MiddleCenter), 60, 0, 60, 0);

            Ui.Put(Ui.Title(b, "Online", 28, Ui.Gold), 24, 14, 500, 42);
            if (!Net.Configured) { Ui.Put(Ui.Label(b, "This version has no game server yet. Your progress is saved on this phone.", 20, Ui.Text, TextAnchor.UpperLeft), 24, 64, 560, 80); return; }
            string links = string.Join(", ", Net.Account["links"].List.Select(x => x.Str == "guest" ? "guest" : x.Str == "google" ? "Google" : "user name"));
            Ui.Put(Ui.Label(b, Net.SignedIn ? "Connected. Sign-in: " + links : Net.Busy ? "Connecting..." : "Not connected. " + Net.Problem, 19, Net.SignedIn ? Ui.Good : Ui.Dim, TextAnchor.UpperLeft), 24, 58, 560, 56);
            if (Net.SignedIn && Net.Problem != "") Ui.Put(Ui.Label(b, Net.Problem, 18, Ui.Bad, TextAnchor.UpperLeft), 24, 88, 560, 50);
            bool guestOnly = Net.SignedIn && !links.Contains("Google") && !links.Contains("user name");
            Ui.Put(Ui.Label(b, guestOnly ? "Add a user name or Google, or a lost phone means a lost hero." : Net.SignedIn ? "You can sign in on another phone." : "Sign in with an account you already have.", 19, guestOnly ? Ui.Gold : Ui.Dim), 24, 138, 560, 30);
            InputField user = Ui.Put(ui.Field(b, "User name"), 24, 178, 562, 56), pass = Ui.Put(ui.Field(b, "Password (8 or more letters)", true, 64), 24, 244, 562, 56);
            Action<string> after = e => { Toast(e == "" ? "Done." : e); user.text = pass.text = ""; Open(Now); };
            if (Net.SignedIn) Ui.Put(ui.Button(b, "Add this sign-in", Ui.Style.Primary, () => Net.Link(user.text, pass.text, after), null, 20), 24, 312, 562, 58);
            else
            {
                Ui.Put(ui.Button(b, "Sign in", Ui.Style.Primary, () => Net.Login(user.text, pass.text, false, after), null, 20), 24, 312, 275, 58);
                Ui.Put(ui.Button(b, "Create account", Ui.Style.Normal, () => Net.Login(user.text, pass.text, true, after), null, 20), 311, 312, 275, 58);
            }
            Button g = Ui.Put(ui.Button(b, Net.SignedIn ? "Add Google" : "Sign in with Google", Ui.Style.Quiet, () => { if (Net.SignedIn) Net.LinkGoogle(after); else Net.GoogleLogin(after); }, null, 20), 24, 382, 562, 58);
            Ui.Enable(g, GoogleSignIn.Available(Net.GoogleClient));
            if (!Net.SignedIn) { Ui.Put(ui.Button(b, "Connect as guest", Ui.Style.Quiet, () => { Net.Connect(); Open(Now); }, null, 20), 24, 452, 562, 58); return; }
            Ui.Put(ui.Button(b, "Sign out", Ui.Style.Quiet, () => Ask("Sign out?", guestOnly ? "This is a guest account. Without another sign-in you can only come back on this phone." : "Your hero stays on this phone and in the cloud.", "Sign out", () => { Net.Logout(); Open(Now); }), null, 19), 24, 540, 270, 56);
            Ui.Put(ui.Button(b, "Delete account", Ui.Style.Danger, () => Ask("Delete the online account?", "Cloud save, ranking, runes and bought looks are gone for good. The hero on this phone stays.", "Delete", () => Net.DeleteAccount(e => { Toast(e == "" ? "The account was deleted." : e); Open(Now); }), true), null, 19), 316, 540, 270, 56);
        }

        // ---------------- during and after a fight ----------------

        public void Pause(string task, Mission m, bool online, Action leave)
        {
            RectTransform c = Popup(600, m != null ? 420 : 280);
            Ui.Put(Ui.Title(c, online ? "The fight goes on" : "Paused", 30, Ui.Gold, TextAnchor.MiddleCenter), 20, 22, 560, 46);
            Ui.Put(Ui.Label(c, task, 21, Ui.Text, TextAnchor.MiddleCenter), 40, 72, 520, 50);
            if (m != null)
            {
                string[] goals = { "Finish the mission", m.Second.Text, m.Third.Text };
                for (int i = 0; i < 3; i++) { Ui.Put(Ui.Icon(c, "star", Ui.Gold), 90, 138 + i * 42, 26, 26); Ui.Put(Ui.Label(c, goals[i], 20, Ui.Text), 130, 132 + i * 42, 420, 38); }
            }
            Ui.At(ui.Button(c, "Leave fight", Ui.Style.Danger, () => { ClosePopup(); leave(); }), 0, 0, 30, -28, 260, 68);
            Ui.At(ui.Button(c, "Keep fighting", Ui.Style.Primary, ClosePopup), 1, 0, -30, -28, 260, 68);
        }

        public class Outcome
        {
            public string Title, Text = "", Again;
            public bool Good;
            public int Stars = -1, Gold, Xp, Iron, Dust, Threads, Level, LevelBefore;
            public float XpFrom, XpTo;
            public Item? Item;
            public Action Next, Lobby;
        }

        float resultAge = -1;
        Ui.Meter resultXp;
        Outcome outcome;
        readonly List<RectTransform> resultStars = new List<RectTransform>();
        readonly List<KeyValuePair<Text, int>> counters = new List<KeyValuePair<Text, int>>();

        // Stars fly in one by one, numbers count up, the experience bar fills.
        public void Result(Outcome o)
        {
            outcome = o;
            resultAge = 0;
            resultStars.Clear();
            counters.Clear();
            bool stars = o.Stars >= 0;
            RectTransform c = Popup(680, 540);
            Text title = Ui.Put(Ui.Title(c, o.Title, 52, o.Good ? Ui.Gold : Ui.Bad, TextAnchor.MiddleCenter), 20, 14, 640, 70);
            title.name = "Outcome";
            float y = 92;
            if (stars)
            {
                for (int i = 0; i < 3; i++)
                {
                    RectTransform s = Ui.Put(Ui.Rect("Star", c), 205 + i * 94, y - (i == 1 ? 8 : 0), 82, 82);
                    Ui.Fill(Ui.Icon(s, "star", new Color(0.2f, 0.27f, 0.38f)));
                    Image on = Ui.Fill(Ui.Icon(s, "star", Ui.Gold));
                    on.enabled = (o.Stars & (1 << i)) != 0;
                    on.transform.localScale = Vector3.zero;
                    if (on.enabled) resultStars.Add(on.rectTransform);
                }
                y += 92;
            }
            string[] icons = { "gold", "iron", "dust", "threads" };
            int[] n = { o.Gold, o.Iron, o.Dust, o.Threads };
            Color[] colors = { Ui.Gold, new Color(0.75f, 0.8f, 0.88f), new Color(0.7f, 0.55f, 1f), new Color(1f, 0.6f, 0.75f) };
            int count = n.Count(v => v > 0) + (o.Item.HasValue ? 1 : 0), at = 0;
            float x0 = 340 - count * 60;
            for (int i = 0; i < 4; i++)
            {
                if (n[i] <= 0) continue;
                RectTransform t = Ui.Put(Ui.Inner(c), x0 + at * 120, y, 112, 96);
                Ui.At(Ui.Icon(t, icons[i], colors[i]), 0.5f, 1, 0, 10, 42, 42);
                Text v = Ui.At(Ui.Label(t, "0", 22, Ui.Text, TextAnchor.MiddleCenter, true), 0.5f, 0, 0, -6, 104, 30);
                counters.Add(new KeyValuePair<Text, int>(v, n[i]));
                at++;
            }
            if (o.Item.HasValue) Ui.Put(ItemTile(c, o.Item.Value, false, null), x0 + at * 120 + 4, y, 96, 96);
            if (count > 0) y += 108;
            if (o.Xp > 0)
            {
                Ui.Put(Ui.Label(c, "Level " + o.Level, 20, Ui.Text, TextAnchor.MiddleLeft, true), 60, y, 160, 30);
                Ui.Put(Ui.Label(c, "+" + o.Xp + " XP", 20, Ui.Good, TextAnchor.MiddleRight, true), 460, y, 160, 30);
                resultXp = Ui.Bar(c, Ui.Gold); Ui.Put(resultXp.Root, 58, y + 32, 564, 18); resultXp.Set(o.XpFrom, true);
                y += 58;
            }
            else resultXp = null;
            Ui.Put(Ui.Label(c, o.Text, 20, Ui.Text, TextAnchor.UpperCenter), 50, y, 580, 440 - y);
            Ui.At(ui.Button(c, "Lobby", Ui.Style.Quiet, () => { resultAge = -1; ClosePopup(); o.Lobby(); }), 0, 0, 36, -28, 290, 70);
            Ui.At(ui.Button(c, o.Again, Ui.Style.Primary, () => { resultAge = -1; ClosePopup(); o.Next(); }), 1, 0, -36, -28, 290, 70);
        }

        void TickResult()
        {
            if (resultAge < 0 || popup == null) return;
            float before = resultAge;
            resultAge += View.Fixed.x > 0 ? 9 : Time.unscaledDeltaTime;
            for (int i = 0; i < resultStars.Count; i++)
            {
                if (resultStars[i] == null) return;
                float t = Mathf.Clamp01((resultAge - 0.35f - i * 0.35f) * 4);
                resultStars[i].localScale = Vector3.one * (t < 1 ? t * (1.9f - 0.9f * t) : 1);
                float ding = 0.35f + i * 0.35f;
                if (before < ding && resultAge >= ding) game.Sounds.Play(game.Sounds.Click, 0.8f);
            }
            float k = Mathf.Clamp01((resultAge - 0.3f) * 1.4f);
            foreach (KeyValuePair<Text, int> c in counters) if (c.Key != null) c.Key.text = Mathf.RoundToInt(c.Value * k).ToString();
            TickBattleResult(k);
            if (resultXp == null || resultXp.Root == null) return;
            // A level-up fills the bar completely first.
            bool rose = outcome.Level > outcome.LevelBefore;
            resultXp.Set(!rose ? Mathf.Lerp(outcome.XpFrom, outcome.XpTo, k) : k < 0.6f ? Mathf.Lerp(outcome.XpFrom, 1, k / 0.6f) : Mathf.Lerp(0, outcome.XpTo, (k - 0.6f) / 0.4f), true);
        }
    }
}
