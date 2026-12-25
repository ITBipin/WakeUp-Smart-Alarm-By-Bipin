using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WakeUp.App.ViewModels;
using WakeUp.App.Views;
using WakeUp.Application.Interfaces;
using WakeUp.Application.Models;
using WakeUp.Core.Enums;
using WakeUp.Core.Interfaces;

namespace WakeUp.App.Services;

/// <summary>
/// Connects AlarmSchedulerEngine events to the full-screen ringing UI, Windows Toast notifications,
/// fallback sound service, and history persistence.
/// </summary>
public sealed class AlarmCoordinatorService : IDisposable
{
    private readonly IAlarmScheduler _scheduler;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IFallbackSoundService _fallbackSound;
    private readonly IConnectivityService _connectivity;
    private readonly INotificationService _notificationService;
    private readonly ILogger<AlarmCoordinatorService> _logger;
    private readonly List<AlarmRingingWindow> _activeWindows = new();

    public AlarmCoordinatorService(
        IAlarmScheduler scheduler,
        IServiceScopeFactory scopeFactory,
        IFallbackSoundService fallbackSound,
        IConnectivityService connectivity,
        INotificationService notificationService,
        ILogger<AlarmCoordinatorService> logger)
    {
        _scheduler = scheduler;
        _scopeFactory = scopeFactory;
        _fallbackSound = fallbackSound;
        _connectivity = connectivity;
        _notificationService = notificationService;
        _logger = logger;
    }

    public void Start()
    {
        _scheduler.AlarmTriggered += OnAlarmTriggered;
        _scheduler.MissedAlarmsDetected += OnMissedAlarmsDetected;
    }

    private void OnAlarmTriggered(object? sender, AlarmTriggerEventArgs trigger)
    {
        _notificationService.ShowAlarmNotification(trigger.AlarmId, trigger.Title, trigger.YouTubeVideoTitle);

        System.Windows.Application.Current?.Dispatcher.InvokeAsync(async () =>
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var settingsService = scope.ServiceProvider.GetRequiredService<ISettingsService>();
                var settings = await settingsService.GetSettingsAsync();

                var vm = new AlarmRingingViewModel(trigger, settings.TimeFormat);
                var window = new AlarmRingingWindow(
                    vm,
                    _fallbackSound,
                    _connectivity,
                    settings.DefaultAlarmSound,
                    settings.UseFallbackOnFailure,
                    settings.YouTubeAutoplayEnabled);

                window.Stopped += async (_, usedFallback) =>
                {
                    _activeWindows.Remove(window);
                    await UpdateHistoryAsync(
                        trigger.HistoryId,
                        usedFallback ? AlarmHistoryStatus.FallbackPlayed : AlarmHistoryStatus.Stopped,
                        DateTimeOffset.UtcNow,
                        usedFallback ? "Stopped (fallback alarm sound played)" : "Stopped by user");
                };

                window.Snoozed += async (_, customMinutes) =>
                {
                    _activeWindows.Remove(window);
                    var snoozeEntry = _scheduler.ScheduleSnooze(trigger, customMinutes);
                    await UpdateHistoryAsync(
                        trigger.HistoryId,
                        AlarmHistoryStatus.Snoozed,
                        DateTimeOffset.UtcNow,
                        $"Snoozed for {snoozeEntry.SnoozeDuration} minutes");
                };

                _activeWindows.Add(window);
                window.Show();
                window.Activate();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to open AlarmRingingWindow for alarm {AlarmId}", trigger.AlarmId);
            }
        });
    }

    private void OnMissedAlarmsDetected(object? sender, IReadOnlyList<MissedAlarmInfo> missed)
    {
        if (missed.Count == 0) return;
        _notificationService.ShowMissedAlarmsNotification(missed.Select(m => m.Title).ToList());
    }

    private async Task UpdateHistoryAsync(Guid historyId, AlarmHistoryStatus status, DateTimeOffset stoppedAt, string notes)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var alarmService = scope.ServiceProvider.GetRequiredService<IAlarmService>();
            await alarmService.RecordHistoryStatusAsync(historyId, status, stoppedAt, notes);
            _scheduler.NotifyAlarmsModified();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not update alarm history {HistoryId} to {Status}", historyId, status);
        }
    }

    public void Dispose()
    {
        _scheduler.AlarmTriggered -= OnAlarmTriggered;
        _scheduler.MissedAlarmsDetected -= OnMissedAlarmsDetected;
    }
}
