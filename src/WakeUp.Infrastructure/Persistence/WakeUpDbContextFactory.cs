using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace WakeUp.Infrastructure.Persistence;

public sealed class WakeUpDbContextFactory : IDesignTimeDbContextFactory<WakeUpDbContext>
{
    public WakeUpDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<WakeUpDbContext>();
        var dbPath = AppDataPaths.GetDatabasePath();
        optionsBuilder.UseSqlite($"Data Source={dbPath}");
        return new WakeUpDbContext(optionsBuilder.Options);
    }
}

public static class AppDataPaths
{
    public const string AppFolderName = "WakeUpByBipin";

    public static string GetAppDataDirectory()
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var path = Path.Combine(baseDir, AppFolderName);
        Directory.CreateDirectory(path);
        return path;
    }

    public static string GetDatabasePath()
    {
        return Path.Combine(GetAppDataDirectory(), "wakeup.db");
    }

    public static string GetLogsDirectory()
    {
        var path = Path.Combine(GetAppDataDirectory(), "logs");
        Directory.CreateDirectory(path);
        return path;
    }

    public static string GetWebView2UserDataDirectory()
    {
        var path = Path.Combine(GetAppDataDirectory(), "WebView2");
        Directory.CreateDirectory(path);
        return path;
    }
}
