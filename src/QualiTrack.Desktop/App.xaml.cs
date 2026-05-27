using System.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QualiTrack.Desktop.Services;
using QualiTrack.Desktop.ViewModels;
using QualiTrack.Infrastructure.Configuration;

namespace QualiTrack.Desktop;

public partial class App : System.Windows.Application
{
    private IHost? _host;

    public static IServiceProvider Services { get; private set; } = default!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Catch-all so XAML parse / DI / unhandled errors land in a readable
        // dialog instead of the silent Visual Studio break-on-throw screen.
        AppDomain.CurrentDomain.UnhandledException += (_, ev) =>
            ShowFatal(ev.ExceptionObject as Exception);
        this.DispatcherUnhandledException += (_, ev) =>
        {
            ShowFatal(ev.Exception);
            ev.Handled = true;
        };
        TaskScheduler.UnobservedTaskException += (_, ev) =>
        {
            ShowFatal(ev.Exception);
            ev.SetObserved();
        };

        _host = Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration(c =>
            {
                c.SetBasePath(AppContext.BaseDirectory);
                c.AddJsonFile("appsettings.json",       optional: false, reloadOnChange: true);
                c.AddJsonFile("appsettings.local.json", optional: true,  reloadOnChange: true);
            })
            .ConfigureLogging(l => { l.AddDebug(); l.SetMinimumLevel(LogLevel.Information); })
            .ConfigureServices((ctx, s) =>
            {
                s.AddQualiTrackInfrastructure(ctx.Configuration);

                s.AddSingleton<IDialogService, DialogService>();
                s.AddSingleton<IToast,         Toast>();

                s.AddSingleton<MainViewModel>();
                s.AddTransient<DashboardViewModel>();
                s.AddTransient<DataEntryViewModel>();
                s.AddTransient<ReportsViewModel>();
                s.AddTransient<CatalogViewModel>();
                s.AddTransient<SettingsViewModel>();
            })
            .Build();

        Services = _host.Services;
        _host.Start();

        VerifyCriticalResources();
    }

    /// <summary>
    /// Fail fast at startup if a required theme resource is missing.  This turns
    /// runtime XAML lookup failures (often surfaced only when a view renders)
    /// into a clear startup error with the exact missing key listed.
    /// </summary>
    private static void VerifyCriticalResources()
    {
        var required = new[]
        {
            // brushes
            "Brand.ExcelBrush", "Brand.OkBrush", "Brand.NokBrush",
            "Brand.RwBrush",    "Brand.FttBrush", "Brand.NokRowBgBrush",
            // typography
            "Font.Body",
            // converters
            "Bool2OnlineBrush", "NullOrEmpty2Vis", "Int2Vis",
            // images
            "QmsAppIcon",
            // keyed styles
            "KpiCard", "KpiLabel", "KpiValue",
            "HeroReportButton", "NavRailItem",
        };

        var missing = required
            .Where(k => Current.TryFindResource(k) is null)
            .ToArray();

        if (missing.Length == 0) return;

        System.Windows.MessageBox.Show(
            "Tema kaynakları eksik. Bu, Themes/QualiTrack.xaml içindeki tanımlama " +
            "sırasının veya isimlendirmenin bozulduğunu gösterir.\n\nEksik anahtarlar:\n" +
            string.Join("\n", missing.Select(k => "  • " + k)),
            "QualiTrack — Tema kaynakları eksik",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Warning);
    }

    private static void ShowFatal(Exception? ex)
    {
        if (ex is null) return;
        var root = ex;
        while (root.InnerException is not null) root = root.InnerException;

        var msg =
            $"Beklenmedik bir hata oluştu.\n\n" +
            $"Tür  : {root.GetType().Name}\n" +
            $"Mesaj: {root.Message}\n\n" +
            $"Detay (geliştirici için):\n{ex}";

        System.Windows.MessageBox.Show(
            msg, "QualiTrack — Hata",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Error);
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync(TimeSpan.FromSeconds(5));
            _host.Dispose();
        }
        base.OnExit(e);
    }
}
