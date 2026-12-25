using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WakeUp.Core.Interfaces;
using WakeUp.Infrastructure.Persistence;
using WakeUp.Infrastructure.Repositories;
using WakeUp.Infrastructure.Services;

namespace WakeUp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddWakeUpInfrastructure(
        this IServiceCollection services,
        string? databasePath = null)
    {
        var dbPath = string.IsNullOrWhiteSpace(databasePath)
            ? AppDataPaths.GetDatabasePath()
            : databasePath;

        services.AddDbContext<WakeUpDbContext>(options =>
        {
            options.UseSqlite($"Data Source={dbPath}", sqlite =>
            {
                sqlite.MigrationsAssembly(typeof(WakeUpDbContext).Assembly.FullName);
            });
        });

        services.AddScoped<IAlarmRepository, AlarmRepository>();
        services.AddScoped<IAlarmHistoryRepository, AlarmHistoryRepository>();
        services.AddScoped<ISettingsRepository, SettingsRepository>();

        services.AddSingleton<IConnectivityService, ConnectivityService>();
        services.AddHttpClient<IYouTubeMetadataService, YouTubeMetadataService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(6);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("WakeUpSmartAlarmByBipin/1.0");
        });

        return services;
    }

    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WakeUpDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }
}
