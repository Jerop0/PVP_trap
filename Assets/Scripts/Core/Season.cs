// EDIT THIS FILE to change the season, the ranking rules and the season pass.
using System;
using System.Collections.Generic;

namespace RuneTrap.Core
{
    public static class Season
    {
        public const int Days = 28, Weeks = 4;
        public static readonly string[] WeekNames = { "Mobilisation", "Front Line", "Counterattack", "Last Stand" };
        // 1..4 while the season runs.
        public static int Week(DateTime start, DateTime now) { return Math.Max(1, Math.Min(Weeks, 1 + (int)Math.Floor((now - start).TotalDays / 7))); }
        // Season experience for one online match. Losing still gives something, kills a little more.
        public static int MatchXp(bool won, int kills) { return (won ? 110 : 50) + Math.Min(60, kills * 3); }
        public const int PassTier = 250, PassTiers = 30;
    }

    public enum PassKind { Gold, Runes, Cosmetic, Xp, Coins }        // Xp and Coins: matches with double experience or gold

    public struct PassReward
    {
        public PassKind Kind;
        public int Amount;          // or the cosmetic number
        public PassReward(PassKind k, int amount) { Kind = k; Amount = amount; }
        public string Text { get { return Kind == PassKind.Cosmetic ? (Cosmetics.Get(Amount) != null ? Cosmetics.Get(Amount).Name : "Item") : Kind == PassKind.Xp ? Amount + " x double XP" : Kind == PassKind.Coins ? Amount + " x double gold" : Amount + (Kind == PassKind.Gold ? " gold" : " runes"); } }

        // tier 1..30
        public static PassReward Get(int tier, bool premium)
        {
            if (premium)
            {
                if (tier == 1) return new PassReward(PassKind.Cosmetic, 127);
                if (tier == 15) return new PassReward(PassKind.Cosmetic, 109);
                if (tier == 30) return new PassReward(PassKind.Cosmetic, 129);
                return tier % 5 == 0 ? new PassReward(PassKind.Runes, 40) : tier % 2 == 0 ? new PassReward(PassKind.Coins, 2) : new PassReward(PassKind.Gold, 200 + 15 * tier);
            }
            if (tier == 30) return new PassReward(PassKind.Cosmetic, 125);
            return tier % 10 == 0 ? new PassReward(PassKind.Runes, 30) : tier % 3 == 0 ? new PassReward(PassKind.Xp, 2) : new PassReward(PassKind.Gold, 80 + 8 * tier);
        }
    }

    // All ranking formulas in one place. The server uses them; the phone only shows the results.
    public static class Scoring
    {
        public const int StartRating = 1000, K = 32, Placements = 5;

        // 70% the best rating, 30% kills of the season. At most 10000. rating 0 = placement matches not finished.
        public static int Overall(int rating, int kills)
        {
            double p = rating <= 0 ? 0 : Math.Max(0, Math.Min(1, (rating - 800) / 1200.0)), k = Math.Min(1, kills / 2000.0);
            return (int)Math.Round(10000 * (0.7 * p + 0.3 * k), MidpointRounding.AwayFromZero);
        }

        // score: 1 win, 0.5 draw, 0 loss. Returns the change for player A; player B gets the opposite.
        public static int Elo(int a, int b, double score)
        {
            double expected = 1 / (1 + Math.Pow(10, (b - a) / 400.0));
            return (int)Math.Round(K * (score - expected), MidpointRounding.AwayFromZero);
        }

        // Free for all: compared with every other player, then the average. places: 1 = most kills.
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
