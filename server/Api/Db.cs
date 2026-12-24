using Npgsql;

namespace RuneTrap.Api;

// Small helpers around plain SQL. Parameters are always sent separately ($1, $2 ...), never pasted into the text.
public class Q(NpgsqlConnection connection, NpgsqlTransaction? transaction)
{
    NpgsqlCommand Command(string sql, object?[] args)
    {
        var c = new NpgsqlCommand(sql, connection, transaction);
        foreach (object? a in args) c.Parameters.Add(new NpgsqlParameter { Value = a ?? DBNull.Value });
        return c;
    }

    public async Task<int> Exec(string sql, params object?[] args)
    {
        await using var c = Command(sql, args);
        return await c.ExecuteNonQueryAsync();
    }

    public async Task<List<T>> All<T>(string sql, Func<NpgsqlDataReader, T> map, params object?[] args)
    {
        await using var c = Command(sql, args);
        await using var r = await c.ExecuteReaderAsync();
        var list = new List<T>();
        while (await r.ReadAsync()) list.Add(map(r));
        return list;
    }

    public async Task<T?> One<T>(string sql, Func<NpgsqlDataReader, T> map, params object?[] args)
    {
        await using var c = Command(sql, args);
        await using var r = await c.ExecuteReaderAsync();
        return await r.ReadAsync() ? map(r) : default;
    }

    // First column of the first row, or fallback.
    public async Task<T> Value<T>(string sql, T fallback, params object?[] args)
    {
        await using var c = Command(sql, args);
        object? v = await c.ExecuteScalarAsync();
        return v is null or DBNull ? fallback : (T)v;
    }
}

public class Db(NpgsqlDataSource source)
{
    public async Task<T> Use<T>(Func<Q, Task<T>> work)
    {
        await using var c = await source.OpenConnectionAsync();
        return await work(new Q(c, null));
    }

    // All or nothing.
    public async Task<T> Tx<T>(Func<Q, Task<T>> work)
    {
        await using var c = await source.OpenConnectionAsync();
        await using var t = await c.BeginTransactionAsync();
        T result = await work(new Q(c, t));
        await t.CommitAsync();
        return result;
    }

    public Task<int> Exec(string sql, params object?[] a) => Use(q => q.Exec(sql, a));
    public Task<List<T>> All<T>(string sql, Func<NpgsqlDataReader, T> map, params object?[] a) => Use(q => q.All(sql, map, a));
    public Task<T?> One<T>(string sql, Func<NpgsqlDataReader, T> map, params object?[] a) => Use(q => q.One(sql, map, a));
    public Task<T> Value<T>(string sql, T fallback, params object?[] a) => Use(q => q.Value(sql, fallback, a));

    // Runs every new file of the Migrations folder once. Safe when two servers start together.
    public async Task<int> Migrate(string folder)
    {
        await using var c = await source.OpenConnectionAsync();
        var q = new Q(c, null);
        await q.Exec("select pg_advisory_lock(727274)");
        try
        {
            await q.Exec("create table if not exists schema_migrations (name text primary key, applied_at timestamptz not null default now())");
            int count = 0;
            foreach (string file in Directory.GetFiles(folder, "*.sql").OrderBy(Path.GetFileName, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(file);
                if (await q.Value("select count(*) from schema_migrations where name = $1", 0L, name) > 0) continue;
                await using var t = await c.BeginTransactionAsync();
                var step = new Q(c, t);
                await step.Exec(await File.ReadAllTextAsync(file));
                await step.Exec("insert into schema_migrations(name) values ($1)", name);
                await t.CommitAsync();
                count++;
            }
            return count;
        }
        finally { await q.Exec("select pg_advisory_unlock(727274)"); }
    }
}
