using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Google.Apis.Auth;
using RuneTrap.Core;

namespace RuneTrap.Api;

public class ApiError(int status, string code, string message) : Exception(message)
{
    public int Status => status;
    public string Code => code;
}

public static class Secrets
{
    public static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    // PBKDF2 with a random salt: "iterations.salt.key"
    public static string HashPassword(string password)
    {
        const int rounds = 210_000;
        byte[] salt = RandomNumberGenerator.GetBytes(16), key = Rfc2898DeriveBytes.Pbkdf2(password, salt, rounds, HashAlgorithmName.SHA512, 32);
        return $"{rounds}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
    }

    public static bool CheckPassword(string password, string? stored)
    {
        string[] p = (stored ?? "210000.AAAAAAAAAAAAAAAAAAAAAA==.AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=").Split('.');     // same work for unknown names
        byte[] key = Convert.FromBase64String(p[2]);
        return CryptographicOperations.FixedTimeEquals(Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromBase64String(p[1]), int.Parse(p[0]), HashAlgorithmName.SHA512, key.Length), key) && stored != null;
    }
}

public interface IGoogleLogin { bool Enabled { get; } Task<string?> Subject(string idToken); }

// Checks the signature, the audience and the expiry of a Google ID token. Only the anonymous "sub" number is kept, never the email.
public class GoogleLogin(IConfiguration config) : IGoogleLogin
{
    readonly string client = config["GOOGLE_WEB_CLIENT_ID"] ?? "";
    public bool Enabled => client != "";
    public async Task<string?> Subject(string idToken)
    {
        if (!Enabled) return null;
        try { return (await GoogleJsonWebSignature.ValidateAsync(idToken, new GoogleJsonWebSignature.ValidationSettings { Audience = [client] })).Subject; }
        catch (InvalidJwtException) { return null; }
    }
}

public record Session(string Token, Guid AccountId, bool Created);
public record Hero(Guid Id, string Name, int Vocation);

public class Accounts(Db db, IGoogleLogin google)
{
    const int SessionDays = 60;

    static async Task<string> Open(Q q, Guid account)
    {
        string token = Secrets.NewToken();
        await q.Exec("insert into sessions(token_hash, account_id, expires_at) values ($1, $2, now() + make_interval(days => $3))", Secrets.Hash(token), account, SessionDays);
        return token;
    }

    static async Task<Guid> Create(Q q, string provider, string subject, string? secret)
    {
        Guid id = await q.Value("insert into accounts default values returning id", Guid.Empty);
        await q.Exec("insert into account_identities(account_id, provider, subject, secret_hash) values ($1, $2, $3, $4)", id, provider, subject, secret);
        await q.Exec("insert into currencies(account_id) values ($1)", id);
        return id;
    }

    // First start: the phone gets a random secret and keeps it. Later starts send it back.
    public Task<object> Guest(string? id, string? secret) => db.Tx<object>(async q =>
    {
        if (!string.IsNullOrEmpty(id))
        {
            var known = await q.One("select account_id, secret_hash from account_identities where provider = 'guest' and subject = $1", r => new { Id = r.GetGuid(0), Hash = r.GetString(1) }, id);
            if (known == null || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(known.Hash), Encoding.ASCII.GetBytes(Convert.ToHexString(Secrets.Hash(secret ?? "")))))
                throw new ApiError(401, "bad_login", "This guest account does not exist.");
            return new { token = await Open(q, known.Id), accountId = known.Id, created = false, guestId = id, guestSecret = secret };
        }
        string guest = Guid.NewGuid().ToString("N"), key = Secrets.NewToken();
        Guid account = await Create(q, "guest", guest, Convert.ToHexString(Secrets.Hash(key)));      // the key is random, so a plain hash is enough
        return new { token = await Open(q, account), accountId = account, created = true, guestId = guest, guestSecret = key };
    });

    static string CheckUser(string? user)
    {
        string u = (user ?? "").Trim().ToLowerInvariant();
        if (!Regex.IsMatch(u, "^[a-z0-9_.-]{3,24}$")) throw new ApiError(400, "bad_name", "Use 3 to 24 letters, numbers, dots or dashes.");
        return u;
    }

    static void CheckPassword(string? p)
    {
        if (p == null || p.Length < 8 || p.Length > 128) throw new ApiError(400, "bad_password", "The password needs 8 to 128 characters.");
    }

    public async Task<Session> Register(string? user, string? password)
    {
        string u = CheckUser(user);
        CheckPassword(password);
        string hash = Secrets.HashPassword(password!);
        return await db.Tx(async q =>
        {
            if (await q.Value("select count(*) from account_identities where provider = 'password' and subject = $1", 0L, u) > 0) throw new ApiError(409, "name_taken", "This user name is taken.");
            Guid id = await Create(q, "password", u, hash);
            return new Session(await Open(q, id), id, true);
        });
    }

    public async Task<Session> Login(string? user, string? password)
    {
        var known = await db.One("select account_id, secret_hash from account_identities where provider = 'password' and subject = $1", r => new { Id = r.GetGuid(0), Hash = r.GetString(1) }, (user ?? "").Trim().ToLowerInvariant());
        if (!Secrets.CheckPassword(password ?? "", known?.Hash)) throw new ApiError(401, "bad_login", "Wrong user name or password.");
        return new Session(await db.Use(q => Open(q, known!.Id)), known!.Id, false);
    }

    async Task<string> GoogleSubject(string? idToken)
    {
        if (!google.Enabled) throw new ApiError(503, "google_off", "Google sign-in is not set up on this server.");
        return await google.Subject(idToken ?? "") ?? throw new ApiError(401, "bad_google", "Google did not confirm this sign-in.");
    }

    public async Task<Session> Google(string? idToken)
    {
        string sub = await GoogleSubject(idToken);
        return await db.Tx(async q =>
        {
            Guid id = await q.Value("select account_id from account_identities where provider = 'google' and subject = $1", Guid.Empty, sub);
            bool made = id == Guid.Empty;
            if (made) id = await Create(q, "google", sub, null);
            return new Session(await Open(q, id), id, made);
        });
    }

    // Adds a way to get back into the same account on another phone.
    public async Task LinkGoogle(Guid account, string? idToken)
    {
        string sub = await GoogleSubject(idToken);
        await Link(account, "google", sub, null);
    }

    public async Task LinkPassword(Guid account, string? user, string? password)
    {
        string u = CheckUser(user);
        CheckPassword(password);
        await Link(account, "password", u, Secrets.HashPassword(password!));
    }

    Task Link(Guid account, string provider, string subject, string? secret) => db.Tx(async q =>
    {
        Guid owner = await q.Value("select account_id from account_identities where provider = $1 and subject = $2", Guid.Empty, provider, subject);
        if (owner == account) return 0;
        if (owner != Guid.Empty) throw new ApiError(409, "already_linked", "This sign-in already belongs to another account. Sign in with it instead.");
        if (await q.Value("select count(*) from account_identities where account_id = $1 and provider = $2", 0L, account, provider) > 0) throw new ApiError(409, "has_link", "This account already has such a sign-in.");
        return await q.Exec("insert into account_identities(account_id, provider, subject, secret_hash) values ($1, $2, $3, $4)", account, provider, subject, secret);
    });

    // The account behind a token, or null.
    public async Task<Guid?> Check(string? header)
    {
        if (header == null || !header.StartsWith("Bearer ", StringComparison.Ordinal)) return null;
        byte[] hash = Secrets.Hash(header[7..]);
        Guid id = await db.Value("""
            update sessions s set expires_at = now() + make_interval(days => $2) from accounts a
            where s.token_hash = $1 and s.expires_at > now() and a.id = s.account_id and a.deleted_at is null and (a.banned_until is null or a.banned_until < now())
            returning s.account_id
            """, Guid.Empty, hash, SessionDays);
        if (id == Guid.Empty) return null;
        await db.Exec("update accounts set last_seen_at = now() where id = $1 and last_seen_at < now() - interval '1 minute'", id);
        return id;
    }

    public Task Logout(string header) => db.Exec("delete from sessions where token_hash = $1", Secrets.Hash(header[7..]));

    // Google Play asks for a way to delete an account from inside the app. Purchases stay, without a name, for the books.
    public Task Delete(Guid account) => db.Exec("delete from accounts where id = $1", account);

    // ---------------- hero and cloud save ----------------

    public Task<Hero?> Character(Guid account) => db.One<Hero>("select id, name, vocation from characters where account_id = $1", r => new Hero(r.GetGuid(0), r.GetString(1), r.GetInt16(2)), account);

    public async Task<Hero> CreateCharacter(Guid account, string? name, int vocation)
    {
        string n = (name ?? "").Trim();
        if (!Regex.IsMatch(n, @"^[\p{L}0-9 _-]{3,16}$")) throw new ApiError(400, "bad_name", "A hero name has 3 to 16 letters or numbers.");
        if (vocation is < 0 or > 3) throw new ApiError(400, "bad_vocation", "Unknown vocation.");
        try
        {
            return await db.Tx(async q =>
            {
                Guid id = await q.Value("insert into characters(account_id, name, vocation) values ($1, $2, $3) returning id", Guid.Empty, account, n, (short)vocation);
                await q.Exec("insert into character_progress(character_id) values ($1)", id);
                return new Hero(id, n, vocation);
            });
        }
        catch (Npgsql.PostgresException e) when (e.SqlState == "23505")
        {
            if (e.ConstraintName == "characters_name") throw new ApiError(409, "name_taken", "This name is taken.");
            throw new ApiError(409, "has_hero", "This account already has a hero. The vocation is permanent.");
        }
    }

    public async Task<object> LoadSave(Guid account)
    {
        var row = await db.One("select p.revision, p.save::text from character_progress p join characters c on c.id = p.character_id where c.account_id = $1", r => new { Revision = r.GetInt64(0), Save = r.GetString(1) }, account)
            ?? throw new ApiError(404, "no_hero", "Create a hero first.");
        return new { revision = row.Revision, data = JsonSerializer.Deserialize<Dictionary<string, int>>(row.Save) };
    }

    // The save must be readable by the game rules and belong to the same vocation. The normal tables are filled from it.
    public async Task<long> StoreSave(Guid account, long revision, Dictionary<string, int>? data)
    {
        if (data == null || data.Count > 1500 || data.Keys.Any(k => k.Length > 24)) throw new ApiError(400, "bad_save", "This save cannot be read.");
        Hero hero = await Character(account) ?? throw new ApiError(404, "no_hero", "Create a hero first.");
        var p = new Profile();
        p.Load((k, d) => data.TryGetValue(k, out int v) ? v : d);
        if (p.Vocation != hero.Vocation) throw new ApiError(409, "other_vocation", "This save belongs to another vocation.");
        var clean = new Dictionary<string, int>();
        p.Save((k, v) => clean[k] = v);

        return await db.Tx(async q =>
        {
            long next = await q.Value("""
                update character_progress set revision = revision + 1, level = $3, xp = $4, gold = $5, save = $6::jsonb, updated_at = now()
                where character_id = $1 and revision = $2 returning revision
                """, -1L, hero.Id, revision, p.Hero.Level, p.Hero.Xp, (long)p.Gold, JsonSerializer.Serialize(clean));
            if (next < 0) throw new ApiError(409, "save_conflict", "The cloud has a newer save.");

            foreach (string t in new[] { "equipment", "inventories", "character_skills", "character_loadouts", "character_stats", "character_guns" }) await q.Exec($"delete from {t} where character_id = $1", hero.Id);
            for (int i = 0; i < p.Bag.Count; i++) await q.Exec("insert into inventories values ($1, $2, $3, $4)", hero.Id, (short)i, (short)p.Bag[i].Def, (short)p.Bag[i].Plus);
            for (int s = 0; s < Items.Slots; s++) if (p.Worn[s] > 0) await q.Exec("insert into equipment values ($1, $2, $3)", hero.Id, (short)s, (short)(p.Worn[s] - 1));
            for (int a = 0; a < 7; a++) await q.Exec("insert into character_skills values ($1, $2, $3)", hero.Id, (short)a, (short)p.Ranks[a]);
            await q.Exec("insert into character_loadouts values ($1, 'missions', $2, $3, $4, $5, $6, $7)", hero.Id, (short)p.Loadout.A, (short)p.Loadout.B, (short)p.Loadout.C, (short)p.Loadout.Passive, (short)p.Loadout.Gun, (short)p.Loadout.Side);
            await q.Exec("insert into character_loadouts values ($1, 'arena', $2, $3, $4, $5, $6, $7)", hero.Id, (short)p.Arena.A, (short)p.Arena.B, (short)p.Arena.C, (short)p.Arena.Passive, (short)p.Arena.Gun, (short)p.Arena.Side);
            foreach (GunDef g in Guns.All) if (p.OwnsGun(g.Id)) await q.Exec("insert into character_guns values ($1, $2, $3)", hero.Id, (short)g.Id, (short)p.GunRank(g.Id));
            for (int s = 0; s < p.Stats.Length; s++) await q.Exec("insert into character_stats values ($1, $2, $3)", hero.Id, (short)s, (long)p.Stats[s]);
            for (int m = 0; m < p.Stars.Length; m++)
                if (p.Stars[m] > 0) await q.Exec("insert into mission_progress values ($1, $2, $3) on conflict (character_id, mission_id) do update set stars = mission_progress.stars | excluded.stars", hero.Id, "campaign." + m, (short)p.Stars[m]);
            for (int a = 0; a < Achievement.All.Length; a++)
                if ((p.Claimed & (1 << a)) != 0) await q.Exec("insert into player_achievements(character_id, achievement_id) values ($1, $2) on conflict do nothing", hero.Id, (short)a);
            return next;
        });
    }
}
