using System.Text.Json;
using RuneTrap.Core;

namespace RuneTrap.Api;

public record SeasonInfo(int Id, string Name, DateTime StartsAt, DateTime EndsAt);

public class Seasons(Db db, IConfiguration config, ILogger<Seasons> log)
{
    public static readonly string[] Ladders = Modes.All.Where(m => m.Ladder).Select(m => m.Key).ToArray();
    static readonly Period[] periods = Enum.GetValues<Period>();
    static string Key(Period p) => p.ToString().ToLowerInvariant();

    static SeasonInfo Map(Npgsql.NpgsqlDataReader r) => new(r.GetInt32(0), r.GetString(1), r.GetDateTime(2), r.GetDateTime(3));
    const string Columns = "id, name, starts_at, ends_at";

    public async Task<SeasonInfo> Current() => await db.One($"select {Columns} from seasons where state = 'active'", Map) ?? await Start(DateTime.UtcNow);

    async Task<SeasonInfo> Start(DateTime from) => await db.Tx(async q =>
    {
        await q.Exec("select pg_advisory_xact_lock(727275)");
        var open = await q.One($"select {Columns} from seasons where state = 'active'", Map);
        if (open != null) return open;
        long number = await q.Value("select count(*) from seasons", 0L) + 1;
        var made = (await q.One($"insert into seasons(name, starts_at, ends_at) values ($1, $2, $3) returning {Columns}", Map, $"Season {number}", from, from.AddDays(config.GetValue("SEASON_DAYS", Season.Days))))!;
        // Everybody who played keeps half of the distance to 1000.
        await q.Exec("""
            insert into pvp_ratings(season_id, account_id, mode, rating, peak)
            select $1, account_id, mode, 1000 + round((rating - 1000) * 0.5)::int, 1000 + round((rating - 1000) * 0.5)::int from pvp_ratings
            where season_id = (select max(id) from seasons where state = 'finished') on conflict do nothing
            """, made.Id);
        log.LogInformation("Season {Season} started", made.Id);
        return made;
    });

    // Called every minute. Ends a season, a day, a week or a month once, no matter how many servers call it.
    public async Task Tick(DateTime now)
    {
        await Close(now);
        SeasonInfo s = await Current();
        if (now < s.EndsAt.AddMinutes(12)) return;         // time for matches that already started
        await Finish(s.Id);
        await Start(now);
    }

    public Task<bool> Finish(int id) => db.Tx(async q =>
    {
        if (await q.Exec("update seasons set state = 'finished' where id = $1 and state = 'active'", id) == 0) return false;
        foreach (string mode in Ladders)
            await q.Exec("""
                insert into season_rewards(season_id, account_id, category, rank, score)
                select season_id, account_id, mode, rank() over (order by rating desc), rating from pvp_ratings where season_id = $1 and mode = $2 and wins + losses + draws >= $3
                on conflict do nothing
                """, id, mode, Scoring.Placements);
        // The best ladder of a player counts, a place at the very top gives more.
        var players = await q.All("select account_id, max(score), min(rank) from season_rewards where season_id = $1 group by account_id", r => (Id: r.GetGuid(0), Rating: r.GetInt32(1), Rank: r.GetInt32(2)), id);
        foreach (var p in players)
        {
            int runes = Scoring.SeasonRunes(Scoring.Division(p.Rating)) + (p.Rank == 1 ? 200 : p.Rank <= 10 ? 120 : p.Rank <= 100 ? 40 : 0);
            var rewards = new List<PassReward> { new(PassKind.Runes, runes) };
            if (Scoring.Division(p.Rating) >= 5) rewards.Add(new PassReward(PassKind.Cosmetic, 157));
            await Rewards.Give(q, p.Id, $"season.{id}", rewards);
        }
        return true;
    });

    // ---------------- day, week and month ----------------

    // Only the match server calls this, never a phone.
    public static async Task Add(Q q, Guid account, string mode, int points, bool won, Tally t, DateTime now)
    {
        foreach (Period p in periods)
            foreach (string m in new[] { "all", mode })
                await q.Exec("""
                    insert into period_scores(period, starts_on, mode, account_id, points, matches, wins, kills, deaths, headshots, reached_at) values ($1, $2, $3, $4, $5, 1, $6, $7, $8, $9, $10)
                    on conflict (period, starts_on, mode, account_id) do update set points = period_scores.points + excluded.points, matches = period_scores.matches + 1, wins = period_scores.wins + excluded.wins,
                        kills = period_scores.kills + excluded.kills, deaths = period_scores.deaths + excluded.deaths, headshots = period_scores.headshots + excluded.headshots, reached_at = excluded.reached_at
                    """, Key(p), DateOnly.FromDateTime(Ranks.Start(p, now)), m, account, points, won ? 1 : 0, t.Kills, t.Deaths, t.Headshots, now);
    }

    // Pays everything that is over and was not paid yet.
    public async Task<int> Close(DateTime now)
    {
        int closed = 0;
        foreach (Period p in periods)
        {
            DateOnly current = DateOnly.FromDateTime(Ranks.Start(p, now));
            var open = await db.All("select distinct s.starts_on from period_scores s where s.period = $1 and s.starts_on < $2 and not exists (select 1 from period_closed c where c.period = s.period and c.starts_on = s.starts_on)", r => r.GetFieldValue<DateOnly>(0), Key(p), current);
            foreach (DateOnly day in open)
                closed += await db.Tx(async q =>
                {
                    if (await q.Exec("insert into period_closed(period, starts_on) values ($1, $2) on conflict do nothing", Key(p), day) == 0) return 0;
                    int last = Ranks.Rewards[(int)p].Max(r => r.To);
                    var best = await q.All("""
                        select s.account_id, s.points from period_scores s join accounts a on a.id = s.account_id
                        where s.period = $1 and s.starts_on = $2 and s.mode = 'all' and s.points > 0 and (a.banned_until is null or a.banned_until < now()) order by s.points desc, s.reached_at limit $3
                        """, r => (Id: r.GetGuid(0), Points: r.GetInt32(1)), Key(p), day, last);
                    for (int i = 0; i < best.Count; i++)
                    {
                        await q.Exec("insert into period_results(period, starts_on, account_id, place, points) values ($1, $2, $3, $4, $5)", Key(p), day, best[i].Id, i + 1, best[i].Points);
                        PeriodReward? r = Ranks.Reward(p, i + 1);
                        if (r == null) continue;
                        var gifts = new List<PassReward> { new(PassKind.Gold, r.Gold) };
                        if (r.Runes > 0) gifts.Add(new PassReward(PassKind.Runes, r.Runes));
                        await Rewards.Give(q, best[i].Id, $"period.{Key(p)}.{day:yyyyMMdd}", gifts);
                    }
                    log.LogInformation("Closed the {Period} of {Day}: {Players} players", Key(p), day, best.Count);
                    return 1;
                });
        }
        return closed;
    }

    public Task CleanUp(DateTime now) => db.Exec("delete from period_scores where period = 'day' and starts_on < $1 or period = 'week' and starts_on < $2", DateOnly.FromDateTime(now.AddDays(-40)), DateOnly.FromDateTime(now.AddDays(-200)));

    // period: day, week, month or season. mode: one mode or, not for the season, "all".
    public async Task<object> Rankings(Guid account, string period, string mode, DateTime now)
    {
        bool season = period == "season";
        if (!season && !Enum.TryParse(period, true, out Period _) || !Ladders.Contains(mode) && (season || mode != "all")) throw new ApiError(400, "bad_ranking", "Unknown ranking.");
        const string visible = "join characters c on c.account_id = s.account_id join accounts a on a.id = s.account_id and (a.banned_until is null or a.banned_until < now())";
        string board; object[] args; DateTime ends;
        if (season)
        {
            SeasonInfo i = await Current();
            ends = i.EndsAt; args = [i.Id, mode, Scoring.Placements];
            board = $"with board as (select row_number() over (order by s.rating desc, s.wins desc, s.account_id) place, s.account_id, c.name, c.man, s.rating points, 0 kills, 0 deaths, s.wins, s.wins + s.losses + s.draws matches, 0 headshots from pvp_ratings s {visible} where s.season_id = $1 and s.mode = $2 and s.wins + s.losses + s.draws >= $3)";
        }
        else
        {
            Period p = Enum.Parse<Period>(period, true);
            ends = Ranks.End(p, now); args = [Key(p), DateOnly.FromDateTime(Ranks.Start(p, now)), mode];
            board = $"with board as (select row_number() over (order by s.points desc, s.reached_at) place, s.account_id, c.name, c.man, s.points, s.kills, s.deaths, s.wins, s.matches, s.headshots from period_scores s {visible} where s.period = $1 and s.starts_on = $2 and s.mode = $3 and s.points > 0)";
        }
        static object Row(Npgsql.NpgsqlDataReader r) => new { place = r.GetInt64(0), name = r.GetString(1), man = r.GetInt16(2), points = r.GetInt32(3), kills = r.GetInt32(4), deaths = r.GetInt32(5), wins = r.GetInt32(6), matches = r.GetInt32(7), headshots = r.GetInt32(8) };
        const string columns = "select place, name, man, points, kills, deaths, wins, matches, headshots from board";
        var rows = await db.All($"{board} {columns} order by place limit 100", Row, args);
        var me = await db.One($"{board} {columns} where account_id = $4", Row, [.. args, account]);
        return new { period, mode, endsAt = ends, rows, me };
    }

    // The winners of the days, weeks, months and seasons before.
    public async Task<object> HallOfFame() => new
    {
        periods = await db.All("select p.period, p.starts_on, c.name, c.man, p.points from period_results p join characters c on c.account_id = p.account_id where p.place = 1 order by p.starts_on desc limit 60", r => new { period = r.GetString(0), day = r.GetFieldValue<DateOnly>(1).ToString("yyyy-MM-dd"), name = r.GetString(2), man = r.GetInt16(3), points = r.GetInt32(4) }),
        seasons = await db.All("select s.name, r.category, c.name, c.man, r.score from season_rewards r join seasons s on s.id = r.season_id join characters c on c.account_id = r.account_id where r.rank = 1 order by s.id desc, r.category limit 60", r => new { season = r.GetString(0), mode = r.GetString(1), name = r.GetString(2), man = r.GetInt16(3), rating = r.GetInt32(4) })
    };

    // Today and the next six days.
    public static IEnumerable<object> Calendar(DateTime now) => Enumerable.Range(0, 7).Select(i => { EventDef e = Events.On(now.AddDays(i)); return new { day = now.Date.AddDays(i).ToString("yyyy-MM-dd"), key = e.Key, name = e.Name, text = e.Text, modes = e.Modes, factor = e.Factor }; });

    public static Task Touch(Q q, int season, Guid account, int xp) => q.Exec("""
        insert into season_progress(season_id, account_id, pass_xp) values ($1, $2, $3)
        on conflict (season_id, account_id) do update set pass_xp = season_progress.pass_xp + excluded.pass_xp
        """, season, account, xp);

    public async Task<object> Status(Guid account, DateTime now)
    {
        SeasonInfo s = await Current();
        var progress = await db.One("select pass_xp, premium from season_progress where season_id = $1 and account_id = $2", r => (Xp: r.GetInt32(0), Premium: r.GetBoolean(1)), s.Id, account);
        var claimed = await db.All("select key from reward_claims where account_id = $1 and key like $2", r => r.GetString(0), account, $"pass.{s.Id}.%");
        var ratings = await db.All("select rating, peak, wins, losses, draws, streak, best_streak, mode from pvp_ratings where season_id = $1 and account_id = $2",
            r => new { rating = r.GetInt32(0), peak = r.GetInt32(1), wins = r.GetInt32(2), losses = r.GetInt32(3), draws = r.GetInt32(4), streak = r.GetInt32(5), bestStreak = r.GetInt32(6), mode = r.GetString(7) }, s.Id, account);
        return new { id = s.Id, name = s.Name, startsAt = s.StartsAt, endsAt = s.EndsAt, passXp = progress.Xp, premium = progress.Premium, claimed, ratings, events = Calendar(now) };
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
            if (p.Xp < tier * Season.PassTier) throw new ApiError(409, "too_early", "Play more matches to reach this reward.");
            if (premium && !p.Premium) throw new ApiError(409, "no_pass", "This reward needs the season pass.");
            if (!await Rewards.Give(q, account, $"pass.{s.Id}.{(premium ? "premium" : "free")}.{tier}", [PassReward.Get(tier, premium)])) throw new ApiError(409, "claimed", "Already claimed.");
            return 0;
        });
    }
}

public static class Rewards
{
    // Returns false when this key was already paid. Runes and looks are booked here; gold waits for the phone.
    public static async Task<bool> Give(Q q, Guid account, string key, IList<PassReward> rewards)
    {
        string json = JsonSerializer.Serialize(rewards.Select(r => new { kind = r.Kind.ToString(), amount = r.Amount }));
        bool local = rewards.Any(r => r.Kind is not (PassKind.Runes or PassKind.Cosmetic));
        int n = await q.Exec("insert into reward_claims(account_id, key, rewards, delivered) values ($1, $2, $3::jsonb, $4) on conflict do nothing", account, key, json, !local && !key.StartsWith("season.") && !key.StartsWith("period.") && !key.StartsWith("gift."));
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
                        await seasons.CleanUp(DateTime.UtcNow);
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
