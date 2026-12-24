using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Google.Apis.Auth.OAuth2;
using RuneTrap.Core;

namespace RuneTrap.Api;

public static class Wallet
{
    // The only way runes move. The reference is unique, so repeating a request changes nothing twice.
    public static async Task<int> Book(Q q, Guid account, int amount, string reason, string reference, bool allowDebt = false)
    {
        int balance = await q.Value("select runes from currencies where account_id = $1 for update", int.MinValue, account);
        if (balance == int.MinValue) throw new ApiError(404, "no_wallet", "Unknown account.");
        if (amount < 0 && balance + amount < 0 && !allowDebt) throw new ApiError(402, "not_enough", "Not enough runes.");
        balance += amount;
        await q.Exec("insert into currency_transactions(account_id, amount, balance, reason, reference) values ($1, $2, $3, $4, $5)", account, amount, balance, reason, reference);
        await q.Exec("update currencies set runes = $2, updated_at = now() where account_id = $1", account, balance);
        return balance;
    }
}

public enum PlayState { Unknown, Purchased, Canceled, Pending }
public record PlayPurchase(PlayState State, string OrderId, string? AccountTag, bool Consumed);
public record VoidedPurchase(string Token, string Reason);

public interface IPlayStore
{
    bool Enabled { get; }
    Task<PlayPurchase> Get(string sku, string token);
    Task<bool> Consume(string sku, string token);
    Task<List<VoidedPurchase>> Voided();
}

// Talks to the Google Play Developer API with a service account. Off until both settings exist.
public class PlayStore : IPlayStore
{
    readonly string package;
    readonly GoogleCredential? credential;
    readonly HttpClient http;

    public PlayStore(IConfiguration config, HttpClient http)
    {
        this.http = http;
        package = config["GOOGLE_PLAY_PACKAGE"] ?? "";
        string file = config["GOOGLE_PLAY_SERVICE_ACCOUNT_FILE"] ?? "";
        if (file != "" && File.Exists(file))
        {
            using var s = File.OpenRead(file);
            credential = GoogleCredential.FromStream(s).CreateScoped("https://www.googleapis.com/auth/androidpublisher");
        }
    }

    public bool Enabled => credential != null && package != "";

    async Task<HttpResponseMessage> Send(HttpMethod method, string path)
    {
        string token = await ((ITokenAccess)credential!).GetAccessTokenForRequestAsync();
        var m = new HttpRequestMessage(method, $"https://androidpublisher.googleapis.com/androidpublisher/v3/applications/{Uri.EscapeDataString(package)}/purchases/{path}");
        m.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await http.SendAsync(m);
    }

    static string Product(string sku, string token) => $"products/{Uri.EscapeDataString(sku)}/tokens/{Uri.EscapeDataString(token)}";

    public async Task<PlayPurchase> Get(string sku, string token)
    {
        using HttpResponseMessage r = await Send(HttpMethod.Get, Product(sku, token));
        if (r.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest or HttpStatusCode.Gone) return new PlayPurchase(PlayState.Unknown, "", null, false);
        r.EnsureSuccessStatusCode();
        JsonElement j = await r.Content.ReadFromJsonAsync<JsonElement>();
        int state = j.TryGetProperty("purchaseState", out var s) ? s.GetInt32() : 0;
        return new PlayPurchase(state == 0 ? PlayState.Purchased : state == 2 ? PlayState.Pending : PlayState.Canceled,
            j.TryGetProperty("orderId", out var o) ? o.GetString() ?? "" : "",
            j.TryGetProperty("obfuscatedExternalAccountId", out var a) ? a.GetString() : null,
            j.TryGetProperty("consumptionState", out var c) && c.GetInt32() == 1);
    }

    public async Task<bool> Consume(string sku, string token)
    {
        using HttpResponseMessage r = await Send(HttpMethod.Post, Product(sku, token) + ":consume");
        return r.IsSuccessStatusCode;
    }

    public async Task<List<VoidedPurchase>> Voided()
    {
        using HttpResponseMessage r = await Send(HttpMethod.Get, "voidedpurchases?maxResults=1000");
        r.EnsureSuccessStatusCode();
        JsonElement j = await r.Content.ReadFromJsonAsync<JsonElement>();
        var list = new List<VoidedPurchase>();
        if (j.TryGetProperty("voidedPurchases", out var all))
            foreach (JsonElement v in all.EnumerateArray()) list.Add(new VoidedPurchase(v.GetProperty("purchaseToken").GetString()!, v.TryGetProperty("voidedReason", out var w) ? w.GetInt32().ToString() : ""));
        return list;
    }
}

public class Shop(Db db, IPlayStore play, ILogger<Shop> log)
{
    public async Task<object> Catalog(Guid account)
    {
        var packs = await db.All("select sku, title, runes from shop_products where enabled order by sort", r => new { sku = r.GetString(0), title = r.GetString(1), runes = r.GetInt32(2) });
        var owned = await db.All("select cosmetic_id from entitlements where account_id = $1", r => (int)r.GetInt16(0), account);
        int runes = await db.Value("select runes from currencies where account_id = $1", 0, account);
        // There are no prices in here: Google Play tells the phone the price in the player's own currency.
        return new { runes, owned, packs, billing = play.Enabled, passPrice = Seasons.PassPrice };
    }

    public Task<int> BuyLook(Guid account, int id) => db.Tx(async q =>
    {
        Cosmetic c = Cosmetics.Get(id) ?? throw new ApiError(404, "unknown", "Unknown item.");
        if (c.Runes <= 0) throw new ApiError(400, "not_for_sale", "This item is not sold for runes.");
        if (await q.Exec("insert into entitlements(account_id, cosmetic_id, source) values ($1, $2, 'shop') on conflict do nothing", account, (short)id) == 0) throw new ApiError(409, "owned", "You already own this.");
        return await Wallet.Book(q, account, -c.Runes, "bought " + c.Name, $"look.{id}.{account}");
    });

    // The phone only sends what Google gave it. Google is asked before anything is granted.
    public async Task<object> Redeem(Guid account, string? sku, string? token)
    {
        if (!play.Enabled) throw new ApiError(503, "billing_off", "Purchases are not set up on this server.");
        if (string.IsNullOrEmpty(sku) || string.IsNullOrEmpty(token) || token.Length > 4000) throw new ApiError(400, "bad_purchase", "This purchase cannot be read.");
        if (await db.Value("select count(*) from shop_products where sku = $1", 0L, sku) == 0) throw new ApiError(404, "unknown", "Unknown product.");

        PlayPurchase p = await play.Get(sku, token);
        byte[] hash = Secrets.Hash(token);
        string state = await db.Tx(async q =>
        {
            await q.Exec("insert into purchases(account_id, sku, token_hash, token, state) values ($1, $2, $3, $4, 'pending') on conflict (token_hash) do nothing", account, sku, hash, token);
            var row = (await q.One("select id, account_id, sku, state from purchases where token_hash = $1 for update", r => new { Id = r.GetGuid(0), Account = r.IsDBNull(1) ? Guid.Empty : r.GetGuid(1), Sku = r.GetString(2), State = r.GetString(3) }, hash))!;
            await q.Exec("insert into purchase_verifications(purchase_id, result) values ($1, $2)", row.Id, p.State.ToString());
            // One token belongs to one account and one product, for ever.
            if (row.Account != account || row.Sku != sku) return "foreign";
            if (p.AccountTag != null && p.AccountTag != "" && p.AccountTag != Tag(account)) { await SetState(q, row.Id, "rejected", p.OrderId); return "foreign"; }
            if (row.State != "pending") return row.State;
            if (p.State == PlayState.Pending) return "pending";
            if (p.State != PlayState.Purchased) { await SetState(q, row.Id, "rejected", p.OrderId); return "rejected"; }
            int runes = await q.Value("select runes from shop_products where sku = $1", 0, sku);
            await Wallet.Book(q, account, runes, "purchase " + sku, "purchase." + row.Id);
            await SetState(q, row.Id, "granted", p.OrderId);
            return "granted";
        });
        if (state == "foreign") throw new ApiError(409, "other_account", "This purchase belongs to another account.");
        // Runes are safe in the database before Google hears that the purchase is used up. If this call fails, Reconcile repeats it.
        if (state == "granted" && !p.Consumed) await Consume(sku, token, hash);
        else if (state == "granted") await db.Exec("update purchases set consumed = true where token_hash = $1", hash);
        return new { state, runes = await db.Value("select runes from currencies where account_id = $1", 0, account) };
    }

    // What the phone attaches to a purchase, so a stolen token cannot be used on another account.
    public static string Tag(Guid account) => Convert.ToHexString(Secrets.Hash("runetrap:" + account))[..32].ToLowerInvariant();

    static Task SetState(Q q, Guid id, string state, string order) => q.Exec("update purchases set state = $2, order_id = nullif($3, ''), updated_at = now() where id = $1", id, state, order);

    async Task Consume(string sku, string token, byte[] hash)
    {
        try { if (await play.Consume(sku, token)) await db.Exec("update purchases set consumed = true where token_hash = $1", hash); }
        catch (Exception e) { log.LogWarning(e, "Could not consume a purchase yet"); }
    }

    // Every ten minutes: finish half-done purchases and take back refunded ones.
    public async Task Reconcile()
    {
        if (!play.Enabled) return;
        foreach (var p in await db.All("select sku, token, token_hash, state, account_id from purchases where account_id is not null and ((state = 'granted' and not consumed) or (state = 'pending' and created_at > now() - interval '7 days')) limit 100",
            r => new { Sku = r.GetString(0), Token = r.GetString(1), Hash = (byte[])r[2], State = r.GetString(3), Account = r.GetGuid(4) }))
        {
            if (p.State == "granted") await Consume(p.Sku, p.Token, p.Hash);
            else try { await Redeem(p.Account, p.Sku, p.Token); } catch (ApiError) { }
        }
        foreach (VoidedPurchase v in await play.Voided()) await Refund(v.Token, "google " + v.Reason);
    }

    // Takes the runes of a refunded purchase back, once. The balance may fall below zero.
    public Task<bool> Refund(string token, string reason) => db.Tx(async q =>
    {
        var p = await q.One("select p.id, p.account_id, s.runes from purchases p join shop_products s on s.sku = p.sku where p.token_hash = $1 and p.state = 'granted' for update of p",
            r => new { Id = r.GetGuid(0), Account = r.IsDBNull(1) ? Guid.Empty : r.GetGuid(1), Runes = r.GetInt32(2) }, Secrets.Hash(token));
        if (p == null) return false;
        await q.Exec("insert into refunds(purchase_id, runes, reason) values ($1, $2, $3)", p.Id, p.Runes, reason);
        await q.Exec("update purchases set state = 'refunded', updated_at = now() where id = $1", p.Id);
        if (p.Account != Guid.Empty) await Wallet.Book(q, p.Account, -p.Runes, "refund", "refund." + p.Id, true);
        return true;
    });

    public Task<List<object>> History(Guid account) => db.All<object>("select p.sku, s.title, p.state, p.created_at from purchases p join shop_products s on s.sku = p.sku where p.account_id = $1 order by p.created_at desc limit 100",
        r => new { sku = r.GetString(0), title = r.GetString(1), state = r.GetString(2), at = r.GetDateTime(3) }, account);
}
