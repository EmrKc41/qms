using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using QualiTrack.Application.Abstractions;
using QualiTrack.Application.DTOs;
using QualiTrack.Domain.Entities;
using QualiTrack.Domain.Enums;
using QualiTrack.Infrastructure.LocalCache;

namespace QualiTrack.Infrastructure.Supabase;

public sealed class SupabaseProductionRepository : IProductionRepository
{
    private readonly SupabaseRestClient _api;
    private readonly SqliteCache        _cache;
    private readonly ILogger<SupabaseProductionRepository> _log;

    public SupabaseProductionRepository(
        SupabaseRestClient api, SqliteCache cache,
        ILogger<SupabaseProductionRepository> log)
    {
        _api = api; _cache = cache; _log = log;
    }

    public async Task<Guid> InsertAsync(ProductionEntry entry, CancellationToken ct = default)
    {
        entry.Validate();
        await _cache.EnqueueEntryAsync(entry, ct);
        try
        {
            await PushAsync(new[] { entry }, ct);
            await _cache.MarkSyncedAsync(entry.Id, ct);
        }
        catch (Exception ex) when (IsNetworkError(ex))
        {
            _log.LogWarning(ex, "Network error — entry {Id} queued", entry.Id);
        }
        return entry.Id;
    }

    public async Task InsertManyAsync(IEnumerable<ProductionEntry> entries, CancellationToken ct = default)
    {
        var list = entries.ToList();
        foreach (var e in list) e.Validate();
        foreach (var e in list) await _cache.EnqueueEntryAsync(e, ct);
        try
        {
            await PushAsync(list, ct);
            foreach (var e in list) await _cache.MarkSyncedAsync(e.Id, ct);
        }
        catch (Exception ex) when (IsNetworkError(ex))
        {
            _log.LogWarning(ex, "Network error — {N} entries queued", list.Count);
        }
    }

    internal async Task PushAsync(IEnumerable<ProductionEntry> entries, CancellationToken ct)
    {
        var rows = entries.Select(e => new EntryRow(
            e.Id, e.FactoryId, e.ProjectId, e.PartId, e.Date, e.WeekNo, (short)e.Shift,
            e.OkCount, e.NokCount, e.ReworkCount,
            e.OperatorName, e.DefectDescription, e.Notes, e.CreatedAt)).ToArray();
        await _api.InsertAsync<EntryRow>("production_entries", rows, ct);
    }

    public async Task<IReadOnlyList<DailySummaryRow>> GetDailySummaryAsync(
        DateOnly day, Guid projectId, CancellationToken ct = default)
    {
        // Join via embedded select to pull reference_code alongside the summary.
        // PostgREST view selection + nested parts join.
        var path =
            "v_daily_summary?select=day,project_id,part_id,toplam,ok,nok,rw,ftt,hata_freq,defect_description," +
            "parts:part_id(reference_code)" +
            $"&day=eq.{day:yyyy-MM-dd}&project_id=eq.{projectId}&order=toplam.desc";

        var rows = await _api.GetAsync<List<SummaryRow>>(path, ct) ?? new();
        return rows.Select(r => new DailySummaryRow(
            DateOnly.FromDateTime(r.day),
            r.project_id, r.part_id,
            r.parts?.reference_code ?? "?",
            r.toplam, r.ok, r.nok, r.rw,
            (double)r.ftt, (double)r.hata_freq,
            r.defect_description)).ToList();
    }

    public async Task<IReadOnlyList<ProductionEntry>> QueryAsync(
        DateOnly from, DateOnly to, Guid? projectId = null,
        int take = 1000, CancellationToken ct = default)
    {
        var q = new List<string>
        {
            $"date=gte.{from:yyyy-MM-dd}",
            $"date=lt.{to.AddDays(1):yyyy-MM-dd}",
            "order=date.desc",
            $"limit={take}",
        };
        if (projectId is not null) q.Add($"project_id=eq.{projectId}");
        var rows = await _api.GetAsync<List<EntryRow>>(
            $"production_entries?{string.Join('&', q)}", ct) ?? new();
        return rows.Select(MapToDomain).ToList();
    }

    // ---------- helpers ----------------------------------------------

    private static bool IsNetworkError(Exception ex) =>
        ex is HttpRequestException or TaskCanceledException
           or System.Net.Sockets.SocketException;

    private static ProductionEntry MapToDomain(EntryRow r) => new()
    {
        Id                = r.id,
        FactoryId         = r.factory_id,
        ProjectId         = r.project_id,
        PartId            = r.part_id,
        Date              = r.date,
        WeekNo            = r.week_no,
        Shift             = (Shift)r.shift,
        OkCount           = r.ok_count,
        NokCount          = r.nok_count,
        ReworkCount       = r.rework_count,
        OperatorName      = r.operator_name,
        DefectDescription = r.defect_description,
        Notes             = r.notes,
        CreatedAt         = r.created_at,
    };

    // ---------- snake_case row DTOs ----------------------------------

    internal sealed record EntryRow(
        [property: JsonPropertyName("id")]                  Guid     id,
        [property: JsonPropertyName("factory_id")]          Guid     factory_id,
        [property: JsonPropertyName("project_id")]          Guid     project_id,
        [property: JsonPropertyName("part_id")]             Guid     part_id,
        [property: JsonPropertyName("date")]                DateTime date,
        [property: JsonPropertyName("week_no")]             short?   week_no,
        [property: JsonPropertyName("shift")]               short    shift,
        [property: JsonPropertyName("ok_count")]            int      ok_count,
        [property: JsonPropertyName("nok_count")]           int      nok_count,
        [property: JsonPropertyName("rework_count")]        int      rework_count,
        [property: JsonPropertyName("operator_name")]       string?  operator_name,
        [property: JsonPropertyName("defect_description")]  string?  defect_description,
        [property: JsonPropertyName("notes")]               string?  notes,
        [property: JsonPropertyName("created_at")]          DateTime created_at);

    private sealed record SummaryRow(
        DateTime day, Guid project_id, Guid part_id,
        long toplam, long ok, long nok, long rw,
        decimal ftt, decimal hata_freq,
        string? defect_description,
        PartRef? parts);

    private sealed record PartRef(string reference_code);
}
