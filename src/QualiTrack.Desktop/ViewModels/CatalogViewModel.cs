using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using QualiTrack.Application.Abstractions;
using QualiTrack.Desktop.Services;
using QualiTrack.Domain.Entities;

namespace QualiTrack.Desktop.ViewModels;

public sealed partial class CatalogViewModel : ObservableObject
{
    private readonly ICatalogRepository _catalog;
    private readonly IDialogService     _dialogs;
    private readonly ILogger<CatalogViewModel> _log;

    public CatalogViewModel(ICatalogRepository catalog, IDialogService dialogs,
                            ILogger<CatalogViewModel> log)
    {
        _catalog = catalog; _dialogs = dialogs; _log = log;
    }

    public ObservableCollection<Project>           Projects { get; } = new();
    public ObservableCollection<Part>              Parts    { get; } = new();
    public ObservableCollection<DefectCatalogItem> Defects  { get; } = new();

    [ObservableProperty] private Project? selectedProject;
    [ObservableProperty] private string?  statusMessage;
    [ObservableProperty] private bool     isBusy;

    // --- New-row inputs --------------------------------------------------

    [ObservableProperty] private string newProjectCode = "";
    [ObservableProperty] private string newProjectName = "";

    [ObservableProperty] private string newPartReference = "";
    [ObservableProperty] private string newPartTagNo     = "";
    [ObservableProperty] private string newPartPartNo    = "";
    [ObservableProperty] private string newPartPartName  = "";

    [ObservableProperty] private string newDefectCode  = "";
    [ObservableProperty] private string newDefectLabel = "";

    // --- Lifecycle -------------------------------------------------------

    partial void OnSelectedProjectChanged(Project? value) => _ = LoadPartsAsync();

    private bool _initialized;
    public async Task InitializeAsync()
    {
        if (_initialized) return;
        await ReloadAllAsync();
        _initialized = true;
    }

    private async Task ReloadAllAsync()
    {
        IsBusy = true;
        try
        {
            await LoadProjectsAsync();
            await LoadDefectsAsync();
            if (SelectedProject is not null) await LoadPartsAsync();
        }
        finally { IsBusy = false; }
    }

    private async Task LoadProjectsAsync()
    {
        try
        {
            var ps = await _catalog.GetProjectsAsync();
            Projects.Clear();
            foreach (var p in ps) Projects.Add(p);
            SelectedProject ??= Projects.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Project load failed");
            StatusMessage = "Projeler yüklenemedi: " + ex.Message;
        }
    }

    private async Task LoadPartsAsync()
    {
        if (SelectedProject is null) { Parts.Clear(); return; }
        try
        {
            var ps = await _catalog.GetPartsAsync(SelectedProject.Id);
            Parts.Clear();
            foreach (var p in ps) Parts.Add(p);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Part load failed");
            StatusMessage = "Parçalar yüklenemedi: " + ex.Message;
        }
    }

    private async Task LoadDefectsAsync()
    {
        try
        {
            var ds = await _catalog.GetDefectsAsync();
            Defects.Clear();
            foreach (var d in ds) Defects.Add(d);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Defect load failed");
            StatusMessage = "Hata tipleri yüklenemedi: " + ex.Message;
        }
    }

    // --- Project commands -----------------------------------------------

    [RelayCommand]
    private async Task AddProjectAsync()
    {
        if (string.IsNullOrWhiteSpace(NewProjectCode) || string.IsNullOrWhiteSpace(NewProjectName))
        {
            _dialogs.ShowError("Eksik bilgi", "Kod ve isim zorunlu.");
            return;
        }
        try
        {
            await _catalog.UpsertProjectAsync(new Project
            {
                Code = NewProjectCode.Trim(),
                Name = NewProjectName.Trim(),
            });
            StatusMessage = $"Proje eklendi: {NewProjectCode}";
            NewProjectCode = ""; NewProjectName = "";
            await LoadProjectsAsync();
        }
        catch (Exception ex)
        {
            _dialogs.ShowError("Hata", ex.Message);
        }
    }

    [RelayCommand]
    private async Task DeleteProjectAsync(Project? p)
    {
        if (p is null) return;
        if (!_dialogs.Confirm("Onay", $"{p.Code} projesini pasifleştir?")) return;
        try
        {
            await _catalog.DeactivateProjectAsync(p.Id);
            await LoadProjectsAsync();
            StatusMessage = $"Pasifleştirildi: {p.Code}";
        }
        catch (Exception ex) { _dialogs.ShowError("Hata", ex.Message); }
    }

    // --- Part commands --------------------------------------------------

    [RelayCommand]
    private async Task AddPartAsync()
    {
        if (SelectedProject is null) { _dialogs.ShowError("Eksik", "Önce proje seçin."); return; }
        if (string.IsNullOrWhiteSpace(NewPartReference))
        {
            _dialogs.ShowError("Eksik", "Referans kodu zorunlu."); return;
        }
        try
        {
            await _catalog.UpsertPartAsync(new Part
            {
                ProjectId     = SelectedProject.Id,
                ReferenceCode = NewPartReference.Trim(),
                TagNo         = Empty(NewPartTagNo),
                PartNo        = Empty(NewPartPartNo),
                PartName      = Empty(NewPartPartName),
            });
            StatusMessage = $"Parça eklendi: {NewPartReference}";
            NewPartReference = ""; NewPartTagNo = ""; NewPartPartNo = ""; NewPartPartName = "";
            await LoadPartsAsync();
        }
        catch (Exception ex) { _dialogs.ShowError("Hata", ex.Message); }
    }

    [RelayCommand]
    private async Task DeletePartAsync(Part? p)
    {
        if (p is null) return;
        if (!_dialogs.Confirm("Onay", $"{p.ReferenceCode} parçasını pasifleştir?")) return;
        try
        {
            await _catalog.DeactivatePartAsync(p.Id);
            await LoadPartsAsync();
            StatusMessage = $"Pasifleştirildi: {p.ReferenceCode}";
        }
        catch (Exception ex) { _dialogs.ShowError("Hata", ex.Message); }
    }

    // --- Defect commands ------------------------------------------------

    [RelayCommand]
    private async Task AddDefectAsync()
    {
        if (string.IsNullOrWhiteSpace(NewDefectLabel))
        {
            _dialogs.ShowError("Eksik", "Hata adı zorunlu."); return;
        }
        var code = string.IsNullOrWhiteSpace(NewDefectCode)
            ? NewDefectLabel.Trim().ToUpperInvariant().Replace(' ', '_')
            : NewDefectCode.Trim().ToUpperInvariant().Replace(' ', '_');
        try
        {
            await _catalog.UpsertDefectAsync(new DefectCatalogItem
            {
                Code  = code,
                Label = NewDefectLabel.Trim(),
            });
            StatusMessage = $"Hata tipi eklendi: {code}";
            NewDefectCode = ""; NewDefectLabel = "";
            await LoadDefectsAsync();
        }
        catch (Exception ex) { _dialogs.ShowError("Hata", ex.Message); }
    }

    [RelayCommand]
    private async Task DeleteDefectAsync(DefectCatalogItem? d)
    {
        if (d is null) return;
        if (!_dialogs.Confirm("Onay", $"{d.Label} hata tipini pasifleştir?")) return;
        try
        {
            await _catalog.DeactivateDefectAsync(d.Id);
            await LoadDefectsAsync();
            StatusMessage = $"Pasifleştirildi: {d.Label}";
        }
        catch (Exception ex) { _dialogs.ShowError("Hata", ex.Message); }
    }

    private static string? Empty(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
