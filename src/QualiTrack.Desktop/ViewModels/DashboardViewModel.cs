using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using QualiTrack.Application.Abstractions;
using QualiTrack.Application.DTOs;
using QualiTrack.Domain.Entities;

namespace QualiTrack.Desktop.ViewModels;

public sealed partial class DashboardViewModel : ObservableObject
{
    private readonly IProductionRepository _entries;
    private readonly ICatalogRepository    _catalog;
    private readonly ILogger<DashboardViewModel> _log;

    public DashboardViewModel(
        IProductionRepository entries,
        ICatalogRepository    catalog,
        ILogger<DashboardViewModel> log)
    {
        _entries = entries; _catalog = catalog; _log = log;
    }

    public ObservableCollection<Project>          Projects      { get; } = new();
    public ObservableCollection<DailySummaryRow>  TopProblems   { get; } = new();
    public ObservableCollection<DailyPoint>       TrendPoints   { get; } = new();

    [ObservableProperty] private Project? selectedProject;
    [ObservableProperty] private bool     isBusy;

    [ObservableProperty] private long    todayTotal;
    [ObservableProperty] private long    todayOk;
    [ObservableProperty] private long    todayNok;
    [ObservableProperty] private double  todayFtt;
    [ObservableProperty] private int     todayReferenceCount;

    // Comparison vs. previous day
    [ObservableProperty] private string  totalDelta = "—";
    [ObservableProperty] private string  fttDelta   = "—";

    partial void OnSelectedProjectChanged(Project? value) => _ = RefreshAsync();

    private bool _initialized;
    public async Task InitializeAsync()
    {
        if (_initialized) return;
        try
        {
            var ps = await _catalog.GetProjectsAsync();
            Projects.Clear();
            foreach (var p in ps) Projects.Add(p);
            SelectedProject ??= Projects.FirstOrDefault();
            _initialized = true;
            await RefreshAsync();
        }
        catch (Exception ex) { _log.LogError(ex, "Dashboard init failed"); }
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (SelectedProject is null) return;
        IsBusy = true;
        try
        {
            var today    = DateOnly.FromDateTime(DateTime.Today);
            var yesterday= today.AddDays(-1);

            var todayRows = await _entries.GetDailySummaryAsync(today, SelectedProject.Id);
            var yRows     = await _entries.GetDailySummaryAsync(yesterday, SelectedProject.Id);

            TodayTotal           = todayRows.Sum(r => r.Toplam);
            TodayOk              = todayRows.Sum(r => r.Ok);
            TodayNok             = todayRows.Sum(r => r.Nok);
            TodayFtt             = TodayTotal == 0 ? 0 : (double)TodayOk / TodayTotal;
            TodayReferenceCount  = todayRows.Count;

            var yTotal = yRows.Sum(r => r.Toplam);
            var yFtt   = yTotal == 0 ? 0 : (double)yRows.Sum(r => r.Ok) / yTotal;
            TotalDelta = yTotal == 0 ? "—" : FormatDelta(TodayTotal - yTotal, yTotal, isPercent: false);
            FttDelta   = yTotal == 0 ? "—" : FormatDeltaPp(TodayFtt - yFtt);

            TopProblems.Clear();
            foreach (var r in todayRows.Where(r => r.Nok > 0).OrderByDescending(r => r.HataFreq).Take(5))
                TopProblems.Add(r);

            // Last 7 days FTT trend
            TrendPoints.Clear();
            for (var i = 6; i >= 0; i--)
            {
                var day  = today.AddDays(-i);
                var rows = await _entries.GetDailySummaryAsync(day, SelectedProject.Id);
                var tot  = rows.Sum(r => r.Toplam);
                TrendPoints.Add(new DailyPoint(
                    day,
                    tot,
                    rows.Sum(r => r.Nok),
                    tot == 0 ? 0 : (double)rows.Sum(r => r.Ok) / tot));
            }
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Dashboard refresh failed");
        }
        finally { IsBusy = false; }
    }

    private static string FormatDelta(long diff, long baseValue, bool isPercent)
    {
        if (baseValue == 0) return "—";
        var sign = diff >= 0 ? "▲" : "▼";
        return $"{sign} {Math.Abs(diff):N0} (dün {baseValue:N0})";
    }
    private static string FormatDeltaPp(double diff)
    {
        var sign = diff >= 0 ? "▲" : "▼";
        return $"{sign} {Math.Abs(diff) * 100:F2} puan";
    }
}

public sealed record DailyPoint(DateOnly Day, long Total, long Nok, double Ftt);
