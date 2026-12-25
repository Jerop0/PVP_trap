using System.Text.Json;
using RuneTrap.Core;

namespace RuneTrap.Api;

public record SeasonInfo(int Id, string Name, DateTime StartsAt, DateTime EndsAt, long Target, long Contribution)
{
    public int Week(DateTime now) => Season.Week(StartsAt, now);
}

public record Entry(long Rank, Guid AccountId, string Name, int Vocation, int Score, float Tiebreak, int? PreviousRank);

public class Seasons(Db db, IConfiguration config, ILogger<Seasons> log)
{
    // One ranking per battle mode, then trials, boss hunt and all together.
    public static readonly string[] Ladders = Modes.All.Where(m => m.Ladder).Select(m => m.Key).ToArray(), Categories = [.. Ladders, "missions", "hunt", "overall"];

    static SeasonInfo Map(Npgsql.NpgsqlDataReader r) => new(r.GetInt32(0), r.GetString(1), r.GetDateTime(2), r.GetDateTime(3), r.GetInt64(4), r.GetInt64(5));
    const string Columns = "id, name, starts_at, ends_at, target, contribution";

    public async Task<SeasonInfo> Current() =>
        await db.One($"select {Columns} from seasons where state = 'active'", Map) ?? await Start(DateTime.UtcNow);

    // The goal is fixed when the season begins: 60% of last season's players doing about half of everything.
    async Task<SeasonInfo> Start(DateTime from) => await db.Tx(async q =>
    {
        await q.Exec("select pg_advisory_xact_lock(727275)");
        var open = await q.One($"select {Columns} from seasons where state = 'active'", Map);
        if (open != null) return open;
        long players = await q.Value("select count(distinct account_id) from invasion_contributions where season_id = (select max(id) from seasons)", 0L);
        long target = Math.Max(config.GetValue("SEASON_MIN_TARGET", 2000L), players * 60 / 100 * 1200);
        long number = await q.Value("select count(*) from seasons", 0L) + 1;
        var made = (await q.One($"insert into seasons(name, starts_at, ends_at, target) values ($1, $2, $3, $4) returning {Columns}", Map, $"The Fifth Bell {number}", from, from.AddDays(config.GetValue("SEASON_DAYS", Season.Days)), target))!;
        // Everybody who played keeps half of the distance to 1000.
        await q.Exec("""
            insert into pvp_ratings(season_id, account_id, mode, rating, peak)
            select $1, account_id, mode, 1000 + round((rating - 1000) * 0.5)::int, 1000 + round((rating - 1000) * 0.5)::int from pvp_ratings
            where season_id = (select max(id) from seasons where state = 'finished') on conflict do nothing
            """, made.Id);
        await q.Exec("insert into invasion_events(season_id, week, name) values ($1, 1, $2) on conflict do nothing", made.Id, Season.WeekNames[0]);
        log.LogInformation("Season {Season} started with target {Target}", made.Id, target);
        return made;
    });

    // Called every minute. Ends a season once, no matter how many servers call it.
    public async Task Tick(DateTime now)
    {
        SeasonInfo s = await Current();
        await db.Exec("insert into invasion_events(season_id, week, name) values ($1, $2, $3) on conflict do nothing", s.Id, (short)s.Week(now), Season.WeekNames[s.Week(now) - 1]);
        if (now < s.EndsAt.AddMinutes(10)) return;         // ten minutes for fights that already started
        await Finish(s.Id);
        await Start(now);
    }

    public Task<bool> Finish(int id) => db.Tx(async q =>
    {
        int changed = await q.Exec("update seasons set state = 'finished', outcome = case when contribution >= target then 'saved' else 'fallen' end where id = $1 and state = 'active'", id);
        if (changed == 0) return false;
        bool saved = await q.Value("select outcome from seasons where id = $1", "", id) == "saved";
        foreach (string category in Categories)
            await q.Exec("""
                insert into season_rewards(season_id, account_id, category, rank, score)
                select season_id, account_id, category, rank() over (order by score desc, tiebreak), score from leaderboard_entries where season_id = $1 and category = $2
                on conflict do nothing
                """, id, category);

        var players = await q.All("""
            select p.account_id, coalesce((select max(r.rating) from pvp_ratings r where r.season_id = $1 and r.account_id = p.account_id and r.wins + r.losses + r.draws >= $2), -1),
                   coalesce(o.rank, 0), exists(select 1 from invasion_contributions i where i.season_id = $1 and i.account_id = p.account_id)
            from season_progress p left join season_rewards o on o.season_id = $1 and o.account_id = p.account_id and o.category = 'overall' where p.season_id = $1
            """, r => (Id: r.GetGuid(0), Rating: r.GetInt32(1), Rank: r.GetInt32(2), Helped: r.GetBoolean(3)), id, Scoring.Placements);
        foreach (var p in players)
        {
            int runes = p.Rating >= 0 ? Scoring.SeasonRunes(Scoring.Division(p.Rating)) : 0;         // the best ladder counts
            if (p.Rank is > 0 and <= 100) runes += p.Rank == 1 ? 200 : p.Rank <= 10 ? 120 : 60;
            if (p.Helped) runes += saved ? 30 : 10;
            if (runes == 0) continue;
            var rewards = new List<PassReward> { new(PassKind.Runes, runes) };
            if (p.Helped && saved) rewards.Add(new PassReward(PassKind.Cosmetic, 74));
            await Rewards.Give(q, p.Id, $"season.{id}", rewards);
        }
        return true;
    });

    // Yesterday's places, for the little arrows in the list.
    public Task RememberRanks() => db.Exec("""
        update leaderboard_entries e set previous_rank = r.place from (
            select season_id, category, account_id, rank() over (partition by season_id, category order by score desc, tiebreak) place from leaderboard_entries
            where season_id = (select id from seasons where state = 'active')) r
        where e.season_id = r.season_id and e.category = r.category and e.account_id = r.account_id
        """);

    // ---------------- verified results only: these are called by the fight server, never by a phone ----------------

    public static Task Touch(Q q, int season, Guid account, int xp) => q.Exec("""
        insert into season_progress(season_id, account_id, pass_xp) values ($1, $2, $3)
        on conflict (season_id, account_id) do update set pass_xp = season_progress.pass_xp + excluded.pass_xp
        """, season, account, xp);

    public static async Task Contribute(Q q, int season, Guid account, string source, int points)
    {
        int n = await q.Exec("insert into invasion_contributions(season_id, account_id, source, points) values ($1, $2, $3, $4) on conflict do nothing", season, account, source, points);
        if (n > 0) await q.Exec("update seasons set contribution = contribution + $2 where id = $1 and state = 'active'", season, (long)points);
    }

    public Task<int> TrialDone(int season, Guid account, int vocation, int trial, int stars, float seconds, Guid run) => db.Tx(async q =>
    {
        Mission m = Season.Trials[trial];
        int score = Scoring.Trial(stars, seconds, m.Limit);
        bool won = (stars & 1) != 0;
        await Touch(q, season, account, Season.PassXp(won, m.Boss >= 0));
        if (!won) return 0;
        await q.Exec("""
            insert into mission_results(season_id, account_id, mission_id, score, stars, seconds, run_id) values ($1, $2, $3, $4, $5, $6, $7)
            on conflict (season_id, account_id, mission_id) do update set score = excluded.score, stars = excluded.stars, seconds = excluded.seconds, run_id = excluded.run_id, created_at = now()
            where excluded.score > mission_results.score or (excluded.score = mission_results.score and excluded.seconds < mission_results.seconds)
            """, season, account, "trial." + trial, score, (short)stars, seconds, run);
        await Contribute(q, season, account, "trial." + trial, 100 + 20 * (trial / Season.TrialsPerWeek));
        await Recount(q, season, account, vocation);
        return score;
    });

    public Task DefenseDone(int season, Guid account, bool won, DateTime now) => db.Tx(async q =>
    {
        await Touch(q, season, account, Season.PassXp(won, false));
        if (won) await Contribute(q, season, account, "defense." + now.ToString("yyyyMMdd"), 40);
        return 0;
    });

    public Task HuntDone(int season, Guid account, int vocation, int week, int kills, float seconds, Guid run) => db.Tx(async q =>
    {
        await Touch(q, season, account, Season.PassXp(kills > 0, kills > 0));
        if (kills == 0) return 0;
        await q.Exec("""
            insert into boss_hunt_results(season_id, account_id, week, kills, seconds, run_id) values ($1, $2, $3, $4, $5, $6)
            on conflict (season_id, account_id, week) do update set kills = excluded.kills, seconds = excluded.seconds, run_id = excluded.run_id, created_at = now()
            where excluded.kills > boss_hunt_results.kills or (excluded.kills = boss_hunt_results.kills and excluded.seconds < boss_hunt_results.seconds)
            """, season, account, (short)week, kills, seconds, run);
        await Recount(q, season, account, vocation);
        return 0;
    });

    // Works out all scores of one player from the stored results.
    public static async Task Recount(Q q, int season, Guid account, int vocation)
    {
        var m = await q.One("select coalesce(sum(score), 0)::int, coalesce(sum(seconds), 0)::real from mission_results where season_id = $1 and account_id = $2", r => (Points: r.GetInt32(0), Time: r.GetFloat(1)), season, account);
        var ladders = await q.All("select mode, rating from pvp_ratings where season_id = $1 and account_id = $2 and wins + losses + draws >= $3", r => (Mode: r.GetString(0), Rating: r.GetInt32(1)), season, account, Scoring.Placements);
        var hunts = await q.All("select week, kills, seconds from boss_hunt_results where season_id = $1 and account_id = $2", r => (Week: (int)r.GetInt16(0), Kills: r.GetInt32(1), Time: r.GetFloat(2)), season, account);
        int rating = ladders.Count > 0 ? ladders.Max(l => l.Rating) : 0;
        var weeks = new int[Season.Weeks];
        foreach (var h in hunts) weeks[h.Week - 1] = h.Kills;

        async Task Put(string category, int score, float tie)
        {
            if (score > 0) await q.Exec("""
                insert into leaderboard_entries(season_id, category, account_id, vocation, score, tiebreak) values ($1, $2, $3, $4, $5, $6)
                on conflict (season_id, category, account_id) do update set score = excluded.score, tiebreak = excluded.tiebreak, updated_at = now()
                """, season, category, account, (short)vocation, score, tie);
        }
        await Put("missions", m.Points, m.Time);
        foreach (var l in ladders) await Put(l.Mode, l.Rating, 0);
        if (hunts.Count > 0) { var best = hunts.OrderByDescending(h => h.Kills).ThenBy(h => h.Time).First(); await Put("hunt", best.Kills, best.Time); }
        await Put("overall", Scoring.Overall(m.Points, rating, weeks), 0);
    }

    // ---------------- reading ----------------

    static Entry MapEntry(Npgsql.NpgsqlDataReader r) => new(r.GetInt64(0), r.GetGuid(1), r.GetString(2), r.GetInt16(3), r.GetInt32(4), r.GetFloat(5), r.IsDBNull(6) ? null : r.GetInt32(6));

    public async Task<object> Rankings(Guid account, string category, int vocation)
    {
        if (!Categories.Contains(category)) throw new ApiError(400, "bad_category", "Unknown ranking.");
        SeasonInfo s = await Current();
        const string ranked = """
            with board as (select rank() over (order by e.score desc, e.tiebreak) place, e.account_id, c.name, e.vocation, e.score, e.tiebreak, e.previous_rank
                from leaderboard_entries e join characters c on c.account_id = e.account_id where e.season_id = $1 and e.category = $2 and ($3 < 0 or e.vocation = $3))
            """;
        var top = await db.All(ranked + " select * from board order by place, account_id limit 100", MapEntry, s.Id, category, vocation);
        var me = await db.One(ranked + " select * from board where account_id = $4", MapEntry, s.Id, category, vocation, account);
        var near = me == null ? [] : await db.All(ranked + " select * from board where place between $4 - 5 and $4 + 5 order by place, account_id limit 15", MapEntry, s.Id, category, vocation, me.Rank);
        return new { season = s.Id, endsAt = s.EndsAt, category, top, me, near, refreshedAt = DateTime.UtcNow };
    }

    public Task<List<object>> HallOfFame() => db.All<object>("""
        select s.name, s.outcome, r.category, c.name, c.vocation, r.score from season_rewards r join seasons s on s.id = r.season_id join characters c on c.account_id = r.account_id
        where r.rank = 1 order by s.id desc, r.category limit 60
        """, r => new { season = r.GetString(0), outcome = r.GetString(1), category = r.GetString(2), name = r.GetString(3), vocation = r.GetInt16(4), score = r.GetInt32(5) });

    public async Task<object> Status(Guid account, DateTime now)
    {
        SeasonInfo s = await Current();
        var progress = await db.One("select pass_xp, premium from season_progress where season_id = $1 and account_id = $2", r => (Xp: r.GetInt32(0), Premium: r.GetBoolean(1)), s.Id, account);
        long mine = await db.Value("select coalesce(sum(points), 0)::bigint from invasion_contributions where season_id = $1 and account_id = $2", 0L, s.Id, account);
        var trials = await db.All("select mission_id, score, stars, seconds from mission_results where season_id = $1 and account_id = $2", r => new { id = int.Parse(r.GetString(0)[6..]), score = r.GetInt32(1), stars = r.GetInt16(2), seconds = r.GetFloat(3) }, s.Id, account);
        var claimed = await db.All("select key from reward_claims where account_id = $1 and key like $2", r => r.GetString(0), account, $"pass.{s.Id}.%");
        var ratings = await db.All("select rating, peak, wins, losses, draws, streak, best_streak, mode from pvp_ratings where season_id = $1 and account_id = $2",
            r => new { rating = r.GetInt32(0), peak = r.GetInt32(1), wins = r.GetInt32(2), losses = r.GetInt32(3), draws = r.GetInt32(4), streak = r.GetInt32(5), bestStreak = r.GetInt32(6), mode = r.GetString(7) }, s.Id, account);
        string last = await db.Value("select outcome from seasons where state = 'finished' order by id desc limit 1", "");
        bool defended = await db.Value("select count(*) from invasion_contributions where season_id = $1 and account_id = $2 and source = $3", 0L, s.Id, account, "defense." + now.ToString("yyyyMMdd")) > 0;
        return new
        {
            id = s.Id, name = s.Name, startsAt = s.StartsAt, endsAt = s.EndsAt, week = s.Week(now), target = s.Target, contribution = s.Contribution, mine, defended, lastOutcome = last,
            passXp = progress.Xp, premium = progress.Premium, claimed, trials, ratings
        };
    }

    // ---------------- season pass ----------------

    public const int PassPrice = 480;

    public async Task BuyPass(Guid account)
    {
        SeasonInfo s = await Current();
        await db.Tx(async q =>
        {
            await Touch(q, s.Id, account, 0);
            if (await q.Exec("update season_progress set premium = true where season_id = $1 and account_id = $2 and not premium", s.Id, account) == 0) throw new ApiError(409, "owned", "You already have this season's pass.");
            await Wallet.Book(q, account, -PassPrice, "season pass", $"pass.{s.Id}.{account}");
            return 0;
        });
    }

    public async Task ClaimPass(Guid account, int tier, bool premium)
    {
        SeasonInfo s = await Current();
        if (tier < 1 || tier > Season.PassTiers) throw new ApiError(400, "bad_tier", "Unknown reward.");
        await db.Tx(async q =>
        {
            var p = await q.One("select pass_xp, premium from season_progress where season_id = $1 and account_id = $2 for update", r => (Xp: r.GetInt32(0), Premium: r.GetBoolean(1)), s.Id, account);
            if (p.Xp < tier * Season.PassTier) throw new ApiError(409, "too_early", "Play more trials to reach this reward.");
            if (premium && !p.Premium) throw new ApiError(409, "no_pass", "This reward needs the season pass.");
            if (!await Rewards.Give(q, account, $"pass.{s.Id}.{(premium ? "premium" : "free")}.{tier}", [PassReward.Get(tier, premium)])) throw new ApiError(409, "claimed", "Already claimed.");
            return 0;
        });
    }
}

public static class Rewards
{
    // Returns false when this key was already paid. Runes and looks are booked here; gold and materials wait for the phone.
    public static async Task<bool> Give(Q q, Guid account, string key, IList<PassReward> rewards)
    {
        string json = JsonSerializer.Serialize(rewards.Select(r => new { kind = r.Kind.ToString(), amount = r.Amount }));
        bool local = rewards.Any(r => r.Kind is not (PassKind.Runes or PassKind.Cosmetic));
        int n = await q.Exec("insert into reward_claims(account_id, key, rewards, delivered) values ($1, $2, $3::jsonb, $4) on conflict do nothing", account, key, json, !local && !key.StartsWith("season.") && !key.StartsWith("gift."));
        if (n == 0) return false;
        foreach (PassReward r in rewards)
        {
            if (r.Kind == PassKind.Runes) await Wallet.Book(q, account, r.Amount, "reward", $"{key}.{account}");
            if (r.Kind == PassKind.Cosmetic) await q.Exec("insert into entitlements(account_id, cosmetic_id, source) values ($1, $2, $3) on conflict do nothing", account, (short)r.Amount, key);
        }
        return true;
    }

    public static Task<List<object>> Waiting(Db db, Guid account) => db.All<object>("select id, key, rewards::text from reward_claims where account_id = $1 and not delivered order by id limit 50",
        r => new { id = r.GetInt64(0), key = r.GetString(1), rewards = JsonSerializer.Deserialize<JsonElement>(r.GetString(2)) }, account);

    public static Task Confirm(Db db, Guid account, long[] ids) => db.Exec("update reward_claims set delivered = true where account_id = $1 and id = any($2)", account, ids);
}

public class SeasonClock(Seasons seasons, Shop shop, Db db, ILogger<SeasonClock> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        int minute = 0, day = DateTime.UtcNow.DayOfYear;
        try
        {
            do
            {
                try
                {
                    await seasons.Tick(DateTime.UtcNow);
                    if (minute++ % 10 == 0) await shop.Reconcile();
                    if (DateTime.UtcNow.DayOfYear != day)
                    {
                        day = DateTime.UtcNow.DayOfYear;
                        await seasons.RememberRanks();
                        await db.Exec("delete from sessions where expires_at < now()");
                        await db.Exec("delete from admin_sessions where expires_at < now()");
                    }
                }
                catch (Exception e) when (e is not OperationCanceledException) { log.LogError(e, "Season clock failed; trying again in a minute"); }
            } while (await timer.WaitForNextTickAsync(stop));
        }
        catch (OperationCanceledException) { }
    }
}
