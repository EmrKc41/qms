using Microsoft.Extensions.Logging;
using QualiTrack.Application.Abstractions;
using QualiTrack.Infrastructure.Supabase;

namespace QualiTrack.Infrastructure.LocalCache;

/// <summary>
/// Background loop that drains <see cref="SqliteCache"/> when the network
/// is reachable.  Notifies listeners (status bar, badge) via
/// <see cref="StateChanged"/>.
/// </summary>
public sealed class SyncService : ISyncService, IAsyncDisposable
{
    private readonly SqliteCache                     _cache;
    private readonly SupabaseProductionRepository    _repo;
    private readonly ILogger<SyncService>            _log;
    private readonly CancellationTokenSource         _cts = new();
    private readonly PeriodicTimer                   _timer = new(TimeSpan.FromSeconds(15));
    private readonly Task                            _loop;

    public SyncService(SqliteCache cache, SupabaseProductionRepository repo, ILogger<SyncService> log)
    {
        _cache = cache;
        _repo  = repo;
        _log   = log;
        _loop  = Task.Run(RunAsync);
    }

    public int  PendingCount { get; private set; }
    public bool IsOnline    { get; private set; } = true;
    public event EventHandler? StateChanged;

    public async Task FlushAsync(CancellationToken ct = default)
    {
        var pending = await _cache.GetPendingAsync(take: 200, ct);
        foreach (var entry in pending)
        {
            try
            {
                await _repo.PushAsync(new[] { entry }, ct);
                await _cache.MarkSyncedAsync(entry.Id, ct);
                IsOnline = true;
            }
            catch (Exception ex)
            {
                IsOnline = false;
                await _cache.MarkFailedAsync(entry.Id, ex.Message, ct);
                _log.LogWarning(ex, "Sync failed for entry {Id}", entry.Id);
                break;   // back off — try again next tick
            }
        }
        PendingCount = await _cache.PendingCountAsync(ct);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task RunAsync()
    {
        while (await _timer.WaitForNextTickAsync(_cts.Token))
        {
            try { await FlushAsync(_cts.Token); }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { _log.LogError(ex, "Sync loop tick failed"); }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _timer.Dispose();
        try { await _loop; } catch { /* ignored */ }
    }
}
