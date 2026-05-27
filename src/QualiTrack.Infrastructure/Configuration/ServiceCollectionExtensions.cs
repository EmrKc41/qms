using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QualiTrack.Application.Abstractions;
using QualiTrack.Application.Services;
using QualiTrack.Infrastructure.LocalCache;
using QualiTrack.Infrastructure.Reporting;
using QualiTrack.Infrastructure.Supabase;

namespace QualiTrack.Infrastructure.Configuration;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddQualiTrackInfrastructure(
        this IServiceCollection services, IConfiguration cfg)
    {
        services.Configure<SupabaseOptions>(cfg.GetSection("Supabase"));
        services.Configure<CacheOptions>(cfg.GetSection("Cache"));
        services.Configure<ReportsOptions>(cfg.GetSection("Reports"));

        services.AddSingleton<IClock>(new SystemClock());
        services.AddSingleton<SqliteCache>();

        services.AddHttpClient<SupabaseRestClient>(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(20);
        });

        services.AddSingleton<SupabaseProductionRepository>();
        services.AddSingleton<IProductionRepository>(sp => sp.GetRequiredService<SupabaseProductionRepository>());
        services.AddSingleton<ICatalogRepository,    SupabaseCatalogRepository>();
        services.AddSingleton<AnalyticsService>();
        services.AddSingleton<DailyPdfReportBuilder>();
        services.AddSingleton<IReportService,        DailyExcelReportBuilder>();
        services.AddSingleton<ISyncService,          SyncService>();

        return services;
    }

    private sealed class SystemClock : IClock
    {
        public DateTime UtcNow => DateTime.UtcNow;
        public DateTime Now    => DateTime.Now;
    }
}
