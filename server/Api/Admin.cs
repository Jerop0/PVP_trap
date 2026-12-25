using System.Globalization;
using RuneTrap.Core;

namespace RuneTrap.Api;

// The dashboard at /admin. Every change needs a role and a reason, and is written to administrative_logs.
public class Admin(Db db, Hub hub, Seasons seasons, Shop shop, IConfiguration config, ILogger<Admin> log)
{
    public record Who(int Id, string Name, int Level);
    static readonly string[] Roles = ["viewer", "support", "manager", "owner"];
    const int Viewer = 0, Support = 1, Manager = 2, Owner = 3;

    // The first administrator comes from the environment. Later ones are made in the dashboard.
    public async Task Prepare()
    {
        string user = config["ADMIN_USER"] ?? "", password = config["ADMIN_PASSWORD"] ?? "";
        if (user == "" || await db.Value("select count(*) from admins", 0L) > 0) return;
        if (password.Length < 12) { log.LogWarning("RUNETRAP_ADMIN_PASSWORD needs at least 12 characters. No administrator was created."); return; }
        await db.Exec("insert into admins(username, secret_hash, role) values ($1, $2, 'owner') on conflict do nothing", user, Secrets.HashPassword(password));
    }

    async Task<Who?> Check(string? header)
    {
        if (header == null || !header.StartsWith("Bearer ", StringComparison.Ordinal)) return null;
        return await db.One<Who>("select a.id, a.username, a.role from admin_sessions s join admins a on a.id = s.admin_id where s.token_hash = $1 and s.expires_at > now()",
            r => new Who(r.GetInt32(0), r.GetString(1), Array.IndexOf(Roles, r.GetString(2))), Secrets.Hash(header[7..]));
    }

    static Task Note(Q q, Who w, string action, string target, object? before, object? after, string reason) =>
        q.Exec("insert into administrative_logs(admin, action, target, old_value, new_value, reason) values ($1, $2, $3, $4, $5, $6)", w.Name, action, target, Convert.ToString(before, CultureInfo.InvariantCulture) ?? "", Convert.ToString(after, CultureInfo.InvariantCulture) ?? "", reason);

    static string Why(string? reason) => reason != null && reason.Trim().Length >= 4 ? reason.Trim() : throw new ApiError(400, "no_reason", "Write a short reason for this change.");

    public record LoginBody(string? User, string? Password);
    public record ChangeBody(string? Value, string? Reason);
    public record GiftBody(string? Kind, int Amount, string? Reason);
    public record AdminBody(string? User, string? Password, string? Role, string? Reason);

    public void Map(WebApplication app)
    {
        app.MapPost("/admin/api/login", async (LoginBody b) =>
        {
            var a = await db.One("select id, secret_hash, role from admins where username = $1", r => new { Id = r.GetInt32(0), Hash = r.GetString(1), Role = r.GetString(2) }, b.User ?? "");
            if (!Secrets.CheckPassword(b.Password ?? "", a?.Hash)) throw new ApiError(401, "bad_login", "Wrong user name or password.");
            string token = Secrets.NewToken();
            await db.Exec("insert into admin_sessions values ($1, $2, now() + interval '8 hours')", Secrets.Hash(token), a!.Id);
            return new { token, role = a.Role };
        }).RequireRateLimiting("login");

        RouteGroupBuilder Group(int level) => app.MapGroup("/admin/api").AddEndpointFilter(async (c, next) =>
        {
            Who? w = await Check(c.HttpContext.Request.Headers.Authorization);
            if (w == null) return Results.Json(new { error = "signed_out", message = "Please sign in." }, statusCode: 401);
            if (w.Level < level) return Results.Json(new { error = "forbidden", message = "Your role cannot do this." }, statusCode: 403);
            c.HttpContext.Items["admin"] = w;
            return await next(c);
        });
        static Who Me(HttpContext h) => (Who)h.Items["admin"]!;
        const int Page = 50;

        // ---------------- reading ----------------
        var view = Group(Viewer);
        view.MapGet("/status", async () => new
        {
            online = hub.Online, searching = hub.Searching, matches = hub.Matches, players = hub.Players, uptimeMinutes = (int)(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMinutes,
            memoryMb = Environment.WorkingSet / 1048576, accounts = await db.Value("select count(*) from accounts", 0L), activeToday = await db.Value("select count(*) from accounts where last_seen_at > now() - interval '1 day'", 0L),
            season = await seasons.Current(), config = await db.All("select key, value from game_config order by key", r => new { key = r.GetString(0), value = r.GetString(1) })
        });
        view.MapGet("/players", async (string? search, int? vocation, int? page) => await db.All("""
            select a.id, coalesce(c.name, '(no hero)'), coalesce(c.vocation, -1), coalesce(p.level, 0), a.created_at, a.last_seen_at, a.banned_until, w.runes
            from accounts a left join characters c on c.account_id = a.id left join character_progress p on p.character_id = c.id left join currencies w on w.account_id = a.id
            where ($1 = '' or c.name ilike '%' || $1 || '%' or a.id::text = $1) and ($2 < 0 or c.vocation = $2) order by a.last_seen_at desc limit $3 offset $4
            """, r => new { id = r.GetGuid(0), name = r.GetString(1), vocation = r.GetInt32(2), level = r.GetInt32(3), created = r.GetDateTime(4), seen = r.GetDateTime(5), bannedUntil = r.IsDBNull(6) ? (DateTime?)null : r.GetDateTime(6), runes = r.IsDBNull(7) ? 0 : r.GetInt32(7) },
            search ?? "", vocation ?? -1, Page, Page * Math.Max(0, page ?? 0)));
        view.MapGet("/players/{id:guid}", async (Guid id) => new
        {
            save = await db.One("select p.level, p.xp, p.gold, p.revision, p.updated_at from character_progress p join characters c on c.id = p.character_id where c.account_id = $1", r => new { level = r.GetInt32(0), xp = r.GetInt32(1), gold = r.GetInt64(2), revision = r.GetInt64(3), updated = r.GetDateTime(4) }, id),
            transactions = await db.All("select amount, balance, reason, created_at from currency_transactions where account_id = $1 order by id desc limit 50", r => new { amount = r.GetInt32(0), balance = r.GetInt32(1), reason = r.GetString(2), at = r.GetDateTime(3) }, id),
            purchases = await shop.History(id), matches = await MatchBook.History(db, id)
        });
        view.MapGet("/matches", async (string? mode, int? page) => await db.All("""
            select m.id, m.mode, m.finished_at, m.reason || case when m.friends then ', friends' when m.rated then ', rated' else '' end || case when m.bots > 0 then ', ' || m.bots || ' bots' else '' end,
                string_agg(coalesce(c.name, '?') || ' (' || r.score || ', ' || r.rating_change || ', ' || r.kills || '/' || r.deaths || ')', ' - ' order by p.seat)
            from matches m join match_participants p on p.match_id = m.id join match_results r on r.match_id = m.id and r.seat = p.seat left join characters c on c.account_id = p.account_id
            where ($1 = '' or m.mode = $1) group by m.id order by m.finished_at desc limit $2 offset $3
            """, r => new { id = r.GetGuid(0), mode = r.GetString(1), at = r.GetDateTime(2), reason = r.GetString(3), players = r.GetString(4) }, mode ?? "", Page, Page * Math.Max(0, page ?? 0)));
        view.MapGet("/rankings/{category}", (string category, int? vocation) => seasons.Rankings(Guid.Empty, category, vocation ?? -1));
        view.MapGet("/seasons", async () => await db.All("select id, name, starts_at, ends_at, target, contribution, state, coalesce(outcome, '') from seasons order by id desc",
            r => new { id = r.GetInt32(0), name = r.GetString(1), starts = r.GetDateTime(2), ends = r.GetDateTime(3), target = r.GetInt64(4), contribution = r.GetInt64(5), state = r.GetString(6), outcome = r.GetString(7) }));
        view.MapGet("/products", async () => await db.All("select s.sku, s.title, s.runes, s.enabled, count(p.id) filter (where p.state = 'granted'), count(p.id) filter (where p.state = 'refunded') from shop_products s left join purchases p on p.sku = s.sku group by s.sku order by s.sort",
            r => new { sku = r.GetString(0), title = r.GetString(1), runes = r.GetInt32(2), enabled = r.GetBoolean(3), sold = r.GetInt64(4), refunded = r.GetInt64(5) }));
        view.MapGet("/purchases", async (string? state, int? page) => await db.All("select p.id, coalesce(c.name, '?'), p.sku, p.state, coalesce(p.order_id, ''), p.created_at from purchases p left join characters c on c.account_id = p.account_id where ($1 = '' or p.state = $1) order by p.created_at desc limit $2 offset $3",
            r => new { id = r.GetGuid(0), name = r.GetString(1), sku = r.GetString(2), state = r.GetString(3), order = r.GetString(4), at = r.GetDateTime(5) }, state ?? "", Page, Page * Math.Max(0, page ?? 0)));
        view.MapGet("/economy", async () => new
        {
            runes = await db.All("select date_trunc('day', created_at), sum(amount) filter (where amount > 0), sum(-amount) filter (where amount < 0) from currency_transactions where created_at > now() - interval '30 days' group by 1 order by 1 desc", r => new { day = r.GetDateTime(0), made = r.IsDBNull(1) ? 0 : r.GetInt64(1), spent = r.IsDBNull(2) ? 0 : r.GetInt64(2) }),
            reasons = await db.All("select split_part(reason, ' ', 1), sum(amount), count(*) from currency_transactions group by 1 order by 2 desc", r => new { reason = r.GetString(0), amount = r.GetInt64(1), count = r.GetInt64(2) }),
            looks = await db.All("select c.name, count(*) from entitlements e join cosmetics c on c.id = e.cosmetic_id where e.source = 'shop' group by 1 order by 2 desc", r => new { name = r.GetString(0), sold = r.GetInt64(1) })
        });
        view.MapGet("/rules", () => new
        {
            heroes = Classes.All.Select(c => new { name = c.Name, hp = c.Hp, damage = c.AttackDamage, speed = c.Speed, spells = c.Abilities.Append(c.Ultimate).Select(a => new { name = a.Name, power = a.Power, cooldown = a.Cooldown, mana = a.Mana }) }),
            monsters = Units.All.Where(u => u.Monster).Select(c => new { name = c.Name, boss = c.Boss, hp = c.Hp, damage = c.AttackDamage, speed = c.Speed, spells = c.Abilities.Select(a => new { name = c.Name + "/" + a.Name, power = a.Power, cooldown = a.Cooldown, mana = a.Mana }) }),
            items = Items.All.Select(i => new { name = i.Name, slot = i.Slot.ToString(), rarity = i.Rarity.ToString(), level = i.Level, price = i.Price }),
            missions = Missions.All.Select(m => new { name = m.Name, objective = m.Objective.ToString(), level = m.Level, gold = m.Gold, xp = m.Xp })
        });
        view.MapGet("/logs", async (string? search, int? page) => await db.All("select admin, action, target, old_value, new_value, reason, created_at from administrative_logs where ($1 = '' or target ilike '%' || $1 || '%' or admin = $1 or action ilike '%' || $1 || '%') order by id desc limit $2 offset $3",
            r => new { admin = r.GetString(0), action = r.GetString(1), target = r.GetString(2), before = r.GetString(3), after = r.GetString(4), reason = r.GetString(5), at = r.GetDateTime(6) }, search ?? "", Page, Page * Math.Max(0, page ?? 0)));

        // ---------------- helping players ----------------
        var support = Group(Support);
        support.MapPost("/players/{id:guid}/ban", async (HttpContext h, Guid id, ChangeBody b) => await db.Tx(async q =>
        {
            string why = Why(b.Reason);
            if (!int.TryParse(b.Value, out int days) || days is < 0 or > 3650) throw new ApiError(400, "bad_value", "Days must be 0 (lift) to 3650.");
            string before = await q.Value("select coalesce(banned_until::text, '') from accounts where id = $1 for update", "missing", id);
            if (before == "missing") throw new ApiError(404, "unknown", "Unknown player.");
            await q.Exec("update accounts set banned_until = case when $2 = 0 then null else now() + make_interval(days => $2) end, ban_reason = $3 where id = $1", id, days, why);
            if (days > 0) await q.Exec("delete from sessions where account_id = $1", id);
            await Note(q, Me(h), "ban", id.ToString(), before, days + " days", why);
            return new { ok = true };
        }));
        support.MapPost("/players/{id:guid}/rename", async (HttpContext h, Guid id, ChangeBody b) => await db.Tx(async q =>
        {
            string why = Why(b.Reason), before = await q.Value("select name from characters where account_id = $1 for update", "", id), name = (b.Value ?? "").Trim();
            if (before == "" || name.Length is < 3 or > 16) throw new ApiError(400, "bad_value", "Unknown hero or bad name.");
            await q.Exec("update characters set name = $2 where account_id = $1", id, name);
            await Note(q, Me(h), "rename", id.ToString(), before, name, why);
            return new { ok = true };
        }));

        // ---------------- economy and live settings ----------------
        var manage = Group(Manager);
        // Gifts use the same exactly-once rewards as everything else.
        manage.MapPost("/players/{id:guid}/gift", async (HttpContext h, Guid id, GiftBody b) => await db.Tx(async q =>
        {
            string why = Why(b.Reason);
            if (!Enum.TryParse(b.Kind, true, out PassKind kind) || b.Amount < 1 || b.Amount > 100000 || kind == PassKind.Cosmetic && Cosmetics.Get(b.Amount) == null) throw new ApiError(400, "bad_value", "Check the kind and the amount.");
            if (await q.Value("select count(*) from accounts where id = $1", 0L, id) == 0) throw new ApiError(404, "unknown", "Unknown player.");
            await Rewards.Give(q, id, "gift." + Guid.NewGuid().ToString("N"), [new PassReward(kind, b.Amount)]);
            await Note(q, Me(h), "gift", id.ToString(), "", kind + " " + b.Amount, why);
            return new { ok = true };
        }));
        manage.MapPost("/players/{id:guid}/runes", async (HttpContext h, Guid id, ChangeBody b) => await db.Tx(async q =>
        {
            string why = Why(b.Reason);
            if (!int.TryParse(b.Value, out int amount) || amount == 0 || Math.Abs(amount) > 100000) throw new ApiError(400, "bad_value", "Write how many runes to add or remove.");
            int after = await Wallet.Book(q, id, amount, "admin", "admin." + Guid.NewGuid().ToString("N"));
            await Note(q, Me(h), "runes", id.ToString(), after - amount, after, why);
            return new { runes = after };
        }));
        manage.MapPost("/config/{key}", async (HttpContext h, string key, ChangeBody b) =>
        {
            string why = Why(b.Reason), value = (b.Value ?? "").Trim();
            bool balance = key.StartsWith("balance.", StringComparison.Ordinal);
            if (balance)
            {
                if (!RuneTrap.Core.Balance.Known(key[8..])) throw new ApiError(404, "unknown", "There is no such number. Example: balance.Fireball.power");
                if (value != "" && (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) || f is < 0.25f or > 4f)) throw new ApiError(400, "bad_value", "Use a multiplier between 0.25 and 4.");
            }
            else if (key == "maintenance") { if (value is not ("true" or "false")) throw new ApiError(400, "bad_value", "Use true or false."); }
            else if (key != "announcement" || value.Length > 300) throw new ApiError(400, "bad_value", "Unknown setting or text too long.");
            await db.Tx(async q =>
            {
                string before = await q.Value("select value from game_config where key = $1 for update", "", key);
                if (balance && value == "") await q.Exec("delete from game_config where key = $1", key);
                else await q.Exec("insert into game_config(key, value) values ($1, $2) on conflict (key) do update set value = excluded.value, updated_at = now()", key, value);
                await Note(q, Me(h), "config", key, before, value, why);
                return 0;
            });
            if (balance) RuneTrap.Core.Balance.Apply(await Catalogue.Balance(db));
            return new { ok = true };
        });
        manage.MapPost("/products/{sku}", async (HttpContext h, string sku, ChangeBody b) => await db.Tx(async q =>
        {
            string why = Why(b.Reason);
            bool on = b.Value == "true";
            if (await q.Exec("update shop_products set enabled = $2 where sku = $1", sku, on) == 0) throw new ApiError(404, "unknown", "Unknown product.");
            await Note(q, Me(h), "product", sku, !on, on, why);
            return new { ok = true };
        }));
        manage.MapPost("/invasion", async (HttpContext h, ChangeBody b) => await db.Tx(async q =>
        {
            string why = Why(b.Reason);
            if (!long.TryParse(b.Value, out long points) || Math.Abs(points) > 1_000_000) throw new ApiError(400, "bad_value", "Write how many points to add or remove.");
            long after = await q.Value("update seasons set contribution = greatest(0, contribution + $1) where state = 'active' returning contribution", -1L, points);
            await Note(q, Me(h), "invasion", "season", after - points, after, why);
            return new { contribution = after };
        }));

        // ---------------- dangerous things ----------------
        var own = Group(Owner);
        own.MapPost("/purchases/{id:guid}/refund", async (HttpContext h, Guid id, ChangeBody b) =>
        {
            string why = Why(b.Reason), token = await db.Value("select token from purchases where id = $1", "", id);
            if (token == "" || !await shop.Refund(token, "admin: " + why)) throw new ApiError(409, "not_granted", "Only a granted purchase can be taken back.");
            await db.Use(async q => { await Note(q, Me(h), "refund", id.ToString(), "granted", "refunded", why); return 0; });
            return new { ok = true };
        });
        own.MapPost("/seasons/end", async (HttpContext h, ChangeBody b) =>
        {
            string why = Why(b.Reason);
            SeasonInfo s = await seasons.Current();
            await db.Use(async q => { await Note(q, Me(h), "end season", s.Id.ToString(), "active", "finished", why); return 0; });
            await seasons.Finish(s.Id);
            return new { next = await seasons.Current() };
        });
        own.MapPost("/admins", async (HttpContext h, AdminBody b) =>
        {
            string why = Why(b.Reason);
            if (Array.IndexOf(Roles, b.Role) < 0 || (b.User ?? "").Length < 3 || (b.Password ?? "").Length < 12) throw new ApiError(400, "bad_value", "Name of 3 or more letters, password of 12 or more, and a known role.");
            string hash = Secrets.HashPassword(b.Password!);
            return await db.Tx(async q =>
            {
                await q.Exec("insert into admins(username, secret_hash, role) values ($1, $2, $3) on conflict (username) do update set secret_hash = excluded.secret_hash, role = excluded.role", b.User, hash, b.Role);
                await Note(q, Me(h), "admin", b.User!, "", b.Role, why);
                return new { ok = true };
            });
        });
    }
}
