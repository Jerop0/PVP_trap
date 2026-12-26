using RuneTrap.Core;

namespace RuneTrap.Api;

// What one player did in a match. Late: came after a good part was over, so a defeat costs no rating.
public record Played(Guid Account, PlayerInfo Info, int Seat, int Team, bool Left, bool Late, int Place, Tally T);
public record Outcome(double Score, int Before, int After, int Change, int RankPoints, long Today, bool Double);

public static class MatchBook
{
    // 1 won, 0.5 draw, 0 lost. Whoever left has lost, whatever the team did.
    static double Score(ModeDef mode, int winner, Played p) => p.Left ? 0 : winner < 0 ? 0.5 : winner == (mode.TwoSides ? p.Team : p.Seat) ? 1 : 0;

    // Stores one match, moves the season ratings and adds to the rankings of the day, the week and the month, all in one transaction.
    // The match id is unique, so a match can only count once.
    public static Task<Outcome[]> Store(Db db, int season, Guid match, ModeDef mode, string map, bool rated, bool friends, int winner, string reason, DateTime started, IReadOnlyList<Played> players, DateTime now) => db.Tx(async q =>
    {
        EventDef today = Events.On(now);
        float factor = Events.Factor(mode.Key, now);
        await q.Exec("insert into matches(id, season_id, mode, rules, started_at, finished_at, reason, rated, friends, map, event) values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11)",
            match, season, mode.Key, (int)NetConfig.Version, started, now, reason, rated, friends, map, factor > 1 ? today.Key : "");
        var before = new int[players.Count];
        bool counts = !friends && players.Count >= 2, moves = rated;
        // Two friends cannot push one of them up: from the fourth match against each other on a day, nothing changes.
        if (counts && players.Count == 2 && await q.Value("""
            select count(*) from matches m join match_participants x on x.match_id = m.id and x.account_id = $1 join match_participants y on y.match_id = m.id and y.account_id = $2
            where not m.friends and m.finished_at > $3 - interval '1 day' and (select count(*) from match_participants z where z.match_id = m.id) = 2
            """, 0L, players[0].Account, players[1].Account, now) >= 3) counts = moves = false;
        if (rated)
            // Always lock in the same order, so two results never wait for each other.
            foreach (int i in Enumerable.Range(0, players.Count).OrderBy(i => players[i].Account))
            {
                await q.Exec("insert into pvp_ratings(season_id, account_id, mode) values ($1, $2, $3) on conflict do nothing", season, players[i].Account, mode.Key);
                before[i] = await q.Value("select rating from pvp_ratings where season_id = $1 and account_id = $2 and mode = $3 for update", Scoring.StartRating, season, players[i].Account, mode.Key);
            }

        int[] places = players.Select(p => p.Left ? 90 + p.Place : p.Place).ToArray();
        var result = new Outcome[players.Count];
        foreach (int i in Enumerable.Range(0, players.Count).OrderBy(i => players[i].Account))
        {
            Played p = players[i];
            Tally t = p.T;
            double score = Score(mode, winner, p);
            int change = 0;
            if (moves && mode.TwoSides)
            {
                var mine = players.Select((o, k) => (o, k)).Where(x => x.o.Team == p.Team).Select(x => before[x.k]).ToArray(); var theirs = players.Select((o, k) => (o, k)).Where(x => x.o.Team != p.Team).Select(x => before[x.k]).ToArray();
                if (theirs.Length > 0) change = Scoring.Elo((int)mine.Average(), (int)theirs.Average(), score);
            }
            else if (moves) change = Scoring.Group(before, places, i);
            if (p.Late && !p.Left) change = Math.Max(0, change);
            int after = Math.Max(0, before[i] + change), points = counts ? Ranks.Points(t.Points, score, t.Seconds, p.Left, factor) : 0;
            change = after - before[i];

            await q.Exec("insert into match_participants(match_id, seat, team, account_id, man, loadout) values ($1, $2, $3, $4, $5, $6)", match, (short)i, (short)p.Team, p.Account, (short)p.Info.Man, string.Join(',', p.Info.Arms.Select(a => Weapons.All[a].Key)));
            await q.Exec("""
                insert into match_results(match_id, seat, score, rating_before, rating_change, damage, place, kills, deaths, assists, headshots, knife, nade, sniper, pistol, captures, bombs, points, seconds, rank_points, gone)
                values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14, $15, $16, $17, $18, $19, $20, $21)
                """, match, (short)i, (float)score, rated ? before[i] : null, change, t.Damage, (short)p.Place, (short)t.Kills, (short)t.Deaths, (short)t.Assists, (short)t.Headshots, (short)t.Knife, (short)t.Nade, (short)t.Sniper, (short)t.Pistol, (short)t.Captures, (short)t.Bombs, t.Points, t.Seconds, points, p.Left);
            if (rated)
                await q.Exec("""
                    update pvp_ratings set rating = $4, peak = greatest(peak, $4), wins = wins + $5, losses = losses + $6, draws = draws + $7,
                        streak = case when $5 = 1 then streak + 1 when $6 = 1 then 0 else streak end, best_streak = greatest(best_streak, streak + $5)
                    where season_id = $1 and account_id = $2 and mode = $3
                    """, season, p.Account, mode.Key, after, score == 1 ? 1 : 0, score == 0 ? 1 : 0, score == 0.5 ? 1 : 0);
            long place = 0;
            if (counts && !p.Left)
            {
                await Seasons.Touch(q, season, p.Account, Season.MatchXp(score == 1, t.Kills));
                await Seasons.Add(q, p.Account, mode.Key, points, score == 1, t, now);
                place = await q.Value("select count(*) + 1 from period_scores where period = 'day' and starts_on = $1 and mode = 'all' and points > (select points from period_scores where period = 'day' and starts_on = $1 and mode = 'all' and account_id = $2)", 0L, DateOnly.FromDateTime(now), p.Account);
            }
            result[i] = new Outcome(score, before[i], after, change, points, place, factor > 1);
        }
        return result;
    });

    public static Task<List<object>> History(Db db, Guid account) => db.All<object>("""
        select m.id, m.mode, m.finished_at, m.reason, r.score, r.rating_change, m.map, m.rated, m.friends, r.place, r.kills, r.deaths, r.assists, r.headshots, r.points, r.rank_points
        from match_participants p join matches m on m.id = p.match_id join match_results r on r.match_id = m.id and r.seat = p.seat
        where p.account_id = $1 order by m.finished_at desc limit 50
        """, r => new
    {
        id = r.GetGuid(0), mode = r.GetString(1), at = r.GetDateTime(2), reason = r.GetString(3), score = r.GetFloat(4), change = r.GetInt32(5), map = r.GetString(6), rated = r.GetBoolean(7), friends = r.GetBoolean(8),
        place = r.GetInt16(9), kills = r.GetInt16(10), deaths = r.GetInt16(11), assists = r.GetInt16(12), headshots = r.GetInt16(13), points = r.GetInt32(14), rankPoints = r.GetInt32(15)
    }, account);
}
