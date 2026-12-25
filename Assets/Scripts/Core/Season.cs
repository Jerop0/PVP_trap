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

    // ---------------- rankings of the day, the week and the month ----------------

    public enum Period { Day, Week, Month }

    public class PeriodReward { public int From, To, Gold, Runes; }

    // EDIT here to change how many ranking points a match gives and what the best players get.
    public static class Ranks
    {
        // Points of one finished online match. Kills, headshots, help and places are already counted in "points" of the match.
        // Short matches and matches that were left give nothing for the result.
        public static int Points(int points, double score, float seconds, bool left, float factor)
        {
            if (left) return 0;
            int result = seconds < 45 ? 0 : score > 0.9 ? 50 : score > 0.4 ? 25 : 10;
            return (int)Math.Round((Math.Min(points, 6000) / 10 + result) * factor, MidpointRounding.AwayFromZero);
        }

        // Everything in UTC. A week starts on Monday.
        public static DateTime Start(Period p, DateTime now)
        {
            DateTime d = now.Date;
            return p == Period.Day ? d : p == Period.Week ? d.AddDays(-(((int)d.DayOfWeek + 6) % 7)) : new DateTime(d.Year, d.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        }
        public static DateTime End(Period p, DateTime now) { DateTime s = Start(p, now); return p == Period.Day ? s.AddDays(1) : p == Period.Week ? s.AddDays(7) : s.AddMonths(1); }

        public static readonly PeriodReward[][] Rewards =
        {
            new[] { new PeriodReward { From = 1, To = 1, Gold = 600 }, new PeriodReward { From = 2, To = 3, Gold = 400 }, new PeriodReward { From = 4, To = 10, Gold = 200 }, new PeriodReward { From = 11, To = 50, Gold = 80 } },
            new[] { new PeriodReward { From = 1, To = 1, Gold = 2500, Runes = 80 }, new PeriodReward { From = 2, To = 3, Gold = 1500, Runes = 50 }, new PeriodReward { From = 4, To = 10, Gold = 900, Runes = 25 }, new PeriodReward { From = 11, To = 100, Gold = 350 } },
            new[] { new PeriodReward { From = 1, To = 1, Gold = 8000, Runes = 300 }, new PeriodReward { From = 2, To = 3, Gold = 5000, Runes = 180 }, new PeriodReward { From = 4, To = 10, Gold = 3000, Runes = 100 }, new PeriodReward { From = 11, To = 100, Gold = 1200, Runes = 20 } },
        };
        public static PeriodReward Reward(Period p, int place) { foreach (PeriodReward r in Rewards[(int)p]) if (place >= r.From && place <= r.To) return r; return null; }
    }

    // EDIT here to change the events. Every day of the week has its own one, so there is always something to do. Times are UTC.
    public class EventDef
    {
        public string Key, Name, Text, Icon;
        public string[] Modes = { };            // empty = all modes
        public float Factor = 2;                // of the ranking points
        public bool Counts(string mode) { return Modes.Length == 0 || Array.IndexOf(Modes, mode) >= 0; }
    }

    public static class Events
    {
        // Sunday first, like DayOfWeek.
        public static readonly EventDef[] Week =
        {
            new EventDef { Key = "weekend", Name = "War Weekend", Text = "Double ranking points in every mode.", Icon = "star" },
            new EventDef { Key = "duel", Name = "Duel Monday", Text = "Double ranking points for 1v1.", Icon = "duel", Modes = new[] { "duel" } },
            new EventDef { Key = "team", Name = "Team Tuesday", Text = "Double ranking points for 5v5 Team Deathmatch.", Icon = "team", Modes = new[] { "team" } },
            new EventDef { Key = "control", Name = "Flag Wednesday", Text = "Double ranking points for Control and Domination.", Icon = "flag", Modes = new[] { "squad", "war" } },
            new EventDef { Key = "solo", Name = "Lone Wolf Thursday", Text = "Double ranking points for Free for All.", Icon = "crown", Modes = new[] { "showdown" } },
            new EventDef { Key = "bomb", Name = "Bomb Friday", Text = "Double ranking points for Bomb.", Icon = "bomb", Modes = new[] { "bomb" } },
            new EventDef { Key = "weekend", Name = "War Weekend", Text = "Double ranking points in every mode.", Icon = "star" },
        };
        public static EventDef On(DateTime now) { return Week[(int)now.DayOfWeek]; }
        public static DateTime Ends(DateTime now) { return now.Date.AddDays(now.DayOfWeek == DayOfWeek.Saturday ? 2 : 1); }
        public static float Factor(string mode, DateTime now) { EventDef e = On(now); return e.Counts(mode) ? e.Factor : 1; }
    }
}
