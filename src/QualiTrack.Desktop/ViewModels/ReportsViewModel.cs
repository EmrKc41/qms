using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using QualiTrack.Application.Abstractions;
using QualiTrack.Application.Services;
using QualiTrack.Desktop.Services;
using QualiTrack.Domain.Entities;

namespace QualiTrack.Desktop.ViewModels;

public sealed partial class ReportsViewModel : ObservableObject
{
    private readonly IReportService          _reports;
    private readonly ICatalogRepository      _catalog;
    private readonly IProductionRepository   _entries;
    private readonly AnalyticsService        _analytics;
    private readonly IDialogService          _dialogs;
    private readonly IToast                  _toast;
    private readonly ILogger<ReportsViewModel> _log;

    public ReportsViewModel(
        IReportService reports,
        ICatalogRepository catalog,
        IProductionRepository entries,
        AnalyticsService analytics,
        IDialogService dialogs,
        IToast toast,
        ILogger<ReportsViewModel> log)
    {
        _reports   = reports;
        _catalog   = catalog;
        _entries   = entries;
        _analytics = analytics;
        _dialogs   = dialogs;
        _toast     = toast;
        _log       = log;
        SelectedDate = DateTime.Today;
    }

    public ObservableCollection<AnomalyAlert> Anomalies { get; } = new();

    [ObservableProperty] private DateTime selectedDate;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuildAllCommand))]
    private Project? selectedProject;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuildAllCommand))]
    private bool isBusy;

    [ObservableProperty] private string?  statusMessage;
    [ObservableProperty] private string?  lastExcelPath;
    [ObservableProperty] private string?  lastPdfPath;

    // Live preview metrics
    [ObservableProperty] private int    previewReferenceCount;
    [ObservableProperty] private long   previewTotal;
    [ObservableProperty] private long   previewNok;
    [ObservableProperty] private double previewFtt;
    [ObservableProperty] private int    previewNokRefCount;

    partial void OnSelectedDateChanged   (DateTime value)  => _ = RefreshPreviewAsync();
    partial void OnSelectedProjectChanged(Project? value)  => _ = RefreshPreviewAsync();

    private async Task RefreshPreviewAsync()
    {
        if (SelectedProject is null) return;
        try
        {
            var day  = DateOnly.FromDateTime(SelectedDate);
            var rows = await _entries.GetDailySummaryAsync(day, SelectedProject.Id);
            PreviewReferenceCount = rows.Count;
            PreviewTotal          = rows.Sum(r => r.Toplam);
            PreviewNok            = rows.Sum(r => r.Nok);
            PreviewFtt            = PreviewTotal == 0 ? 0 : (double)rows.Sum(r => r.Ok) / PreviewTotal;
            PreviewNokRefCount    = rows.Count(r => r.Nok > 0);

            // Anomaly scan
            Anomalies.Clear();
            var alerts = await _analytics.DetectAsync(day, SelectedProject.Id);
            foreach (var a in alerts) Anomalies.Add(a);
            if (alerts.Count > 0)
                _toast.Warn($"{alerts.Count} anomali tespit edildi — Rapor ekranında detay var.");
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Preview refresh failed");
        }
    }

    public ObservableCollection<Project> Projects { get; } = new();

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
            await RefreshPreviewAsync();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Project load failed");
            StatusMessage = "Projeler yüklenemedi: " + ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task BuildAllAsync()
    {
        if (SelectedProject is null) return;
        IsBusy = true;
        StatusMessage = "Rapor hazırlanıyor...";
        try
        {
            var day = DateOnly.FromDateTime(SelectedDate);

            // Excel first (chart + photo placeholders), then PDF — both
            // read from the SAME snapshot via the repository, so totals
            // stay in sync between the two outputs.
            LastExcelPath = await _reports.BuildDailyExcelAsync(day, SelectedProject.Id);
            LastPdfPath   = await _reports.BuildDailyPdfAsync  (day, SelectedProject.Id);

            StatusMessage = $"Hazır: {Path.GetFileName(LastExcelPath)} + {Path.GetFileName(LastPdfPath)}";
            _dialogs.ShowInfo("Rapor hazır",
                $"İki dosya masaüstüne kaydedildi:\n• {Path.GetFileName(LastExcelPath)}\n• {Path.GetFileName(LastPdfPath)}\n\nKlasör açılsın mı?",
                onYes: () => OpenOutputFolderImpl());
        }
        catch (IOException ex) when (IsFileLocked(ex))
        {
            _log.LogWarning(ex, "Output file locked");
            _dialogs.ShowError(
                "Excel açık",
                "Üretilen dosya şu anda Excel'de açık görünüyor.\n\n" +
                "Lütfen mevcut Excel penceresini kapatın ve butona tekrar basın.");
            StatusMessage = "Excel açık — kapatın ve tekrar deneyin.";
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Report build failed");
            _dialogs.ShowError("Rapor hatası", ex.Message);
            StatusMessage = "Hata: " + ex.Message;
        }
        finally { IsBusy = false; }
    }

    private static bool IsFileLocked(IOException ex)
    {
        // Windows error codes for sharing violation / lock violation.
        const int ERROR_SHARING_VIOLATION = 32;
        const int ERROR_LOCK_VIOLATION    = 33;
        var hr = ex.HResult & 0xFFFF;
        return hr is ERROR_SHARING_VIOLATION or ERROR_LOCK_VIOLATION;
    }

    [RelayCommand]
    private void OpenOutputFolder() => OpenOutputFolderImpl();

    private void OpenOutputFolderImpl()
    {
        var folder = Path.GetDirectoryName(LastExcelPath)
                   ?? Environment.ExpandEnvironmentVariables("%USERPROFILE%\\Desktop\\QualiTrack");
        if (Directory.Exists(folder))
            Process.Start(new ProcessStartInfo("explorer.exe", folder) { UseShellExecute = true });
    }

    private static void OpenFile(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch { /* ignored */ }
    }

    private bool CanRun() => !IsBusy && SelectedProject is not null;
}
