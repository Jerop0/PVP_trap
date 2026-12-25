using RuneTrap.Core;

namespace RuneTrap.Api;

// What one real player did in a battle.
public record Played(Guid Account, PlayerInfo Info, int Seat, int Team, bool Left, int Place, int Kills, int Deaths, int Assists, int Traps, int Points, int Damage);
public record Outcome(double Score, int Before, int After, int Change);

public static class MatchBook
{
    // 1 won, 0.5 draw, 0 lost. Whoever left has lost, whatever the team did.
    static double Score(ModeDef mode, int winner, Played p) =>
        p.Left ? 0 : mode.Rule == Rule.Showdown ? (p.Place == 1 ? 1 : 0) : winner == p.Team ? 1 : winner < 0 && mode.TwoSides ? 0.5 : 0;

    // Stores one battle and moves all ratings in a single transaction. The match id is unique, so it can only count once.
    public static Task<Outcome[]> Battle(Db db, int season, Guid match, ModeDef mode, string map, bool rated, bool friends, int bots, int winner, string reason, DateTime started, IReadOnlyList<Played> players, DateTime now) => db.Tx(async q =>
    {
        await q.Exec("insert into matches(id, season_id, mode, rules, started_at, finished_at, reason, rated, friends, bots, map) values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11)",
            match, season, mode.Key, (int)NetConfig.Version, started, now, reason, rated, friends, (short)bots, map);
        var before = new int[players.Count];
        bool moves = rated;
        if (rated)
        {
            // Always lock in the same order, so two results never wait for each other.
            foreach (int i in Enumerable.Range(0, players.Count).OrderBy(i => players[i].Account))
            {
                await q.Exec("insert into pvp_ratings(season_id, account_id, mode) values ($1, $2, $3) on conflict do nothing", season, players[i].Account, mode.Key);
                before[i] = await q.Value("select rating from pvp_ratings where season_id = $1 and account_id = $2 and mode = $3 for update", Scoring.StartRating, season, players[i].Account, mode.Key);
            }
            // Two friends cannot push one of them up: from the fourth duel against each other on a day, nothing changes.
            if (players.Count == 2 && await q.Value("""
                select count(*) from matches m join match_participants x on x.match_id = m.id and x.account_id = $1 join match_participants y on y.match_id = m.id and y.account_id = $2
                where m.mode = $3 and m.rated and m.finished_at > now() - interval '1 day'
                """, 0L, players[0].Account, players[1].Account, mode.Key) >= 3) moves = false;
        }

        // A place in the showdown counts behind everybody who stayed.
        int[] places = players.Select(p => p.Left ? 90 + p.Place : p.Place).ToArray();
        var result = new Outcome[players.Count];
        for (int i = 0; i < players.Count; i++)
        {
            Played p = players[i];
            double score = Score(mode, winner, p);
            int change = 0;
            if (moves && mode.TwoSides)
            {
                int mine = (int)players.Select((o, k) => (o, k)).Where(x => x.o.Team == p.Team).Average(x => before[x.k]), theirs = (int)players.Select((o, k) => (o, k)).Where(x => x.o.Team != p.Team).Average(x => before[x.k]);
                change = Scoring.Elo(mine, theirs, score);
            }
            else if (moves) change = Scoring.Group(before, places, i);
            int after = Math.Max(0, before[i] + change);
            change = after - before[i];

            Loadout l = p.Info.Loadout;
            await q.Exec("insert into match_participants(match_id, seat, team, account_id, vocation, loadout) values ($1, $2, $3, $4, $5, $6)", match, (short)p.Seat, (short)p.Team, p.Account, (short)p.Info.Class, $"{l.A},{l.B},{l.C},{l.Passive},{l.Gun},{l.Side}");
            await q.Exec("""
                insert into match_results(match_id, seat, score, rating_before, rating_change, damage, place, kills, deaths, assists, traps, points, gone)
                values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13)
                """, match, (short)p.Seat, (float)score, rated ? before[i] : null, change, p.Damage, (short)p.Place, (short)p.Kills, (short)p.Deaths, (short)p.Assists, (short)p.Traps, p.Points, p.Left);
            if (rated)
                await q.Exec("""
                    update pvp_ratings set rating = $4, peak = greatest(peak, $4), wins = wins + $5, losses = losses + $6, draws = draws + $7,
                        streak = case when $5 = 1 then streak + 1 when $6 = 1 then 0 else streak end, best_streak = greatest(best_streak, streak + $5)
                    where season_id = $1 and account_id = $2 and mode = $3
                    """, season, p.Account, mode.Key, after, score == 1 ? 1 : 0, score == 0 ? 1 : 0, score == 0.5 ? 1 : 0);
            // Private rooms are for fun: no season experience, so nobody can farm it with friends.
            if (!friends && !p.Left)
            {
                bool people = players.Any(o => o.Team != p.Team) || mode.Rule == Rule.Raid;
                await Seasons.Touch(q, season, p.Account, Season.BattleXp(score == 1, people));
                if (mode.Rule == Rule.Raid && score == 1) await Seasons.Contribute(q, season, p.Account, "raid." + now.ToString("yyyyMMdd"), 40);
                await Seasons.Recount(q, season, p.Account, (int)p.Info.Class);
            }
            else if (rated) await Seasons.Recount(q, season, p.Account, (int)p.Info.Class);
            result[i] = new Outcome(score, before[i], after, change);
        }
        return result;
    });

    public static Task<List<object>> History(Db db, Guid account) => db.All<object>("""
        select m.id, m.mode, m.finished_at, m.reason, r.score, r.rating_change, m.map, m.rated, m.friends, m.bots, r.place, r.kills, r.deaths, r.assists, r.traps,
            coalesce((select c.name from match_participants o join characters c on c.account_id = o.account_id where o.match_id = m.id and o.seat <> p.seat and m.mode = 'duel' limit 1), '')
        from match_participants p join matches m on m.id = p.match_id join match_results r on r.match_id = m.id and r.seat = p.seat
        where p.account_id = $1 order by m.finished_at desc limit 50
        """, r => new
    {
        id = r.GetGuid(0), mode = r.GetString(1), at = r.GetDateTime(2), reason = r.GetString(3), score = r.GetFloat(4), change = r.GetInt32(5), map = r.GetString(6), rated = r.GetBoolean(7), friends = r.GetBoolean(8), bots = r.GetInt16(9),
        place = r.GetInt16(10), kills = r.GetInt16(11), deaths = r.GetInt16(12), assists = r.GetInt16(13), traps = r.GetInt16(14), foe = r.GetString(15)
    }, account);
}
