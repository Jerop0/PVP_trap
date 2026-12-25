using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    // Lifetime counters. Quests and achievements read them. Only add at the end.
    public enum Stat { Missions, Kills, Spells, Duels, Bosses, Stars, Upgrades, Damage, Healing, Hunts, Battles, Traps, Takedowns, Guns }

    public class Achievement
    {
        public string Name, Text;
        public Stat Stat;
        public int Need, Gold, Cosmetic = -1;
        public Achievement(string name, string text, Stat stat, int need, int gold, int cosmetic = -1) { Name = name; Text = text; Stat = stat; Need = need; Gold = gold; Cosmetic = cosmetic; }

        // Saved by position: only add at the end.
        public static readonly Achievement[] All =
        {
            new Achievement("First Blood", "Defeat 10 enemies", Stat.Kills, 10, 60),
            new Achievement("Grave Digger", "Defeat 200 enemies", Stat.Kills, 200, 400),
            new Achievement("Army of One", "Defeat 1000 enemies", Stat.Kills, 1000, 1500),
            new Achievement("On the Road", "Win 5 missions", Stat.Missions, 5, 100),
            new Achievement("Veteran", "Win 50 missions", Stat.Missions, 50, 800),
            new Achievement("Rune Scholar", "Cast 300 spells", Stat.Spells, 300, 250),
            new Achievement("Archmage", "Cast 3000 spells", Stat.Spells, 3000, 1200),
            new Achievement("Bell Breaker", "Beat 5 bosses", Stat.Bosses, 5, 300),
            new Achievement("Boss Breaker", "Beat 25 bosses", Stat.Bosses, 25, 1000, 72),
            new Achievement("Duelist", "Win 25 one against one battles", Stat.Duels, 25, 800, 73),
            new Achievement("Star Gazer", "Earn 30 stars", Stat.Stars, 30, 500),
            new Achievement("Constellation", "Earn all 90 stars", Stat.Stars, 90, 3000),
            new Achievement("Blacksmith's Friend", "Upgrade guns or equipment 20 times", Stat.Upgrades, 20, 400),
            new Achievement("Two Sides", "Spring 25 rune traps", Stat.Traps, 25, 250),
            new Achievement("Trap Setter", "Spring 250 rune traps", Stat.Traps, 250, 1200, 75),
            new Achievement("Team Player", "Win 10 battles", Stat.Battles, 10, 300),
            new Achievement("Warlord", "Win 100 battles", Stat.Battles, 100, 2000, 76),
            new Achievement("Gunslinger", "Take down 100 rivals", Stat.Takedowns, 100, 400),
            new Achievement("Storm of Lead", "Take down 1000 rivals", Stat.Takedowns, 1000, 2000),
            new Achievement("Armoury", "Own every gun", Stat.Guns, 11, 1500, 86),
        };
    }

    public class Quest
    {
        public string Text;
        public Stat Stat;
        public int Need, Gold, Dust;
        public Quest(string text, Stat stat, int need, int gold, int dust) { Text = text; Stat = stat; Need = need; Gold = gold; Dust = dust; }

        static readonly Quest[] Daily =
        {
            new Quest("Win 2 missions", Stat.Missions, 2, 60, 1), new Quest("Win a battle", Stat.Battles, 1, 60, 1), new Quest("Spring 5 rune traps", Stat.Traps, 5, 60, 1),
            new Quest("Defeat 15 enemies", Stat.Kills, 15, 50, 1), new Quest("Take down 10 rivals", Stat.Takedowns, 10, 60, 1), new Quest("Cast 30 spells", Stat.Spells, 30, 40, 1),
            new Quest("Beat a boss", Stat.Bosses, 1, 80, 2), new Quest("Win a duel", Stat.Duels, 1, 60, 1), new Quest("Upgrade a gun or an item", Stat.Upgrades, 1, 40, 1),
        };
        static readonly Quest[] Weekly =
        {
            new Quest("Win 12 missions", Stat.Missions, 12, 300, 5), new Quest("Win 8 battles", Stat.Battles, 8, 350, 6), new Quest("Beat 5 bosses", Stat.Bosses, 5, 350, 6), new Quest("Spring 40 rune traps", Stat.Traps, 40, 300, 5),
            new Quest("Defeat 100 enemies", Stat.Kills, 100, 300, 5), new Quest("Take down 60 rivals", Stat.Takedowns, 60, 300, 5), new Quest("Win 5 duels", Stat.Duels, 5, 300, 5),
        };

        // The same for every player on the same day (or week). Three daily, two weekly.
        public static Quest Get(int slot, int day)
        {
            return slot < 3 ? Daily[(day * 5 + slot * 3 + day / 9 % 3) % Daily.Length] : Weekly[(day / 7 + (slot - 3) * 2) % Weekly.Length];
        }
        public const int Count = 5;
    }

    public class Reward
    {
        public int Gold, Xp, Iron, Dust, Threads, Levels, NewStars;
        public Item? Item;
        public bool FirstClear, Trophy;
        public int Rating, Change;          // bot league
    }

    // Everything the player owns. No Unity here, so it can be tested and checked by a server.
    public class Profile
    {
        public const int Version = 4, MaxItems = 60;
        public readonly Progress[] Heroes = { new Progress(), new Progress(), new Progress(), new Progress() };
        public int Vocation { get; private set; } = -1;
        public ClassId Class { get { return (ClassId)Math.Max(0, Vocation); } }
        public Progress Hero { get { return Heroes[Math.Max(0, Vocation)]; } }
        public int BuildMask;
        public readonly int[] Stars = new int[Missions.All.Length];
        public int Gold, Iron, Dust, Threads, MissionsDone, Trophies, HuntBest, PvpWins, PvpLosses;
        public Loadout Loadout = Loadout.Starter;
        public Loadout Arena = Loadout.Starter;          // for equal duels, where every spell is open to everybody
        public readonly int[] Ranks = new int[7];
        public int Talent1, Talent2, Focus;             // 0 = not chosen, 1 or 2
        public readonly List<Item> Bag = new List<Item>();
        public readonly int[] Worn = new int[Items.Slots];              // place in the bag + 1, 0 = nothing
        public readonly HashSet<int> Owned = new HashSet<int>();        // cosmetics
        public readonly int[] Wears = new int[Looks];                   // cosmetic id per kind
        const int Looks = 8;
        public readonly int[] Stats = new int[14];
        readonly int[] guns = new int[Guns.All.Length];                 // 0 = not owned, otherwise rank + 1
        public readonly int[] League = new int[Modes.All.Length], LeagueWins = new int[Modes.All.Length], LeagueGames = new int[Modes.All.Length];      // against bots, per mode
        public int Claimed;                                             // achievements, one bit each
        public int QuestDay = -1, LoginDay = -1, LoginStreak, WinDay = -1;
        public readonly int[] QuestStart = new int[Quest.Count];        // the counter when the quest began
        public int QuestClaimed;                                        // bits
        public int IntroSeen;

        public Profile()
        {
            for (int i = 0; i < Looks; i++) Wears[i] = Cosmetics.Default((CosmeticKind)i).Id;
            for (int i = 0; i < League.Length; i++) League[i] = Scoring.StartRating;
            StarterGuns();
        }

        // Once and for good. There is no other way to set a vocation.
        public bool Choose(ClassId id)
        {
            if (Vocation != -1 || (uint)id >= 4) return false;
            Vocation = (int)id;
            StarterGear();
            return true;
        }

        void StarterGear()
        {
            if (Bag.Count > 0) return;
            Bag.Add(new Item(Items.IdOf(ItemSlot.Weapon, 0, Class), 0));
            Bag.Add(new Item(Items.IdOf(ItemSlot.Armor, 0, Class), 0));
            Worn[(int)ItemSlot.Weapon] = 1;
            Worn[(int)ItemSlot.Armor] = 2;
        }

        // ---------------- campaign ----------------

        public bool Open(int n)
        {
            if (n < 0 || n >= Stars.Length) return false;
            if (Stars[n] != 0 || n == 0) return true;
            int slot = n % 6;
            if (slot == 2 && Stars[n + 1] != 0) return true;        // whoever is further down the road may take the side path too
            return Stars[n - (slot == 3 || slot == 5 ? 2 : 1)] != 0;
        }

        public int Next
        {
            get
            {
                // The road goes on after the furthest win. Gaps that an old save left behind come last.
                int far = Stars.Length - 1;
                while (far > 0 && Stars[far] == 0) far--;
                for (int i = 0; i < Stars.Length; i++)
                {
                    int n = (far + i) % Stars.Length;
                    if (!Missions.All[n].Side && Stars[n] == 0 && Open(n)) return n;
                }
                return Stars.Length - 1;
            }
        }

        public int StarCount { get { int sum = 0; foreach (int v in Stars) sum += Count(v); return sum; } }
        public static int Count(int v) { return (v & 1) + ((v >> 1) & 1) + ((v >> 2) & 1); }
        public bool Restored(int chapter) { return Stars[chapter * 6 + 5] != 0; }       // the region is saved
        public bool Finished { get { return Stars[Stars.Length - 1] != 0; } }
        public int TrophyCount { get { int n = 0; for (int i = 0; i < Monsters.Bosses.Length; i++) if ((Trophies & (1 << i)) != 0) n++; return n; } }

        // Pays one mission. stars = Encounter.Stars(). A replay pays half; stars are never taken away.
        public Reward FinishMission(int index, int stars, int lootGold = 0)
        {
            var r = new Reward();
            if (!Open(index)) return r;
            Mission m = Missions.All[index];
            bool won = (stars & 1) != 0;
            r.FirstClear = won && Stars[index] == 0;
            int before = StarCount;
            if (won) { Stars[index] |= stars & 7; MissionsDone++; Stats[(int)Stat.Missions]++; }
            r.NewStars = StarCount - before;
            Stats[(int)Stat.Stars] = StarCount;
            r.Gold = (won ? (r.FirstClear ? m.Gold : m.Gold / 2) + lootGold : 8) + 100 * (StarCount / 12 - before / 12);
            r.Xp = won ? m.Xp : 12 + 2 * index;
            if (won)
            {
                r.Iron = r.FirstClear ? m.Iron * 2 : m.Iron;
                r.Dust = r.FirstClear ? m.Dust * 2 : m.Dust;
                r.Threads = r.FirstClear ? m.Threads : 0;
                if (m.Boss >= 0)
                {
                    Stats[(int)Stat.Bosses]++;
                    r.Trophy = (Trophies & (1 << m.Boss)) == 0;
                    Trophies |= 1 << m.Boss;
                    if (r.FirstClear) r.Item = GiveItem(new Item(Items.IdOf(m.Boss % 2 == 0 ? ItemSlot.Relic : ItemSlot.Ring, Math.Min(5, m.Boss + 1), Class), 0));
                }
                if (Finished) { Owned.Add(7); Owned.Add(71); }
            }
            Pay(r);
            return r;
        }

        public void Pay(Reward r)
        {
            Gold += r.Gold; Iron += r.Iron; Dust += r.Dust; Threads += r.Threads;
            r.Levels += Hero.AddXp(r.Xp);
        }

        // ---------------- equipment ----------------

        Item? GiveItem(Item i)
        {
            if (Bag.Count >= MaxItems) { Iron += Items.SalvageIron(i); return null; }
            Bag.Add(i);
            return i;
        }

        public Item? WornIn(ItemSlot s) { int i = Worn[(int)s] - 1; return i >= 0 && i < Bag.Count ? Bag[i] : (Item?)null; }
        public bool IsWorn(int bag) { return Array.IndexOf(Worn, bag + 1) >= 0; }

        public bool Wear(int bag)
        {
            if (Vocation < 0 || bag < 0 || bag >= Bag.Count) return false;
            ItemDef d = Bag[bag].Info;
            if (!Items.Fits(d, Class, Hero.Level)) return false;
            Worn[(int)d.Slot] = bag + 1;
            return true;
        }

        bool Take(int gold, int iron = 0, int dust = 0)
        {
            if (Gold < gold || Iron < iron || Dust < dust) return false;
            Gold -= gold; Iron -= iron; Dust -= dust;
            return true;
        }

        // craft = pay with iron and a third of the gold.
        public bool Buy(int def, bool craft)
        {
            if (Vocation < 0 || def < 0 || def >= Items.All.Length || Bag.Count >= MaxItems) return false;
            ItemDef d = Items.All[def];
            if (!Items.Fits(d, Class, Hero.Level) || !(craft ? Take(Items.CraftGold(d), Items.CraftIron(d)) : Take(d.Price))) return false;
            Bag.Add(new Item(def, 0));
            return true;
        }

        public bool Upgrade(int bag)
        {
            if (bag < 0 || bag >= Bag.Count) return false;
            Item i = Bag[bag];
            if (i.Plus >= Items.MaxPlus || !Take(Items.UpgradeGold(i), Items.UpgradeIron(i))) return false;
            i.Plus++;
            Bag[bag] = i;
            Stats[(int)Stat.Upgrades]++;
            return true;
        }

        public bool Salvage(int bag)
        {
            if (bag < 0 || bag >= Bag.Count || IsWorn(bag)) return false;
            Iron += Items.SalvageIron(Bag[bag]);
            Bag.RemoveAt(bag);
            for (int s = 0; s < Worn.Length; s++) if (Worn[s] > bag + 1) Worn[s]--;
            return true;
        }

        // ---------------- guns ----------------

        void StarterGuns()
        {
            foreach (GunDef g in Guns.All) if (g.Price == 0 && guns[g.Id] == 0) guns[g.Id] = 1;
            CountGuns();
        }
        void CountGuns() { int n = 0; foreach (int g in guns) if (g > 0) n++; Stats[(int)Stat.Guns] = n; }

        public bool OwnsGun(int id) { return id >= 0 && id < guns.Length && guns[id] > 0; }
        public int GunRank(int id) { return OwnsGun(id) ? guns[id] - 1 : 0; }

        public bool BuyGun(int id)
        {
            if (Vocation < 0 || id < 0 || id >= guns.Length || guns[id] > 0) return false;
            GunDef g = Guns.All[id];
            if (Hero.Level < g.Level || !Take(g.Price)) return false;
            guns[id] = 1;
            CountGuns();
            return true;
        }

        public bool ForgeGun(int id)
        {
            if (Vocation < 0 || !OwnsGun(id)) return false;
            int rank = GunRank(id);
            if (rank >= Guns.MaxRank || !Take(Guns.RankGold(rank), Guns.RankIron(rank))) return false;
            guns[id]++;
            Stats[(int)Stat.Upgrades]++;
            return true;
        }

        // Light weapons go into the second hand by themselves.
        public bool EquipGun(int id)
        {
            if (Vocation < 0 || !OwnsGun(id)) return false;
            Loadout = Guns.All[id].Side ? Loadout.Arm(Loadout.Gun, id) : Loadout.Arm(id, Loadout.Side);
            return true;
        }

        // In the arena every gun is open to everybody.
        public bool EquipArenaGun(int id)
        {
            if (Vocation < 0 || id < 0 || id >= Guns.All.Length) return false;
            Arena = Guns.All[id].Side ? Arena.Arm(Arena.Gun, id) : Arena.Arm(id, Arena.Side);
            return true;
        }

        // ---------------- battles ----------------

        // How good the bots are that somebody with this rating meets, 0 to 1.
        public static float BotSkill(int rating) { return Math.Max(0.05f, Math.Min(1f, (rating - 800) / 1200f)); }

        // Pays one battle. score: 1 won, 0.5 draw, 0 lost. place: showdown only, 1 = last one standing. rank: 0 = most points of the own team.
        // league: against bots, moves the bot league. Online battles are rated by the server.
        public Reward FinishBattle(ModeDef mode, double score, int place, int rank, Fighter me, float seconds, bool league)
        {
            var r = new Reward { Rating = League[mode.Id] };
            bool won = score > 0.9;
            float length = Math.Max(0.3f, Math.Min(1.7f, seconds / 150f));
            int level = Math.Min(40, Hero.Level);
            r.Gold = (int)(((won ? 70 : score > 0.4 ? 50 : 35) + 4 * level) * length);
            r.Xp = (int)(((won ? 60 : score > 0.4 ? 45 : 34) + 9 * level) * length);
            r.Iron = won ? 1 + (int)(length * 2) : 1;
            r.Dust = won ? 1 : 0;
            Stats[(int)Stat.Takedowns] += me.Kills;
            Stats[(int)Stat.Traps] += me.Traps;
            if (won)
            {
                Stats[(int)Stat.Battles]++;
                if (mode.Rule == Rule.Rounds) Stats[(int)Stat.Duels]++;
                if (mode.Rule == Rule.Raid) { Stats[(int)Stat.Bosses]++; r.Dust += 2; r.Iron += 3; }
            }
            if (league && mode.Ladder) Rate(mode, score, place, rank, r);
            Pay(r);
            return r;
        }

        // Walking away from a battle against bots: rated like the worst defeat, and no pay.
        public Reward LeaveBattle(ModeDef mode)
        {
            var r = new Reward { Rating = League[mode.Id] };
            if (mode.Ladder) Rate(mode, 0, Places.Length, mode.Size, r);
            return r;
        }

        static readonly int[] Places = { 30, 20, 11, 4, -4, -10, -16, -20 };
        void Rate(ModeDef mode, double score, int place, int rank, Reward r)
        {
            LeagueGames[mode.Id]++;
            if (score > 0.9) LeagueWins[mode.Id]++;
            int change;
            if (mode.Rule == Rule.Showdown) change = Places[Math.Max(1, Math.Min(Places.Length, place)) - 1];
            else
            {
                // Bots are always as strong as the rating says, so winning half of the battles keeps it where it is. In a big team the own part counts too.
                change = Scoring.Elo(1000, 1000, score);
                if (mode.Size >= 3) change += 4 - 8 * Math.Min(mode.Size - 1, Math.Max(0, rank)) / (mode.Size - 1);
            }
            int before = League[mode.Id];
            League[mode.Id] = Math.Max(0, before + change);
            r.Rating = League[mode.Id];
            r.Change = r.Rating - before;
        }

        // ---------------- skills ----------------

        public bool Equip(int slot, int ability)
        {
            if (Vocation < 0 || slot < 0 || slot > 2) return false;
            ClassInfo c = Classes.Get(Class);
            if (ability < 0 || ability >= c.Abilities.Length || c.Abilities[ability].Unlock > Hero.Level) return false;
            Loadout = Loadout.With(slot, ability);
            return true;
        }

        public bool EquipArena(int slot, int ability)
        {
            if (Vocation < 0 || slot < 0 || slot > 2) return false;
            Loadout l = Arena.With(slot, ability);
            if (ability < 0 || !l.Legal(Classes.Get(Class), NetConfig.DuelLevel)) return false;
            Arena = l;
            return true;
        }

        public bool ArenaPassive(int n) { if (Vocation < 0 || n < 0 || n > 2) return false; Arena.Passive = n; return true; }

        public bool ChoosePassive(int n)
        {
            if (Vocation < 0 || Hero.Level < Classes.PassiveLevel || n < 0 || n > 2) return false;
            Loadout.Passive = n;
            return true;
        }

        // tier 0, 1: talents. tier 2: focus. Free to change between fights.
        public bool ChooseTalent(int tier, int choice)
        {
            int need = tier == 0 ? Classes.TalentLevel : tier == 1 ? Classes.Talent2Level : Classes.FocusLevel;
            if (Vocation < 0 || Hero.Level < need || choice < 1 || choice > 2) return false;
            if (tier == 0) Talent1 = choice; else if (tier == 1) Talent2 = choice; else Focus = choice;
            return true;
        }

        public static int RankDust(int rank) { return 2 * (rank + 1); }
        public static int RankGold(int rank) { return 60 * (rank + 1); }
        public bool Train(int ability)
        {
            if (Vocation < 0 || ability < 0 || ability > 6 || Ranks[ability] >= Classes.MaxRank) return false;
            Ability a = ability == 6 ? Classes.Get(Class).Ultimate : Classes.Get(Class).Abilities[ability];
            if (a.Unlock > Hero.Level || !Take(RankGold(Ranks[ability]), 0, RankDust(Ranks[ability]))) return false;
            Ranks[ability]++;
            return true;
        }

        // Gear, talents, mastery and 3% for every boss trophy. Used in missions and boss hunt only.
        public Power TotalPower()
        {
            float t = 0.03f * TrophyCount;
            Power p = new Power(1 + t, 1 + t).Plus(Classes.TalentPower(Talent1, Talent2, Focus)).Plus(Classes.MasteryPower(Hero.Level));
            for (int s = 0; s < Items.Slots; s++) { Item? i = WornIn((ItemSlot)s); if (i.HasValue) p = p.Plus(i.Value.Stats); }
            return p.Capped();
        }

        public Build MissionBuild()
        {
            var b = new Build { Class = Classes.Get(Class), Progress = Hero, Gear = TotalPower(), Loadout = Loadout.Legal(Classes.Get(Class), Hero.Level) ? Loadout : Loadout.Starter };
            b.GunRank = GunRank(b.Loadout.Gun);
            b.SideRank = GunRank(b.Loadout.Side);
            Array.Copy(Ranks, b.Ranks, 7);
            return b;
        }

        // Level 10, no gear. A spell above level 10 does not exist, so everybody can use all of theirs.
        public Build FairBuild() { return Build.Fair(Class, FairLoadout); }
        Loadout FairLoadout { get { return Arena.Legal(Classes.Get(Class), NetConfig.DuelLevel) ? Arena : Loadout.Starter; } }

        // ---------------- looks ----------------

        public bool OwnsLook(int id)
        {
            Cosmetic c = Cosmetics.Get(id);
            return c != null && (Owned.Contains(id) || Cosmetics.Default(c.Kind) == c);
        }

        // Rune prices are paid on the server only, so this refuses them.
        public bool BuyLook(int id)
        {
            Cosmetic c = Cosmetics.Get(id);
            if (c == null || OwnsLook(id) || c.Gold <= 0 || !Take(c.Gold)) return false;
            Owned.Add(id);
            return true;
        }

        // Cosmetic fragments: a slow free way to every gold look.
        public const int ThreadsPerLook = 20;
        public bool WeaveLook(int id)
        {
            Cosmetic c = Cosmetics.Get(id);
            if (c == null || OwnsLook(id) || c.Gold <= 0 || Threads < ThreadsPerLook) return false;
            Threads -= ThreadsPerLook;
            Owned.Add(id);
            return true;
        }

        public bool WearLook(int id)
        {
            if (!OwnsLook(id)) return false;
            Wears[(int)Cosmetics.Get(id).Kind] = id;
            return true;
        }

        public PlayerInfo Info(string name)
        {
            Item? w = WornIn(ItemSlot.Weapon);
            return new PlayerInfo
            {
                Class = Class, Weapon = w.HasValue ? (int)w.Value.Info.Rarity : 0, Outfit = Wears[0], Wings = Wears[1], Aura = Wears[2], Spells = Wears[5], Title = Wears[6], Skin = Wears[7],
                Level = Hero.Level, Loadout = FairLoadout, Name = name
            };
        }

        // ---------------- coming back ----------------

        // Call with the number of days since 1970 (UTC).
        public void NewDay(int day)
        {
            if (day <= QuestDay) return;        // turning the clock back gives nothing
            bool week = QuestDay < 0 || day / 7 != QuestDay / 7;
            QuestDay = day;
            for (int i = 0; i < Quest.Count; i++)
            {
                if (i >= 3 && !week) continue;
                QuestStart[i] = Stats[(int)Quest.Get(i, day).Stat];
                QuestClaimed &= ~(1 << i);
            }
        }

        public int QuestDone(int slot) { Quest q = Quest.Get(slot, Math.Max(0, QuestDay)); return Math.Max(0, Math.Min(q.Need, Stats[(int)q.Stat] - QuestStart[slot])); }
        public bool ClaimQuest(int slot)
        {
            if (slot < 0 || slot >= Quest.Count || QuestDay < 0 || (QuestClaimed & (1 << slot)) != 0) return false;
            Quest q = Quest.Get(slot, QuestDay);
            if (QuestDone(slot) < q.Need) return false;
            QuestClaimed |= 1 << slot;
            Gold += q.Gold; Dust += q.Dust;
            return true;
        }

        public static readonly int[] LoginGold = { 40, 60, 80, 100, 120, 150, 300 };
        public bool CanLogin { get { return QuestDay > LoginDay; } }
        public int ClaimLogin()
        {
            if (!CanLogin) return 0;
            LoginStreak = QuestDay == LoginDay + 1 ? LoginStreak + 1 : 0;
            LoginDay = QuestDay;
            int gold = LoginGold[LoginStreak % 7];
            Gold += gold;
            if (LoginStreak % 7 == 6) Threads += 3;
            return gold;
        }

        // The first win of the day in any mode.
        public int FirstWin()
        {
            if (QuestDay <= WinDay) return 0;
            WinDay = QuestDay;
            Gold += 75;
            return 75;
        }

        public bool CanClaim(int a) { return (Claimed & (1 << a)) == 0 && Stats[(int)Achievement.All[a].Stat] >= Achievement.All[a].Need; }
        public bool ClaimAchievement(int a)
        {
            if (a < 0 || a >= Achievement.All.Length || !CanClaim(a)) return false;
            Claimed |= 1 << a;
            Gold += Achievement.All[a].Gold;
            if (Achievement.All[a].Cosmetic >= 0) Owned.Add(Achievement.All[a].Cosmetic);
            return true;
        }

        // Adds what happened in one fight to the lifetime counters.
        public void Count(Fighter me, int kills)
        {
            Stats[(int)Stat.Kills] += kills;
            Stats[(int)Stat.Spells] += me.SpellCasts;
            Stats[(int)Stat.Damage] += (int)me.Dealt;
            Stats[(int)Stat.Healing] += (int)me.Healed;
            Hero.Train((me.WeaponHits + 5) / 6, me.SpellCasts);         // guns hit far more often than the old weapons did
        }

        // ---------------- saving ----------------
        // A save is a list of names and whole numbers. The same list is stored on the phone and in the cloud.

        public void Load(Func<string, int, int> get)
        {
            int id = get("rt.hero", -1);
            Vocation = id >= 0 && id < 4 ? id : -1;
            BuildMask = get("rt.skills", 0) & 7;
            Gold = Math.Max(0, get("gold", 0)); MissionsDone = get("missions", 0); Trophies = get("trophies", 0); HuntBest = get("hunt", 0);
            PvpWins = get("pvpw", 0); PvpLosses = get("pvpl", 0);
            LoadStars(get);
            for (int c = 0; c < 4; c++)
            {
                string k = "c" + c + ".";
                Progress p = Heroes[c];
                p.Level = Clamp(get(k + "level", 1), 1, Progress.MaxLevel); p.Xp = Math.Max(0, get(k + "xp", 0));
                p.WeaponSkill = Clamp(get(k + "ws", Progress.StartSkill), Progress.StartSkill, Progress.MaxSkill); p.WeaponTries = Math.Max(0, get(k + "wt", 0));
                p.MagicSkill = Clamp(get(k + "ms", Progress.StartSkill), Progress.StartSkill, Progress.MaxSkill); p.MagicTries = Math.Max(0, get(k + "mt", 0));
            }

            Bag.Clear();
            Owned.Clear();
            Array.Clear(Worn, 0, Worn.Length);
            for (int i = 0; i < Looks; i++) Wears[i] = Cosmetics.Default((CosmeticKind)i).Id;
            for (int i = 0; i < guns.Length; i++) guns[i] = Clamp(get("gun." + i, 0), 0, Guns.MaxRank + 1);
            for (int i = 0; i < League.Length; i++) { League[i] = Clamp(get("lg." + i, Scoring.StartRating), 0, 9999); LeagueWins[i] = Math.Max(0, get("lw." + i, 0)); LeagueGames[i] = Math.Max(0, get("ln." + i, 0)); }
            StarterGuns();
            if (get("rt.v", 0) < 3) { MigrateGear(get); return; }

            Iron = Math.Max(0, get("iron", 0)); Dust = Math.Max(0, get("dust", 0)); Threads = Math.Max(0, get("threads", 0));
            Loadout = new Loadout { A = get("lo.a", 0), B = get("lo.b", 1), C = get("lo.c", 2), Passive = get("lo.p", -1) }.Arm(Hand("lo.g", Guns.Warden, get), Hand("lo.s", Guns.Sidewinder, get));
            if (Vocation >= 0 && !Loadout.Legal(Classes.Get(Class), Hero.Level)) Loadout = Loadout.Starter;
            Arena = new Loadout { A = get("la.a", 0), B = get("la.b", 1), C = get("la.c", 2), Passive = get("la.p", -1) }.Arm(get("la.g", Guns.Warden), get("la.s", Guns.Sidewinder));
            if (Vocation >= 0 && !Arena.Legal(Classes.Get(Class), NetConfig.DuelLevel)) Arena = Loadout.Starter;
            for (int i = 0; i < 7; i++) Ranks[i] = Clamp(get("rank." + i, 0), 0, Classes.MaxRank);
            Talent1 = Hero.Level >= Classes.TalentLevel ? Clamp(get("tal.1", 0), 0, 2) : 0;
            Talent2 = Hero.Level >= Classes.Talent2Level ? Clamp(get("tal.2", 0), 0, 2) : 0;
            Focus = Hero.Level >= Classes.FocusLevel ? Clamp(get("tal.3", 0), 0, 2) : 0;
            for (int i = 0, n = Math.Min(MaxItems, get("bag.n", 0)); i < n; i++) { Item it; if (Item.TryUnpack(get("bag." + i, -1), out it)) Bag.Add(it); }
            for (int s = 0; s < Items.Slots; s++)
            {
                int w = get("eq." + s, 0);
                if (w > 0 && w <= Bag.Count && (int)Bag[w - 1].Info.Slot == s && Items.Fits(Bag[w - 1].Info, Class, Progress.MaxLevel)) Worn[s] = w;
            }
            foreach (Cosmetic c in Cosmetics.All) if (get("cos." + c.Id, 0) == 1) Owned.Add(c.Id);
            for (int i = 0; i < Looks; i++) { int w = get("cw." + i, -1); Cosmetic c = Cosmetics.Get(w); if (c != null && (int)c.Kind == i && OwnsLook(w)) Wears[i] = w; }
            for (int i = 0; i < Stats.Length; i++) Stats[i] = Math.Max(0, get("st." + i, 0));
            Claimed = get("ach", 0); QuestDay = get("q.day", -1); LoginDay = get("q.login", -1); LoginStreak = Math.Max(0, get("q.streak", 0)); WinDay = get("q.win", -1); QuestClaimed = get("q.done", 0);
            for (int i = 0; i < Quest.Count; i++) QuestStart[i] = get("q." + i, 0);
            // The list of quests has changed with the guns: today's quests start counting now.
            if (get("rt.v", 0) < 4 && QuestDay >= 0) for (int i = 0; i < Quest.Count; i++) QuestStart[i] = Stats[(int)Quest.Get(i, QuestDay).Stat];
            CountGuns();
            IntroSeen = get("intro", 0);
            if (Vocation >= 0) StarterGear();
        }

        // A gun of the mission loadout must be owned.
        int Hand(string key, int start, Func<string, int, int> get) { int id = get(key, start); return OwnsGun(id) && Guns.All[id].Side == Guns.All[start].Side ? id : start; }

        void LoadStars(Func<string, int, int> get)
        {
            Array.Clear(Stars, 0, Stars.Length);
            if (get("rt.map", 0) != 0) { for (int n = 0; n < Stars.Length; n++) Stars[n] = get("rt.star." + n, 0) & 7; return; }
            // First version: twelve missions in a row, four chapters of three. Every old win is one star on one mission:
            // the first of the chapter, the one before the boss (so the boss stays open), and the boss.
            for (int i = 0; i < Math.Min(12, MissionsDone); i++) Stars[i / 3 * 6 + (i % 3 == 0 ? 0 : i % 3 == 1 ? 3 : 5)] = 1;
        }

        // Older saves had three weapons, three armours and five outfits per class. Nothing is lost and nothing is given twice:
        // the old entries stay in the save, and "rt.v" says that they were already converted.
        void MigrateGear(Func<string, int, int> get)
        {
            for (int c = 0; c < 4; c++)
                for (int i = 1; i < 5; i++) if ((get("c" + c + ".own2", 0) & (1 << i)) != 0) Owned.Add(i);
            Array.Clear(Stats, 0, Stats.Length);        // loading the same old save again must not count its wins again
            Stats[(int)Stat.Stars] = StarCount;
            Stats[(int)Stat.Duels] = PvpWins;
            Stats[(int)Stat.Bosses] = TrophyCount;
            for (int n = 0; n < Stars.Length; n++) if (Stars[n] != 0) Stats[(int)Stat.Missions]++;
            if (Vocation >= 0) ConvertGear(get);
        }

        void ConvertGear(Func<string, int, int> get)
        {
            string k = "c" + Vocation + ".";
            for (int row = 0; row < 2; row++)
            {
                ItemSlot slot = row == 0 ? ItemSlot.Weapon : ItemSlot.Armor;
                int own = get(k + "own" + row, 0) | 1, worn = get(k + "worn" + row, 0);
                for (int i = 0; i < 3; i++)
                {
                    if ((own & (1 << i)) == 0) continue;
                    Bag.Add(new Item(Items.IdOf(slot, i, Class), 0));
                    if (i == worn || i == 0) Worn[(int)slot] = Bag.Count;       // old gear had no level limit, so keep it on
                }
            }
            int look = get(k + "worn2", 0);
            if (OwnsLook(look)) Wears[0] = look;
        }

        // A player who had progress in several classes picks one hero; that class keeps its own gear.
        public bool ChooseFromOldSave(ClassId id, Func<string, int, int> get)
        {
            if (Vocation != -1 || (uint)id >= 4) return false;
            Vocation = (int)id;
            if (get("rt.v", 0) < 3) ConvertGear(get);
            StarterGear();
            return true;
        }

        public void Save(Action<string, int> set)
        {
            for (int n = 0; n < Stars.Length; n++) set("rt.star." + n, Stars[n]);
            set("rt.map", 1); set("rt.hero", Vocation); set("rt.skills", BuildMask);
            set("gold", Gold); set("missions", MissionsDone); set("trophies", Trophies); set("hunt", HuntBest);
            set("pvpw", PvpWins); set("pvpl", PvpLosses);
            for (int c = 0; c < 4; c++)
            {
                string k = "c" + c + ".";
                Progress p = Heroes[c];
                set(k + "level", p.Level); set(k + "xp", p.Xp);
                set(k + "ws", p.WeaponSkill); set(k + "wt", p.WeaponTries);
                set(k + "ms", p.MagicSkill); set(k + "mt", p.MagicTries);
            }
            if (Vocation < 0) return;       // old gear is converted when a hero is chosen, so do not mark it as done yet
            set("rt.v", Version);
            set("iron", Iron); set("dust", Dust); set("threads", Threads);
            set("lo.a", Loadout.A); set("lo.b", Loadout.B); set("lo.c", Loadout.C); set("lo.p", Loadout.Passive);
            set("la.a", Arena.A); set("la.b", Arena.B); set("la.c", Arena.C); set("la.p", Arena.Passive);
            set("lo.g", Loadout.Gun); set("lo.s", Loadout.Side); set("la.g", Arena.Gun); set("la.s", Arena.Side);
            for (int i = 0; i < guns.Length; i++) set("gun." + i, guns[i]);
            for (int i = 0; i < League.Length; i++) { set("lg." + i, League[i]); set("lw." + i, LeagueWins[i]); set("ln." + i, LeagueGames[i]); }
            for (int i = 0; i < 7; i++) set("rank." + i, Ranks[i]);
            for (int i = 0; i < Looks; i++) set("cw." + i, Wears[i]);
            set("tal.1", Talent1); set("tal.2", Talent2); set("tal.3", Focus);
            set("bag.n", Bag.Count);
            for (int i = 0; i < Bag.Count; i++) set("bag." + i, Bag[i].Pack());
            for (int s = 0; s < Items.Slots; s++) set("eq." + s, Worn[s]);
            foreach (Cosmetic c in Cosmetics.All) set("cos." + c.Id, Owned.Contains(c.Id) ? 1 : 0);
            for (int i = 0; i < Stats.Length; i++) set("st." + i, Stats[i]);
            set("ach", Claimed); set("q.day", QuestDay); set("q.login", LoginDay); set("q.streak", LoginStreak); set("q.win", WinDay); set("q.done", QuestClaimed);
            for (int i = 0; i < Quest.Count; i++) set("q." + i, QuestStart[i]);
            set("intro", IntroSeen);
        }

        static int Clamp(int v, int low, int high) { return Math.Max(low, Math.Min(high, v)); }
    }
}
