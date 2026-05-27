using System.Text.Json;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using QualiTrack.Domain.Entities;
using QualiTrack.Infrastructure.Configuration;

namespace QualiTrack.Infrastructure.LocalCache;

/// <summary>
/// SQLite-backed write-ahead queue for offline-first operation.
/// Every entry is persisted here with <c>sync_state = 'pending'</c> and is
/// promoted to <c>'synced'</c> after a successful Supabase round-trip.
/// </summary>
public sealed class SqliteCache : IDisposable
{
    private readonly string _connStr;

    public SqliteCache(IOptions<CacheOptions> opts)
    {
        var path = opts.Value.ExpandedPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _connStr = $"Data Source={path};Cache=Shared;Pooling=True";
        EnsureSchema();
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(_connStr);
        c.Open();
        using var pragma = c.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL;";
        pragma.ExecuteNonQuery();
        return c;
    }

    private void EnsureSchema()
    {
        using var c = Open();
        c.Execute(@"
create table if not exists pending_entries (
    id          text primary key,
    payload     text not null,
    sync_state  text not null default 'pending',
    created_at  text not null default (datetime('now')),
    last_error  text
);
create index if not exists ix_pending_state on pending_entries (sync_state);");
    }

    public async Task EnqueueEntryAsync(ProductionEntry entry, CancellationToken ct)
    {
        await using var c = Open();
        await c.ExecuteAsync(
            "insert or replace into pending_entries (id, payload, sync_state) values (@id, @payload, 'pending');",
            new { id = entry.Id.ToString("N"), payload = JsonSerializer.Serialize(entry) });
    }

    public async Task<int> PendingCountAsync(CancellationToken ct = default)
    {
        await using var c = Open();
        return await c.ExecuteScalarAsync<int>(
            "select count(*) from pending_entries where sync_state = 'pending';");
    }

    public async Task<IReadOnlyList<ProductionEntry>> GetPendingAsync(int take, CancellationToken ct)
    {
        await using var c = Open();
        var rows = await c.QueryAsync<(string id, string payload)>(
            "select id, payload from pending_entries where sync_state='pending' order by created_at limit @take;",
            new { take });
        return rows.Select(r => JsonSerializer.Deserialize<ProductionEntry>(r.payload)!).ToList();
    }

    public async Task MarkSyncedAsync(Guid entryId, CancellationToken ct)
    {
        await using var c = Open();
        await c.ExecuteAsync(
            "update pending_entries set sync_state='synced', last_error=null where id=@id;",
            new { id = entryId.ToString("N") });
    }

    public async Task MarkFailedAsync(Guid entryId, string error, CancellationToken ct)
    {
        await using var c = Open();
        await c.ExecuteAsync(
            "update pending_entries set last_error=@err where id=@id;",
            new { id = entryId.ToString("N"), err = error });
    }

    public void Dispose() => SqliteConnection.ClearAllPools();
}
