using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MaterialDesignThemes.Wpf;
using QualiTrack.Application.Abstractions;
using QualiTrack.Desktop.Services;

namespace QualiTrack.Desktop.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly ISyncService _sync;

    public MainViewModel(
        ISyncService sync,
        IToast        toast,
        DashboardViewModel dashboard,
        DataEntryViewModel dataEntry,
        ReportsViewModel  reports,
        CatalogViewModel  catalog,
        SettingsViewModel settings)
    {
        _sync       = sync;
        ToastQueue  = toast.Queue;
        Dashboard   = dashboard;
        DataEntry   = dataEntry;
        Reports     = reports;
        Catalog     = catalog;
        Settings    = settings;

        Current   = dashboard;
        _ = dashboard.InitializeAsync();
        _ = dataEntry.InitializeAsync();

        DataEntry.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(DataEntryViewModel.SelectedProject)
                              or nameof(DataEntryViewModel.SelectedDate)
                              or nameof(DataEntryViewModel.WeekNo))
                OnPropertyChanged(nameof(ContextChip));
        };

        _sync.StateChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(PendingCount));
            OnPropertyChanged(nameof(IsOnline));
            OnPropertyChanged(nameof(ConnectionStatus));
        };
    }

    public SnackbarMessageQueue ToastQueue { get; }

    public DashboardViewModel Dashboard { get; }
    public DataEntryViewModel DataEntry { get; }
    public ReportsViewModel   Reports   { get; }
    public CatalogViewModel   Catalog   { get; }
    public SettingsViewModel  Settings  { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDashboardActive))]
    [NotifyPropertyChangedFor(nameof(IsDataEntryActive))]
    [NotifyPropertyChangedFor(nameof(IsReportsActive))]
    [NotifyPropertyChangedFor(nameof(IsCatalogActive))]
    [NotifyPropertyChangedFor(nameof(IsSettingsActive))]
    private ObservableObject current;

    public bool IsDashboardActive => Current is DashboardViewModel;
    public bool IsDataEntryActive => Current is DataEntryViewModel;
    public bool IsReportsActive   => Current is ReportsViewModel;
    public bool IsCatalogActive   => Current is CatalogViewModel;
    public bool IsSettingsActive  => Current is SettingsViewModel;

    public int    PendingCount     => _sync.PendingCount;
    public bool   IsOnline         => _sync.IsOnline;
    public string ConnectionStatus => IsOnline ? "Online" : "Offline · " + PendingCount + " bekliyor";

    public string ContextChip
    {
        get
        {
            var project = DataEntry.SelectedProject?.Code ?? "Proje seçin";
            var date    = DataEntry.SelectedDate.ToString("dd.MM.yyyy", CultureInfo.GetCultureInfo("tr-TR"));
            return $"{project}  ·  {date}  ·  Hafta {DataEntry.WeekNo}";
        }
    }

    [RelayCommand] private void ShowDashboard() { Current = Dashboard; _ = Dashboard.RefreshAsync(); }
    [RelayCommand] private void ShowDataEntry() { Current = DataEntry; _ = DataEntry.InitializeAsync(); }
    [RelayCommand] private void ShowReports()   { Current = Reports;   _ = Reports.InitializeAsync(); }
    [RelayCommand] private void ShowCatalog()   { Current = Catalog;   _ = Catalog.InitializeAsync(); }
    [RelayCommand] private void ShowSettings()  { Current = Settings; }

    [RelayCommand]
    private void ShowShortcuts()
    {
        var dlg = new Views.ShortcutsDialog { Owner = System.Windows.Application.Current.MainWindow };
        dlg.ShowDialog();
    }
}
