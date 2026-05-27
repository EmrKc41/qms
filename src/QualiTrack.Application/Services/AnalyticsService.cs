using Microsoft.Extensions.Logging;
using QualiTrack.Application.Abstractions;
using QualiTrack.Application.DTOs;

namespace QualiTrack.Application.Services;

public sealed record AnomalyAlert(
    string Severity,        // "warn" | "critical"
    string Reference,
    string Reason,
    double Value);

/// <summary>
/// Rule-based daily anomaly detector.
///   R1) NOK rate has risen across 3 consecutive working days AND is ≥ 2%.
///   R2) Latest day's NOK rate exceeds the trailing-5-day mean by ≥ 2σ.
///   R3) Single-day NOK rate ≥ 10%  (hard threshold, always flagged).
/// </summary>
public sealed class AnalyticsService
{
    private const double MinRateForTrend = 0.02;
    private const double SigmaThreshold  = 2.0;
    private const double HardThreshold   = 0.10;

    private readonly IProductionRepository _repo;
    private readonly ILogger<AnalyticsService> _log;

    public AnalyticsService(IProductionRepository repo, ILogger<AnalyticsService> log)
    {
        _repo = repo; _log = log;
    }

    /// <summary>
    /// Compares <paramref name="day"/> against the 7 preceding days for the
    /// given project and returns any anomalies.  Designed to be cheap enough
    /// to run synchronously before producing the daily report.
    /// </summary>
    public async Task<IReadOnlyList<AnomalyAlert>> DetectAsync(
        DateOnly day, Guid projectId, CancellationToken ct = default)
    {
        // Build per-reference rate history over the last 8 days incl. today.
        var history = new Dictionary<string, List<(DateOnly Day, double Rate)>>();
        for (var i = 7; i >= 0; i--)
        {
            var d    = day.AddDays(-i);
            var rows = await _repo.GetDailySummaryAsync(d, projectId, ct);
            foreach (var r in rows)
            {
                if (!history.TryGetValue(r.ReferenceCode, out var list))
                    history[r.ReferenceCode] = list = new();
                list.Add((d, r.HataFreq));
            }
        }

        var alerts = new List<AnomalyAlert>();

        foreach (var (reference, points) in history)
        {
            // Only consider references with a data point on the target day.
            var today = points.FirstOrDefault(p => p.Day == day);
            if (today.Day == default) continue;

            // R3 hard threshold
            if (today.Rate >= HardThreshold)
            {
                alerts.Add(new AnomalyAlert("critical", reference,
                    $"Hata oranı %{today.Rate * 100:F1} — kritik eşik (%10) aşıldı.",
                    today.Rate));
                continue;
            }

            // R1 rising-trend (last 3 days strictly increasing)
            var last3 = points.OrderBy(p => p.Day).TakeLast(3).ToList();
            if (last3.Count == 3 && IsStrictlyIncreasing(last3) &&
                last3[^1].Rate >= MinRateForTrend)
            {
                alerts.Add(new AnomalyAlert("warn", reference,
                    $"3 gün üst üste artan hata oranı (son: %{last3[^1].Rate * 100:F2}).",
                    last3[^1].Rate));
                continue;
            }

            // R2 sigma
            var prior = points.Where(p => p.Day < day).Select(p => p.Rate).ToArray();
            if (prior.Length >= 4)
            {
                var mean = prior.Average();
                var std  = Math.Sqrt(prior.Sum(r => (r - mean) * (r - mean)) / prior.Length);
                if (std > 1e-6)
                {
                    var sigma = (today.Rate - mean) / std;
                    if (sigma >= SigmaThreshold && today.Rate >= MinRateForTrend)
                        alerts.Add(new AnomalyAlert("warn", reference,
                            $"{sigma:F1}σ üzerinde sapma (son: %{today.Rate * 100:F2}, ortalama: %{mean * 100:F2}).",
                            today.Rate));
                }
            }
        }

        _log.LogInformation("Anomaly scan {Day}/{Project} → {N} alerts",
            day, projectId, alerts.Count);
        return alerts.OrderByDescending(a => a.Severity).ThenByDescending(a => a.Value).ToList();
    }

    private static bool IsStrictlyIncreasing(List<(DateOnly Day, double Rate)> w)
    {
        for (var i = 1; i < w.Count; i++)
            if (w[i].Rate <= w[i - 1].Rate) return false;
        return true;
    }
}
