using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QualiTrack.Application.Abstractions;
using QualiTrack.Application.DTOs;
using QualiTrack.Desktop.Services;
using QualiTrack.Domain;
using QualiTrack.Domain.Entities;
using QualiTrack.Domain.Enums;
using QualiTrack.Infrastructure.Configuration;

namespace QualiTrack.Desktop.ViewModels;

/// <summary>
/// Excel-like grid: one row per reference / shift.  Loads the parts catalog
/// for the selected project so the user picks references from a dropdown.
/// </summary>
public sealed partial class DataEntryViewModel : ObservableObject
{
    private readonly IProductionRepository _entries;
    private readonly ICatalogRepository    _catalog;
    private readonly SupabaseOptions       _supabase;
    private readonly IDialogService        _dialogs;
    private readonly IToast                _toast;
    private readonly ILogger<DataEntryViewModel> _log;

    public DataEntryViewModel(
        IProductionRepository entries,
        ICatalogRepository    catalog,
        IOptions<SupabaseOptions> supabase,
        IDialogService dialogs,
        IToast toast,
        ILogger<DataEntryViewModel> log)
    {
        _entries  = entries;
        _catalog  = catalog;
        _supabase = supabase.Value;
        _dialogs  = dialogs;
        _toast    = toast;
        _log      = log;

        SelectedDate = DateTime.Today;
        WeekNo       = ISOWeek.GetWeekOfYear(SelectedDate);
    }

    // ----- Header fields ---------------------------------------------

    [ObservableProperty] private DateTime selectedDate;
    [ObservableProperty] private int      weekNo;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private Project? selectedProject;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool isBusy;

    [ObservableProperty] private string?  statusMessage;

    partial void OnSelectedDateChanged(DateTime value) =>
        WeekNo = ISOWeek.GetWeekOfYear(value);

    partial void OnSelectedProjectChanged(Project? value) => _ = ReloadPartsAsync();

    public ObservableCollection<Project>      Projects { get; } = new();
    public ObservableCollection<Part>         Parts    { get; } = new();
    public ObservableCollection<EntryRowVm>   Rows     { get; } = new();
    public ObservableCollection<string>       DefectSuggestions { get; } = new();
    public Shift[]                            ShiftOptions { get; } = { Shift.A, Shift.B, Shift.C };

    // Live KPI snapshot — recomputed whenever a row changes.
    public long   KpiTotal => Rows.Sum(r => (long)r.Toplam);
    public long   KpiOk    => Rows.Sum(r => (long)r.OkCount);
    public long   KpiNok   => Rows.Sum(r => (long)r.NokCount);
    public double KpiFtt   => KpiTotal == 0 ? 0 : (double)KpiOk / KpiTotal;

    private void OnRowChanged(object? s, System.ComponentModel.PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(KpiTotal));
        OnPropertyChanged(nameof(KpiOk));
        OnPropertyChanged(nameof(KpiNok));
        OnPropertyChanged(nameof(KpiFtt));
        SaveCommand.NotifyCanExecuteChanged();
    }

    // ----- Lifecycle --------------------------------------------------

    private bool _initialized;
    public async Task InitializeAsync()
    {
        if (_initialized) return;
        await ReloadProjectsAsync();
        _initialized = true;
    }

    private async Task ReloadProjectsAsync()
    {
        try
        {
            IsBusy = true;
            var ps = await _catalog.GetProjectsAsync();
            Projects.Clear();
            foreach (var p in ps) Projects.Add(p);
            SelectedProject ??= Projects.FirstOrDefault();

            var defs = await _catalog.GetDefectsAsync();
            DefectSuggestions.Clear();
            foreach (var d in defs) DefectSuggestions.Add(d.Label);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Failed to load projects");
            StatusMessage = "Projeler yüklenemedi: " + ex.Message;
        }
        finally { IsBusy = false; }
    }

    // -------- Excel / pano yapıştırma ------------------------------------

    [RelayCommand]
    private void PasteFromClipboard()
    {
        if (SelectedProject is null) { _toast.Warn("Önce proje seçin."); return; }

        string text;
        try { text = System.Windows.Clipboard.GetText() ?? ""; }
        catch { _toast.Error("Pano okunamadı."); return; }

        if (string.IsNullOrWhiteSpace(text)) { _toast.Warn("Pano boş."); return; }

        var added   = 0;
        var skipped = 0;
        var unknown = new List<string>();

        var lines = text.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (line.Length == 0) continue;

            // Tab is the canonical delimiter Excel emits.  Fallback to comma / semicolon.
            var cells = line.Contains('\t') ? line.Split('\t')
                      : line.Contains(';')  ? line.Split(';')
                      : line.Split(',');

            // Header row?  Skip lines whose first cell is non-numeric AND
            // doesn't match any known reference code.
            var refToken = cells[0].Trim();
            if (string.Equals(refToken, "REFERANS", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(refToken, "TOPLAM",   StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var part = Parts.FirstOrDefault(p =>
                string.Equals(p.ReferenceCode, refToken, StringComparison.OrdinalIgnoreCase));
            if (part is null) { unknown.Add(refToken); skipped++; continue; }

            // Parse numeric cells in order; assume columns are
            //   REF | TOPLAM | OK | NOK | RW   (the user's Excel template)
            // We ignore TOPLAM (re-derived) and tolerate missing cells.
            var nums = cells.Skip(1)
                .Select(c => int.TryParse(c.Trim().Replace(".", "").Replace(" ", ""),
                                          System.Globalization.NumberStyles.Integer,
                                          System.Globalization.CultureInfo.InvariantCulture,
                                          out var v) ? v : (int?)null)
                .ToList();

            int ok = 0, nok = 0, rw = 0;
            if (nums.Count >= 4)         { ok = nums[1] ?? 0; nok = nums[2] ?? 0; rw = nums[3] ?? 0; }
            else if (nums.Count == 3)    { ok = nums[0] ?? 0; nok = nums[1] ?? 0; rw = nums[2] ?? 0; }
            else if (nums.Count == 2)    { ok = nums[0] ?? 0; nok = nums[1] ?? 0;                   }
            else if (nums.Count == 1)    { ok = nums[0] ?? 0;                                       }

            if (ok + nok + rw == 0) { skipped++; continue; }

            var row = new EntryRowVm
            {
                SelectedPart = part,
                Shift        = ShiftSchedule.FromDateTime(DateTime.Now),
                OkCount      = ok,
                NokCount     = nok,
                ReworkCount  = rw,
            };
            row.PropertyChanged += OnRowChanged;
            Rows.Add(row);
            added++;
        }

        OnRowChanged(this, new System.ComponentModel.PropertyChangedEventArgs(null));

        var summary = $"Pano: {added} satır eklendi.";
        if (skipped > 0)        summary += $"  {skipped} satır atlandı.";
        if (unknown.Count > 0)
        {
            summary += $"  Tanınmayan: {string.Join(", ", unknown.Take(3))}";
            if (unknown.Count > 3) summary += $" (+{unknown.Count - 3})";
        }
        _toast.Info(summary);
        StatusMessage = summary;
    }

    // -------- Önceki günden kopyala --------------------------------------

    [RelayCommand]
    private async Task CopyFromPreviousDayAsync()
    {
        if (SelectedProject is null) return;
        IsBusy = true;
        try
        {
            // Walk backwards up to 14 days looking for any entry for this project.
            DateOnly? sourceDay = null;
            IReadOnlyList<DailySummaryRow> sourceRows = Array.Empty<DailySummaryRow>();
            for (var i = 1; i <= 14; i++)
            {
                var probe = DateOnly.FromDateTime(SelectedDate.Date.AddDays(-i));
                var rows = await _entries.GetDailySummaryAsync(probe, SelectedProject.Id);
                if (rows.Count > 0)
                {
                    sourceDay  = probe;
                    sourceRows = rows;
                    break;
                }
            }

            if (sourceDay is null || sourceRows.Count == 0)
            {
                StatusMessage = "Son 14 günde bu projeye ait kayıt bulunamadı.";
                return;
            }

            // Clear existing rows (unsubscribe first)
            foreach (var r in Rows) r.PropertyChanged -= OnRowChanged;
            Rows.Clear();

            // Add a fresh row for each unique reference, counts left at 0.
            foreach (var s in sourceRows)
            {
                var part = Parts.FirstOrDefault(p => p.Id == s.PartId);
                if (part is null) continue;
                var row = new EntryRowVm
                {
                    SelectedPart = part,
                    Shift        = ShiftSchedule.FromDateTime(DateTime.Now),
                };
                row.PropertyChanged += OnRowChanged;
                Rows.Add(row);
            }

            StatusMessage = $"{sourceDay:dd.MM.yyyy} tarihinden {Rows.Count} referans kopyalandı (sayıları girin).";
            OnRowChanged(this, new System.ComponentModel.PropertyChangedEventArgs(null));
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Copy-from-previous failed");
            StatusMessage = "Kopyalama başarısız: " + ex.Message;
        }
        finally { IsBusy = false; }
    }

    private async Task ReloadPartsAsync()
    {
        Parts.Clear();
        if (SelectedProject is null) return;
        try
        {
            var ps = await _catalog.GetPartsAsync(SelectedProject.Id);
            foreach (var p in ps) Parts.Add(p);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Failed to load parts");
            StatusMessage = "Parçalar yüklenemedi: " + ex.Message;
        }
    }

    // ----- Commands ---------------------------------------------------

    [RelayCommand]
    private void AddRow()
    {
        var row = new EntryRowVm { Shift = ShiftSchedule.FromDateTime(DateTime.Now) };
        row.PropertyChanged += OnRowChanged;
        Rows.Add(row);
        OnRowChanged(this, new System.ComponentModel.PropertyChangedEventArgs(null));
    }

    [RelayCommand]
    private void RemoveRow(EntryRowVm? row)
    {
        if (row is null) return;
        row.PropertyChanged -= OnRowChanged;
        Rows.Remove(row);
        OnRowChanged(this, new System.ComponentModel.PropertyChangedEventArgs(null));
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (SelectedProject is null) return;
        IsBusy = true;
        try
        {
            var entries = new List<ProductionEntry>();
            foreach (var r in Rows)
            {
                if (r.SelectedPart is null) continue;
                if (r.Toplam == 0) continue;

                entries.Add(new ProductionEntry
                {
                    FactoryId          = _supabase.FactoryId,
                    ProjectId          = SelectedProject.Id,
                    PartId             = r.SelectedPart.Id,
                    Date               = SelectedDate.Date.AddHours(8),  // anchored mid-day
                    WeekNo             = (short)WeekNo,
                    Shift              = r.Shift,
                    OkCount            = r.OkCount,
                    NokCount           = r.NokCount,
                    ReworkCount        = r.ReworkCount,
                    DefectDescription  = r.DefectDescription,
                });
            }

            if (entries.Count == 0)
            {
                StatusMessage = "Kaydedilecek satır yok.";
                return;
            }

            await _entries.InsertManyAsync(entries);
            StatusMessage = $"{entries.Count} satır kaydedildi.";
            foreach (var r in Rows) r.PropertyChanged -= OnRowChanged;
            Rows.Clear();
            OnRowChanged(this, new System.ComponentModel.PropertyChangedEventArgs(null));
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Save failed");
            _dialogs.ShowError("Kayıt hatası", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanSave() =>
        !IsBusy && SelectedProject is not null && Rows.Any(r => r.SelectedPart is not null && r.Toplam > 0);
}

/// <summary>
/// One row in the entry grid.  Computed columns (Toplam, FTT) react to
/// count changes through CommunityToolkit.Mvvm partial-method notifications.
/// </summary>
public sealed partial class EntryRowVm : ObservableObject
{
    [ObservableProperty] private Part?  selectedPart;
    [ObservableProperty] private Shift  shift = Shift.A;
    [ObservableProperty] private int    okCount;
    [ObservableProperty] private int    nokCount;
    [ObservableProperty] private int    reworkCount;
    [ObservableProperty] private string? defectDescription;

    public int    Toplam => OkCount + NokCount + ReworkCount;
    public double Ftt    => Toplam == 0 ? 0 : (double)OkCount / Toplam;
    public bool   NeedsDescription => NokCount > 0;

    partial void OnOkCountChanged(int value)     { OnPropertyChanged(nameof(Toplam)); OnPropertyChanged(nameof(Ftt)); }
    partial void OnNokCountChanged(int value)    { OnPropertyChanged(nameof(Toplam)); OnPropertyChanged(nameof(Ftt)); OnPropertyChanged(nameof(NeedsDescription)); }
    partial void OnReworkCountChanged(int value) { OnPropertyChanged(nameof(Toplam)); OnPropertyChanged(nameof(Ftt)); }
}
