using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    // Saved numbers: only add at the end.
    public enum Stat { Matches, Wins, Kills, Deaths, Assists, Headshots, KnifeKills, NadeKills, SniperKills, PistolKills, Damage, Captures, Bombs, BestStreak, Drills, Bought }

    // What one match (or one training drill) brought.
    public class Tally
    {
        public int Kills, Deaths, Assists, Headshots, Knife, Nade, Sniper, Pistol, Damage, Captures, Bombs, Streak, Points;
        public float Seconds;
        public static Tally Of(Soldier s, float seconds) { return new Tally { Kills = s.Kills, Deaths = s.Deaths, Assists = s.Assists, Headshots = s.HeadKills, Knife = s.KnifeKills, Nade = s.NadeKills, Sniper = s.SniperKills, Pistol = s.PistolKills, Damage = (int)s.Dealt, Captures = s.Captures, Bombs = s.Plants + s.Defuses, Streak = s.BestStreak, Points = s.Points, Seconds = seconds }; }
    }

    public class Reward { public int Gold, Xp, LevelBefore, LevelAfter; public bool DoubleXp, DoubleGold, FirstWin; public readonly List<string> News = new List<string>(); }

    // EDIT the two lists below to change the tasks. Order is saved: only add at the end.
    public class Goal
    {
        public Stat Stat;
        public int Amount, Gold, Xp, Item = -1;         // Item: a cosmetic
        public string Text, Icon;
        public Goal(string text, string icon, Stat stat, int amount, int gold, int xp = 0, int item = -1) { Text = text; Icon = icon; Stat = stat; Amount = amount; Gold = gold; Xp = xp; Item = item; }

        public static readonly Goal[] Daily =
        {
            new Goal("Kill 10 players", "skull", Stat.Kills, 10, 120, 80), new Goal("Win 1 match", "trophy", Stat.Wins, 1, 120, 80), new Goal("Play 3 matches", "swords", Stat.Matches, 3, 100, 100), new Goal("5 headshots", "headshot", Stat.Headshots, 5, 140, 80), new Goal("2 knife kills", "knife", Stat.KnifeKills, 2, 160, 80),
            new Goal("Help with 8 kills", "team", Stat.Assists, 8, 100, 80), new Goal("Deal 1500 damage", "damage", Stat.Damage, 1500, 110, 80), new Goal("3 pistol kills", "pistol", Stat.PistolKills, 3, 140, 80), new Goal("2 grenade kills", "grenade", Stat.NadeKills, 2, 150, 80), new Goal("4 sniper kills", "sniper", Stat.SniperKills, 4, 140, 80), new Goal("Finish 2 training drills", "target", Stat.Drills, 2, 80, 60), new Goal("Capture 3 places", "flag", Stat.Captures, 3, 120, 80),
        };
        public static readonly Goal[] Weekly =
        {
            new Goal("Kill 100 players", "skull", Stat.Kills, 100, 800, 500), new Goal("Win 10 matches", "trophy", Stat.Wins, 10, 900, 500), new Goal("40 headshots", "headshot", Stat.Headshots, 40, 800, 500), new Goal("Play 25 matches", "swords", Stat.Matches, 25, 700, 500), new Goal("12 knife kills", "knife", Stat.KnifeKills, 12, 900, 500), new Goal("Deal 15000 damage", "damage", Stat.Damage, 15000, 800, 500), new Goal("Plant or defuse 6 bombs", "bomb", Stat.Bombs, 6, 900, 500),
        };
        public static readonly Goal[] Career =
        {
            new Goal("First kill", "skull", Stat.Kills, 1, 100), new Goal("50 kills", "skull", Stat.Kills, 50, 400), new Goal("500 kills", "skull", Stat.Kills, 500, 2000, 0, 154), new Goal("5000 kills", "skull", Stat.Kills, 5000, 10000),
            new Goal("250 headshots", "headshot", Stat.Headshots, 250, 1500, 0, 151), new Goal("50 knife kills", "knife", Stat.KnifeKills, 50, 1500, 0, 152), new Goal("50 grenade kills", "grenade", Stat.NadeKills, 50, 1500, 0, 153), new Goal("100 sniper kills", "sniper", Stat.SniperKills, 100, 1500),
            new Goal("Win 10 matches", "trophy", Stat.Wins, 10, 600), new Goal("Win 100 matches", "trophy", Stat.Wins, 100, 4000, 0, 155), new Goal("10 kills in one life", "crown", Stat.BestStreak, 10, 1500, 0, 156), new Goal("Own 12 weapons", "rifle", Stat.Bought, 12, 1000), new Goal("Finish 20 training drills", "target", Stat.Drills, 20, 600),
        };
    }

    // Everything the player owns. No Unity here, so it can be tested and checked by the server.
    public class Profile
    {
        public const int Version = 5, MaxLevel = 60;
        public int Gold = 500, Level = 1, Xp;
        public int Man = Men.Starter, Title = 150, Dance = 140;
        public readonly int[] Arms = (int[])Weapons.Starter.Clone();
        public readonly HashSet<int> Owned = new HashSet<int>();        // cosmetics
        readonly bool[] men = new bool[40], weapons = new bool[80];
        public readonly int[] Outfits = new int[40], Skins = new int[80];      // per soldier, per weapon
        public readonly int[] Stats = new int[Enum.GetValues(typeof(Stat)).Length];
        public int XpBoost, GoldBoost;                                  // matches that still count double
        public readonly int[] Best = new int[8];                        // training drills
        // tasks
        public int Day, Week, LoginDay, LoginStreak, WinDay, DailyDone, WeeklyDone, CareerDone;
        public readonly int[] DayStart = new int[3], WeekStart = new int[3];
        public bool Started;                                            // a name was chosen

        public Profile()
        {
            foreach (Man m in Men.All) if (m.Price == 0) men[m.Id] = true;
            foreach (Weapon w in Weapons.All) if (w.Price == 0) weapons[w.Id] = true;
            foreach (Cosmetic c in Cosmetics.All) if (c.Free) Owned.Add(c.Id);
            for (int i = 0; i < Outfits.Length; i++) Outfits[i] = 100;
            for (int i = 0; i < Skins.Length; i++) Skins[i] = 120;
        }

        public int XpForNext { get { return 200 + 90 * Level; } }
        public bool OwnsMan(int id) { return id >= 0 && id < men.Length && men[id]; }
        public bool OwnsWeapon(int id) { return id >= 0 && id < weapons.Length && weapons[id]; }
        public int WeaponCount { get { int n = 0; foreach (Weapon w in Weapons.All) if (weapons[w.Id]) n++; return n; } }

        public PlayerInfo Info(string name)
        {
            return new PlayerInfo { Name = name, Man = Man, Outfit = Outfits[Man], Title = Title, Dance = Dance, Level = Level, Arms = (int[])Arms.Clone(), Skins = new[] { Skins[Arms[0]], Skins[Arms[1]], Skins[Arms[2]] } };
        }

        // ---------------- buying and wearing ----------------

        public string WhyNot(int gold, int level) { return Level < level ? "Level " + level + " needed" : Gold < gold ? "Not enough gold" : ""; }

        public bool BuyMan(int id) { Man m = Men.Get(id); if (m == null || men[id] || WhyNot(m.Price, m.Level) != "") return false; Gold -= m.Price; men[id] = true; return true; }
        public bool UseMan(int id) { if (!OwnsMan(id)) return false; Man = id; return true; }
        public bool BuyWeapon(int id) { Weapon w = Weapons.Get(id); if (w == null || weapons[id] || WhyNot(w.Price, w.Level) != "") return false; Gold -= w.Price; weapons[id] = true; Stats[(int)Stat.Bought] = WeaponCount; return true; }
        public bool Take(int id) { Weapon w = Weapons.Get(id); if (w == null || !weapons[id]) return false; Arms[w.Slot] = id; return true; }
        public bool Buy(int cosmetic) { Cosmetic c = Cosmetics.Get(cosmetic); if (c == null || c.Gold <= 0 || Owned.Contains(cosmetic) || Gold < c.Gold) return false; Gold -= c.Gold; Owned.Add(cosmetic); return true; }
        public bool WearOutfit(int man, int id) { Cosmetic c = Cosmetics.Get(id); if (c == null || c.Kind != CosmeticKind.Outfit || !Owned.Contains(id)) return false; Outfits[man] = id; return true; }
        public bool Paint(int weapon, int id) { Cosmetic c = Cosmetics.Get(id); if (c == null || c.Kind != CosmeticKind.Skin || !Owned.Contains(id)) return false; Skins[weapon] = id; return true; }
        public bool Wear(int id)
        {
            Cosmetic c = Cosmetics.Get(id);
            if (c == null || !Owned.Contains(id)) return false;
            if (c.Kind == CosmeticKind.Title) Title = id; else if (c.Kind == CosmeticKind.Dance) Dance = id; else return false;
            return true;
        }
        // Boosts for gold. Real money never buys strength or progress.
        public const int BoostPrice = 250, BoostMatches = 3;
        public bool BuyBoost(bool xp) { if (Gold < BoostPrice) return false; Gold -= BoostPrice; if (xp) XpBoost += BoostMatches; else GoldBoost += BoostMatches; return true; }

        // ---------------- after a match ----------------

        // score: 1 won, 0.5 draw, 0 lost.
        public Reward Finish(ModeDef mode, double score, Tally t, bool left, int today)
        {
            var r = new Reward { LevelBefore = Level };
            Count(t);
            Stats[(int)Stat.Matches]++;
            bool won = score > 0.9 && !left;
            if (won) Stats[(int)Stat.Wins]++;
            if (!left)
            {
                float length = Num.Clamp(t.Seconds / 300, 0.2f, 1.5f);
                r.Gold = (int)((won ? 90 : 55) * length) + t.Kills * 4 + t.Headshots * 2 + t.Bombs * 10 + t.Captures * 5;
                r.Xp = (int)((won ? 120 : 75) * length) + t.Kills * 9 + t.Assists * 4 + t.Points / 25;
                if (won && WinDay != today) { WinDay = today; r.FirstWin = true; r.Gold += 100; }
                if (XpBoost > 0) { XpBoost--; r.Xp *= 2; r.DoubleXp = true; }
                if (GoldBoost > 0) { GoldBoost--; r.Gold *= 2; r.DoubleGold = true; }
            }
            Pay(r);
            return r;
        }

        void Count(Tally t)
        {
            Action<Stat, int> add = (s, n) => Stats[(int)s] += Math.Max(0, n);
            add(Stat.Kills, t.Kills); add(Stat.Deaths, t.Deaths); add(Stat.Assists, t.Assists); add(Stat.Headshots, t.Headshots); add(Stat.KnifeKills, t.Knife); add(Stat.NadeKills, t.Nade); add(Stat.SniperKills, t.Sniper); add(Stat.PistolKills, t.Pistol); add(Stat.Damage, t.Damage); add(Stat.Captures, t.Captures); add(Stat.Bombs, t.Bombs);
            Stats[(int)Stat.BestStreak] = Math.Max(Stats[(int)Stat.BestStreak], t.Streak);
        }

        public void Pay(Reward r)
        {
            r.LevelBefore = Level;
            Gold += r.Gold;
            if (Level < MaxLevel) Xp += r.Xp;
            while (Level < MaxLevel && Xp >= XpForNext) { Xp -= XpForNext; Level++; Gold += 50 + 10 * Level; foreach (Weapon w in Weapons.All) if (w.Level == Level) r.News.Add(w.Name); foreach (Man m in Men.All) if (m.Level == Level) r.News.Add(m.Name); }
            r.LevelAfter = Level;
        }

        // A finished drill. Better results pay once a day only a little, so nobody has to farm.
        public Reward FinishDrill(int drill, int points)
        {
            var r = new Reward();
            Stats[(int)Stat.Drills]++;
            bool best = points > Best[drill];
            r.Gold = best ? 40 : 10; r.Xp = best ? 50 : 20;
            if (best) Best[drill] = points;
            Pay(r);
            return r;
        }

        // ---------------- tasks ----------------

        public static int[] Picked(int number, int count, int length)
        {
            var r = new int[count];
            for (int i = 0; i < count; i++) { int n = (int)(Num.Mix((uint)number, (uint)(i * 77 + 5)) % (uint)length); while (Array.IndexOf(r, n, 0, i) >= 0) n = (n + 1) % length; r[i] = n; }
            return r;
        }
        public Goal DailyGoal(int i) { return Goal.Daily[Picked(Day, 3, Goal.Daily.Length)[i]]; }
        public Goal WeeklyGoal(int i) { return Goal.Weekly[Picked(Week + 5000, 3, Goal.Weekly.Length)[i]]; }

        public void NewDay(int today)
        {
            if (today != Day) { Day = today; DailyDone = 0; for (int i = 0; i < 3; i++) DayStart[i] = Stats[(int)DailyGoal(i).Stat]; }
            int week = (today + 3) / 7;
            if (week != Week) { Week = week; WeeklyDone = 0; for (int i = 0; i < 3; i++) WeekStart[i] = Stats[(int)WeeklyGoal(i).Stat]; }
        }
        // list: 0 daily, 1 weekly, 2 career
        public Goal GoalOf(int list, int i) { return list == 0 ? DailyGoal(i) : list == 1 ? WeeklyGoal(i) : Goal.Career[i]; }
        public int Progress(int list, int i) { Goal g = GoalOf(list, i); return Math.Min(g.Amount, Stats[(int)g.Stat] - (list == 0 ? DayStart[i] : list == 1 ? WeekStart[i] : 0)); }
        public bool Claimed(int list, int i) { return ((list == 0 ? DailyDone : list == 1 ? WeeklyDone : CareerDone) & 1 << i) != 0; }
        public bool Ready(int list, int i) { return !Claimed(list, i) && Progress(list, i) >= GoalOf(list, i).Amount; }
        public Reward Claim(int list, int i)
        {
            if (!Ready(list, i)) return null;
            if (list == 0) DailyDone |= 1 << i; else if (list == 1) WeeklyDone |= 1 << i; else CareerDone |= 1 << i;
            Goal g = GoalOf(list, i);
            var r = new Reward { Gold = g.Gold, Xp = g.Xp };
            if (g.Item >= 0) { Owned.Add(g.Item); r.News.Add(Cosmetics.Get(g.Item).Name); if (g.Item == 155) Owned.Add(131); }
            Pay(r);
            return r;
        }
        public int ReadyCount { get { int n = CanLogin(Day) ? 1 : 0; for (int i = 0; i < 3; i++) { if (Ready(0, i)) n++; if (Ready(1, i)) n++; } for (int i = 0; i < Goal.Career.Length; i++) if (Ready(2, i)) n++; return n; } }

        public static readonly int[] LoginGold = { 50, 75, 100, 125, 150, 200, 400 };
        public bool CanLogin(int today) { return LoginDay != today; }
        public int LoginStep(int today) { return LoginDay == today - 1 ? LoginStreak % 7 : LoginDay == today ? (LoginStreak + 6) % 7 : 0; }
        public Reward Login(int today)
        {
            if (!CanLogin(today)) return null;
            int step = LoginStep(today);
            LoginStreak = step + 1; LoginDay = today;
            var r = new Reward { Gold = LoginGold[step] };
            if (step == 3) XpBoost++; if (step == 6) { XpBoost++; GoldBoost++; }
            Pay(r);
            return r;
        }

        // ---------------- saving ----------------

        public void Save(Action<string, int> set)
        {
            set("rt.v", Version); set("gold", Gold); set("lvl", Level); set("xp", Xp); set("man", Man); set("title", Title); set("dance", Dance); set("started", Started ? 1 : 0);
            for (int i = 0; i < 4; i++) set("arm." + i, Arms[i]);
            foreach (Man m in Men.All) { set("m." + m.Id, men[m.Id] ? 1 : 0); set("mo." + m.Id, Outfits[m.Id]); }
            foreach (Weapon w in Weapons.All) { set("w." + w.Id, weapons[w.Id] ? 1 : 0); set("ws." + w.Id, Skins[w.Id]); }
            foreach (Cosmetic c in Cosmetics.All) if (!c.Free) set("cos." + c.Id, Owned.Contains(c.Id) ? 1 : 0);
            for (int i = 0; i < Stats.Length; i++) set("s." + i, Stats[i]);
            for (int i = 0; i < Best.Length; i++) set("best." + i, Best[i]);
            set("bx", XpBoost); set("bg", GoldBoost); set("day", Day); set("week", Week); set("login", LoginDay); set("streak", LoginStreak); set("win", WinDay); set("dd", DailyDone); set("wd", WeeklyDone); set("cd", CareerDone);
            for (int i = 0; i < 3; i++) { set("ds." + i, DayStart[i]); set("wk." + i, WeekStart[i]); }
        }

        public void Load(Func<string, int, int> get)
        {
            if (get("rt.v", 0) < Version) { FromOld(get); return; }
            Gold = Math.Max(0, get("gold", Gold)); Level = Clamp(get("lvl", 1), 1, MaxLevel); Xp = Math.Max(0, get("xp", 0)); Started = get("started", 0) == 1;
            foreach (Man m in Men.All) { men[m.Id] = m.Price == 0 || get("m." + m.Id, 0) == 1; Outfits[m.Id] = Cosmetics.Fix(get("mo." + m.Id, 100), CosmeticKind.Outfit); }
            foreach (Weapon w in Weapons.All) { weapons[w.Id] = w.Price == 0 || get("w." + w.Id, 0) == 1; Skins[w.Id] = Cosmetics.Fix(get("ws." + w.Id, 120), CosmeticKind.Skin); }
            Owned.Clear();
            foreach (Cosmetic c in Cosmetics.All) if (c.Free || get("cos." + c.Id, 0) == 1) Owned.Add(c.Id);
            int who = get("man", Man); Man = OwnsMan(who) ? who : Men.Starter; Title = Cosmetics.Fix(get("title", Title), CosmeticKind.Title); Dance = Cosmetics.Fix(get("dance", Dance), CosmeticKind.Dance);
            for (int i = 0; i < 4; i++) { int a = get("arm." + i, Arms[i]); Arms[i] = Weapons.Fits(a, i) && OwnsWeapon(a) ? a : Weapons.Starter[i]; }
            for (int i = 0; i < Stats.Length; i++) Stats[i] = Math.Max(0, get("s." + i, 0));
            for (int i = 0; i < Best.Length; i++) Best[i] = Math.Max(0, get("best." + i, 0));
            XpBoost = Math.Max(0, get("bx", 0)); GoldBoost = Math.Max(0, get("bg", 0)); Day = get("day", 0); Week = get("week", 0); LoginDay = get("login", 0); LoginStreak = get("streak", 0); WinDay = get("win", 0); DailyDone = get("dd", 0); WeeklyDone = get("wd", 0); CareerDone = get("cd", 0);
            for (int i = 0; i < 3; i++) { DayStart[i] = get("ds." + i, 0); WeekStart[i] = get("wk." + i, 0); }
        }

        // The game was a fantasy game before. What was earned there becomes level and gold, and the old hero's successor is already waiting.
        void FromOld(Func<string, int, int> get)
        {
            int hero = get("rt.hero", -1);
            if (hero < 0 && get("gold", -1) < 0) return;
            Gold = Clamp(get("gold", 0), 0, 1000000) + 500 + 8 * Clamp(get("iron", 0), 0, 10000) + 25 * Clamp(get("dust", 0), 0, 10000) + 40 * Clamp(get("threads", 0), 0, 10000);
            int level = 1; for (int i = 0; i < 4; i++) level = Math.Max(level, get("c" + i + ".level", 1));
            Level = Clamp(1 + level / 4, 1, 25);
            for (int i = 0; i < 200; i++) if (i < 100 && get("cos." + i, 0) == 1) Gold += 100;
            if (hero >= 0 && hero < 4) { men[hero] = true; Man = hero; }
        }

        static int Clamp(int v, int low, int high) { return Math.Max(low, Math.Min(high, v)); }
    }
}
