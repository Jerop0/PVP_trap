// EDIT THIS FILE to change the season, its trials, the ranking rules and the season pass.
using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    public static class Season
    {
        public const int Days = 28, Weeks = 4, TrialsPerWeek = 3;
        public static readonly string[] WeekNames = { "The Awakening", "The Burning", "The Frozen War", "The Final Invasion" };

        // Three per week. Everybody plays them with the same level 10 hero of their own class, on the server.
        public static readonly Mission[] Trials = Build();
        public static readonly Mission Defense = Make("Daily Defense", Objective.Protect, Region.Capital, 0, 10, 110, 0, "Hold one street of the capital today.", Monsters.Crystal,
            new Wave(Monsters.Rattler, Monsters.Rattler), new Wave(Monsters.BoneArcher, Monsters.Rattler), new Wave(Monsters.HollowKnight));

        static Mission Make(string name, Objective o, Region region, int variant, int level, float limit, int count, string story, ClassInfo ally, params Wave[] waves)
        {
            int units = 0;
            foreach (Wave w in waves) units = Math.Max(units, w.Units.Length);
            ClassInfo last = waves[waves.Length - 1].Units[0];
            float group = units >= 3 ? 0.55f : units == 2 ? 0.7f : 0.9f;
            return new Mission
            {
                Name = name, Story = story, Objective = o, Arena = Arenas.Of(region, variant), Waves = waves, Enemy = last, Level = level, Limit = limit, Count = count, Ally = ally,
                BotSkill = 0.55f, Power = new Power(last.Boss ? 0.6f : 0.75f, 0.8f * group), Boss = last.Boss ? Array.IndexOf(Monsters.Bosses, last) : -1,
                Second = new Goal(GoalKind.HealthAbove, 0.5f), Third = o == Objective.Protect ? new Goal(GoalKind.AllyAbove, 0.6f) : new Goal(GoalKind.TakenBelow, 0.8f)
            };
        }

        static Mission[] Build()
        {
            ClassInfo walker = Monsters.Bonewalker, stalker = Monsters.Stalker, rat = Monsters.Rattler, hound = Monsters.CinderHound;
            return new[]
            {
                Make("Graves Open", Objective.Eliminate, Region.Crypt, 0, 10, 60, 0, "The first graves break open.", null, new Wave(rat, rat), new Wave(walker), new Wave(stalker, rat)),
                Make("Ward the Dead", Objective.Capture, Region.Crypt, 1, 10, 80, 3, "Light the wards before the dead reach the road.", null, new Wave(rat, rat), new Wave(Monsters.BoneMage)),
                Make("Gravelord Returns", Objective.Boss, Region.Crypt, 0, 10, 80, 0, "The hammer falls again.", null, new Wave(Monsters.Bosses[0])),
                Make("Burning Market", Objective.Eliminate, Region.Ember, 1, 10, 70, 0, "Fire walks through the market.", null, new Wave(hound, rat), new Wave(Monsters.AshAcolyte, hound), new Wave(Monsters.ForgeGuard)),
                Make("Hold the Forge", Objective.Protect, Region.Ember, 0, 10, 90, 0, "Without the forge there are no swords.", Monsters.Crystal, new Wave(hound, rat), new Wave(Monsters.ForgeGuard), new Wave(Monsters.FlameWarden)),
                Make("Rain of Ash", Objective.Boss, Region.Ember, 1, 10, 90, 0, "The sorcerer rebuilt his circle.", null, new Wave(Monsters.Bosses[1])),
                Make("Breaking Ice", Objective.Portals, Region.Frost, 0, 10, 80, 3, "The lake opens in three places.", null, new Wave(rat, rat), new Wave(Monsters.FrostSinger)),
                Make("Mirror Hunt", Objective.Elite, Region.Frost, 1, 10, 80, 0, "Only one of them is real.", null, new Wave(rat, rat), new Wave(Monsters.MirrorMage)),
                Make("The Ice Hunter", Objective.Boss, Region.Frost, 0, 10, 90, 0, "It learned from the last hunt.", null, new Wave(Monsters.Bosses[2])),
                Make("Streets of the Capital", Objective.Eliminate, Region.Capital, 0, 10, 90, 0, "They are inside the walls.", null, new Wave(Monsters.HollowKnight), new Wave(Monsters.VoidCaller, rat), new Wave(Monsters.IceWarden, hound)),
                Make("Four Portals", Objective.Portals, Region.Capital, 0, 10, 100, 4, "Close them all.", null, new Wave(rat, rat), new Wave(Monsters.HollowKnight)),
                Make("The Rotten Crown", Objective.Boss, Region.Rot, 1, 10, 100, 0, "The king marches with the invasion.", null, new Wave(Monsters.Bosses[3])),
            };
        }

        // 1..4 while the season runs.
        public static int Week(DateTime start, DateTime now) { return Math.Max(1, Math.Min(Weeks, 1 + (int)Math.Floor((now - start).TotalDays / 7))); }
        public static bool TrialOpen(int trial, int week) { return trial >= 0 && trial < Trials.Length && trial / TrialsPerWeek < week; }

        // Season experience for one verified run. Losing still gives a little.
        public static int PassXp(bool won, bool boss) { return won ? (boss ? 160 : 110) : 35; }
        // Battles found by the server. Against bots only there is half as much.
        public static int BattleXp(bool won, bool people) { return (won ? 110 : 35) / (people ? 1 : 2); }
        public const int PassTier = 250, PassTiers = 30;
    }

    public enum PassKind { Gold, Dust, Iron, Runes, Cosmetic, Threads }

    public struct PassReward
    {
        public PassKind Kind;
        public int Amount;          // or the cosmetic number
        public PassReward(PassKind k, int amount) { Kind = k; Amount = amount; }
        public string Text { get { return Kind == PassKind.Cosmetic ? Cosmetics.Get(Amount).Name : Amount + " " + Kind.ToString().ToLowerInvariant(); } }

        // tier 1..30
        public static PassReward Get(int tier, bool premium)
        {
            if (premium)
            {
                if (tier == 1) return new PassReward(PassKind.Cosmetic, 43);
                if (tier == 15) return new PassReward(PassKind.Cosmetic, 33);
                if (tier == 30) return new PassReward(PassKind.Cosmetic, 6);
                return tier % 5 == 0 ? new PassReward(PassKind.Runes, 40) : tier % 2 == 0 ? new PassReward(PassKind.Threads, 3) : new PassReward(PassKind.Gold, 150 + 10 * tier);
            }
            if (tier == 30) return new PassReward(PassKind.Cosmetic, 41);
            return tier % 10 == 0 ? new PassReward(PassKind.Runes, 30) : tier % 3 == 0 ? new PassReward(PassKind.Dust, 2 + tier / 6) : tier % 3 == 1 ? new PassReward(PassKind.Gold, 60 + 5 * tier) : new PassReward(PassKind.Iron, 4 + tier / 3);
        }
    }

    // All ranking formulas in one place. The server uses them; the phone only shows the results.
    public static class Scoring
    {
        public const int MaxMissions = 12000, HuntCap = 10;

        // One season trial: 600 for winning, 150 for each extra star, up to 100 for speed. At most 1000.
        public static int Trial(int stars, float seconds, float target)
        {
            if ((stars & 1) == 0) return 0;
            float cut = target * 2, fast = Math.Max(0, Math.Min(1, (cut - seconds) / (cut - target)));
            return 600 + ((stars & 2) != 0 ? 150 : 0) + ((stars & 4) != 0 ? 150 : 0) + (int)Math.Round(100 * fast);
        }

        // 45% trials, 40% battles (the best ladder counts), 15% boss hunt. At most 10000. rating 0 = placement matches not finished.
        public static int Overall(int missionPoints, int rating, int[] weeklyHunts)
        {
            double m = Math.Min(1, missionPoints / (double)MaxMissions);
            double p = rating <= 0 ? 0 : Math.Max(0, Math.Min(1, (rating - 800) / 1200.0));
            double h = 0;
            for (int i = 0; i < Season.Weeks && weeklyHunts != null && i < weeklyHunts.Length; i++) h += Math.Min(HuntCap, Math.Max(0, weeklyHunts[i])) / (double)HuntCap;
            h /= Season.Weeks;
            return (int)Math.Round(10000 * (0.45 * m + 0.40 * p + 0.15 * h), MidpointRounding.AwayFromZero);
        }

        public const int StartRating = 1000, K = 32, Placements = 5;

        // score: 1 win, 0.5 draw, 0 loss. Returns the change for player A; player B gets the opposite.
        public static int Elo(int a, int b, double score)
        {
            double expected = 1 / (1 + Math.Pow(10, (b - a) / 400.0));
            return (int)Math.Round(K * (score - expected), MidpointRounding.AwayFromZero);
        }

        // Showdown: compared with every other real player, then the average. places: 1 = last one standing.
        public static int Group(IList<int> ratings, IList<int> places, int me)
        {
            if (ratings.Count < 2) return 0;
            double sum = 0;
            for (int i = 0; i < ratings.Count; i++)
                if (i != me) sum += (places[me] < places[i] ? 1 : places[me] == places[i] ? 0.5 : 0) - 1 / (1 + Math.Pow(10, (ratings[i] - ratings[me]) / 400.0));
            return (int)Math.Round(K * sum / (ratings.Count - 1), MidpointRounding.AwayFromZero);
        }

        // A new season starts halfway between the old rating and 1000.
        public static int SoftReset(int rating) { return StartRating + (int)Math.Round((rating - StartRating) * 0.5, MidpointRounding.AwayFromZero); }

        public static readonly string[] Divisions = { "Bronze", "Silver", "Gold", "Platinum", "Diamond", "Master", "Grandmaster", "Legend" };
        public static readonly uint[] DivisionColor = { 0xB08050, 0xC8D4E4, 0xF5C66A, 0x70E0D0, 0x70B0FF, 0xB678FF, 0xFF7A70, 0xFFE9A0 };
        public static int Division(int rating) { return rating < 1000 ? 0 : Math.Min(7, 1 + (rating - 1000) / 200); }
        public static int NextDivision(int rating) { int d = Division(rating); return d >= 7 ? 0 : 1000 + d * 200; }

        // Rune reward at the end of a season.
        public static int SeasonRunes(int division) { return 20 + 20 * division; }
    }
}
