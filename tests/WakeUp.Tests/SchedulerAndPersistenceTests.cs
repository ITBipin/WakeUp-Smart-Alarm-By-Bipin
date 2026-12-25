using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using WakeUp.Application.Interfaces;
using WakeUp.Application.Models;
using WakeUp.Application.Services;
using WakeUp.Core.Enums;
using WakeUp.Core.Exceptions;
using WakeUp.Core.Interfaces;
using WakeUp.Infrastructure.Persistence;
using WakeUp.Infrastructure.Repositories;

namespace WakeUp.Tests;

public class SchedulerAndPersistenceTests : IDisposable
{
    private readonly string _dbPath;
    private readonly FakeTimeProvider _time;
    private readonly ServiceProvider _provider;

    public SchedulerAndPersistenceTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"wakeup_test_{Guid.NewGuid():N}.db");
        _time = new FakeTimeProvider(new DateTimeOffset(2026, 6, 1, 6, 50, 0, TimeSpan.Zero));
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_time);
        services.AddDbContext<WakeUpDbContext>(opt => opt.UseSqlite($"Data Source={_dbPath}"));
        services.AddScoped<IAlarmRepository, AlarmRepository>();
        services.AddScoped<IAlarmHistoryRepository, AlarmHistoryRepository>();
        services.AddScoped<ISettingsRepository, SettingsRepository>();
        services.AddScoped<IAlarmService, AlarmService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddSingleton<AlarmSchedulerEngine>();

        _provider = services.BuildServiceProvider();
        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<WakeUpDbContext>().Database.Migrate();
    }

    [Fact]
    public async Task SaveAlarm_PersistsToSqliteAndComputesNextTrigger()
    {
        using var scope = _provider.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAlarmService>();

        var saved = await service.SaveAlarmAsync(new AlarmUpsertRequest(
            Id: null,
            Title: "Morning Workout",
            AlarmDate: new DateOnly(2026, 6, 1),
            AlarmTime: new TimeOnly(7, 0),
            YouTubeUrl: "https://youtu.be/dQw4w9WgXcQ",
            YouTubeVideoTitle: "Workout Track",
            YouTubeThumbnailUrl: null,
            Volume: 85,
            IsEnabled: true,
            RepeatType: RepeatType.Daily,
            CustomDays: Array.Empty<DayOfWeek>(),
            SnoozeDuration: 10));

        var fetched = await service.GetAllAlarmsAsync();
        Assert.Single(fetched);
        Assert.Equal("Morning Workout", fetched[0].Title);
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", fetched[0].YouTubeUrl);
        Assert.Equal(new DateTimeOffset(2026, 6, 1, 7, 0, 0, TimeSpan.Zero), saved.NextTriggerAt);
    }

    [Fact]
    public async Task SaveAlarm_InvalidYouTubeUrl_ThrowsDomainException()
    {
        using var scope = _provider.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAlarmService>();

        await Assert.ThrowsAsync<InvalidYouTubeUrlException>(() => service.SaveAlarmAsync(new AlarmUpsertRequest(
            Id: null,
            Title: "Bad URL",
            AlarmDate: new DateOnly(2026, 6, 1),
            AlarmTime: new TimeOnly(7, 0),
            YouTubeUrl: "https://example.com/not-youtube",
            YouTubeVideoTitle: null,
            YouTubeThumbnailUrl: null,
            Volume: 70,
            IsEnabled: true,
            RepeatType: RepeatType.Once,
            CustomDays: Array.Empty<DayOfWeek>(),
            SnoozeDuration: 5)));
    }

    [Fact]
    public async Task Scheduler_TriggersOnceAndPreventsDuplicates()
    {
        using var scope = _provider.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAlarmService>();
        var scheduler = _provider.GetRequiredService<AlarmSchedulerEngine>();

        await service.SaveAlarmAsync(new AlarmUpsertRequest(
            Id: null,
            Title: "Standup",
            AlarmDate: new DateOnly(2026, 6, 1),
            AlarmTime: new TimeOnly(7, 0),
            YouTubeUrl: null,
            YouTubeVideoTitle: null,
            YouTubeThumbnailUrl: null,
            Volume: 80,
            IsEnabled: true,
            RepeatType: RepeatType.Daily,
            CustomDays: Array.Empty<DayOfWeek>(),
            SnoozeDuration: 5));

        var triggeredEvents = new List<AlarmTriggerEventArgs>();
        scheduler.AlarmTriggered += (_, e) => triggeredEvents.Add(e);

        // Advance to exact alarm time
        _time.Advance(TimeSpan.FromMinutes(10));
        var firstPass = await scheduler.CheckAndTriggerDueAlarmsAsync("timer");
        var secondPass = await scheduler.CheckAndTriggerDueAlarmsAsync("timer");

        Assert.Single(firstPass);
        Assert.Empty(secondPass);
        Assert.Single(triggeredEvents);

        // Verify recurring alarm stayed enabled and advanced to tomorrow
        var all = await service.GetAllAlarmsAsync();
        Assert.True(all[0].IsEnabled);
        Assert.Equal(new DateTimeOffset(2026, 6, 2, 7, 0, 0, TimeSpan.Zero), all[0].NextTriggerAt);
    }

    [Fact]
    public async Task Scheduler_SnoozeTriggersAgainWithoutModifyingRecurringAlarm()
    {
        using var scope = _provider.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAlarmService>();
        var scheduler = _provider.GetRequiredService<AlarmSchedulerEngine>();

        await service.SaveAlarmAsync(new AlarmUpsertRequest(
            Id: null,
            Title: "Daily Music",
            AlarmDate: new DateOnly(2026, 6, 1),
            AlarmTime: new TimeOnly(7, 0),
            YouTubeUrl: "https://youtu.be/dQw4w9WgXcQ",
            YouTubeVideoTitle: "Morning Song",
            YouTubeThumbnailUrl: null,
            Volume: 75,
            IsEnabled: true,
            RepeatType: RepeatType.Daily,
            CustomDays: Array.Empty<DayOfWeek>(),
            SnoozeDuration: 10));

        _time.Advance(TimeSpan.FromMinutes(10)); // 07:00
        var due = await scheduler.CheckAndTriggerDueAlarmsAsync("timer");
        Assert.Single(due);

        var snooze = scheduler.ScheduleSnooze(due[0], overrideMinutes: 5);
        Assert.Equal(_time.GetUtcNow().AddMinutes(5), snooze.TriggerAtUtc);

        // 4 minutes later -> not yet due
        _time.Advance(TimeSpan.FromMinutes(4));
        Assert.Empty(await scheduler.CheckAndTriggerDueAlarmsAsync("timer"));

        // 1 more minute -> snooze rings!
        _time.Advance(TimeSpan.FromMinutes(1));
        var snoozeRing = await scheduler.CheckAndTriggerDueAlarmsAsync("timer");
        Assert.Single(snoozeRing);
        Assert.True(snoozeRing[0].IsSnooze);

        // Original recurring alarm is untouched and scheduled for tomorrow
        var alarm = (await service.GetAllAlarmsAsync()).Single();
        Assert.True(alarm.IsEnabled);
        Assert.Equal(new DateTimeOffset(2026, 6, 2, 7, 0, 0, TimeSpan.Zero), alarm.NextTriggerAt);
    }

    [Fact]
    public async Task Scheduler_DetectsMissedAlarmAfterWakeUp()
    {
        using var scope = _provider.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAlarmService>();
        var scheduler = _provider.GetRequiredService<AlarmSchedulerEngine>();

        await service.SaveAlarmAsync(new AlarmUpsertRequest(
            Id: null,
            Title: "Flight Check-in",
            AlarmDate: new DateOnly(2026, 6, 1),
            AlarmTime: new TimeOnly(7, 0),
            YouTubeUrl: null,
            YouTubeVideoTitle: null,
            YouTubeThumbnailUrl: null,
            Volume: 90,
            IsEnabled: true,
            RepeatType: RepeatType.Once,
            CustomDays: Array.Empty<DayOfWeek>(),
            SnoozeDuration: 10));

        var missed = new List<MissedAlarmInfo>();
        scheduler.MissedAlarmsDetected += (_, list) => missed.AddRange(list);

        // Simulate PC sleeping for 2 hours past the alarm
        _time.Advance(TimeSpan.FromHours(2));
        var triggered = await scheduler.CheckAndTriggerDueAlarmsAsync("resume");

        Assert.Empty(triggered);
        Assert.Single(missed);
        Assert.Equal("Flight Check-in", missed[0].Title);

        var history = await service.GetRecentHistoryAsync();
        Assert.Single(history);
        Assert.Equal(AlarmHistoryStatus.Missed, history[0].Status);

        // One-time missed alarm should now be disabled
        var alarm = (await service.GetAllAlarmsAsync()).Single();
        Assert.False(alarm.IsEnabled);
    }

    [Fact]
    public async Task Settings_PersistsAcrossScopes()
    {
        using (var scope = _provider.CreateScope())
        {
            var settingsService = scope.ServiceProvider.GetRequiredService<ISettingsService>();
            var defaults = await settingsService.GetSettingsAsync();
            Assert.Equal(AppTheme.Dark, defaults.Theme);

            defaults.Theme = AppTheme.Light;
            defaults.DefaultVolume = 65;
            defaults.DefaultSnoozeDuration = 15;
            defaults.TimeFormat = TimeFormatPreference.TwentyFourHour;
            await settingsService.SaveSettingsAsync(defaults);
        }

        using (var scope2 = _provider.CreateScope())
        {
            var settingsService = scope2.ServiceProvider.GetRequiredService<ISettingsService>();
            var reloaded = await settingsService.GetSettingsAsync();
            Assert.Equal(AppTheme.Light, reloaded.Theme);
            Assert.Equal(65, reloaded.DefaultVolume);
            Assert.Equal(15, reloaded.DefaultSnoozeDuration);
            Assert.Equal(TimeFormatPreference.TwentyFourHour, reloaded.TimeFormat);
        }
    }

    public void Dispose()
    {
        _provider.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch { }
    }
}
