using System.IO;
using System.Reflection;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Options;
using Microsoft.Win32;
using QualiTrack.Desktop.Services;
using QualiTrack.Infrastructure.Configuration;

namespace QualiTrack.Desktop.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly IOptionsMonitor<ReportsOptions> _reports;
    private readonly IToast _toast;

    public SettingsViewModel(IOptionsMonitor<ReportsOptions> reports, IToast toast)
    {
        _reports = reports; _toast = toast;
        OutputFolder = reports.CurrentValue.OutputFolder;
        Version      = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0";
    }

    [ObservableProperty] private string outputFolder = "";
    [ObservableProperty] private string statusMessage = "";

    public string Version { get; }

    [RelayCommand]
    private void PickFolder()
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Çıktı klasörünü seçin",
            InitialDirectory = ExpandedCurrentFolder(),
        };
        if (dlg.ShowDialog() == true)
            OutputFolder = dlg.FolderName;
    }

    [RelayCommand]
    private void Save()
    {
        try
        {
            // Persist into appsettings.local.json so the next launch picks it up.
            var path = Path.Combine(AppContext.BaseDirectory, "appsettings.local.json");
            var doc  = File.Exists(path)
                ? JsonSerializer.Deserialize<Dictionary<string, object?>>(File.ReadAllText(path)) ?? new()
                : new Dictionary<string, object?>();

            doc["Reports"] = new { OutputFolder };
            File.WriteAllText(path, JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }));

            // Mutate the live options instance so the change applies immediately
            // without an app restart.
            _reports.CurrentValue.OutputFolder = OutputFolder;

            _toast.Info("Ayarlar kaydedildi.");
            StatusMessage = "Kaydedildi: " + OutputFolder;
        }
        catch (Exception ex)
        {
            _toast.Error("Kayıt başarısız: " + ex.Message);
            StatusMessage = "Hata: " + ex.Message;
        }
    }

    [RelayCommand]
    private void OpenFolder()
    {
        var path = ExpandedCurrentFolder();
        if (Directory.Exists(path))
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", path)
            { UseShellExecute = true });
    }

    private string ExpandedCurrentFolder() =>
        Environment.ExpandEnvironmentVariables(OutputFolder)
            .Replace('/', Path.DirectorySeparatorChar);
}
