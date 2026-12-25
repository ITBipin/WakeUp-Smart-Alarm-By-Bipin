using WakeUp.Application.Models;
using WakeUp.Core.Entities;
using WakeUp.Core.Enums;

namespace WakeUp.Application.Interfaces;

public interface IAlarmService
{
    Task<IReadOnlyList<Alarm>> GetAllAlarmsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Alarm>> GetTodayAlarmsAsync(CancellationToken cancellationToken = default);
    Task<Alarm?> GetNextUpcomingAlarmAsync(CancellationToken cancellationToken = default);
    Task<int> GetActiveAlarmCountAsync(CancellationToken cancellationToken = default);
    Task<Alarm> SaveAlarmAsync(AlarmUpsertRequest request, CancellationToken cancellationToken = default);
    Task<Alarm> ToggleAlarmAsync(Guid id, bool isEnabled, CancellationToken cancellationToken = default);
    Task DeleteAlarmAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AlarmHistory>> GetRecentHistoryAsync(int count = 50, CancellationToken cancellationToken = default);
    Task ClearHistoryAsync(CancellationToken cancellationToken = default);
    Task RecordHistoryStatusAsync(Guid historyId, AlarmHistoryStatus status, DateTimeOffset? stoppedAt = null, string? notes = null, CancellationToken cancellationToken = default);
}

public interface ISettingsService
{
    Task<ApplicationSettings> GetSettingsAsync(CancellationToken cancellationToken = default);
    Task<ApplicationSettings> SaveSettingsAsync(ApplicationSettings settings, CancellationToken cancellationToken = default);
}

public interface IAlarmScheduler
{
    event EventHandler<AlarmTriggerEventArgs>? AlarmTriggered;
    event EventHandler<IReadOnlyList<MissedAlarmInfo>>? MissedAlarmsDetected;
    event EventHandler? ScheduleChanged;

    bool IsRunning { get; }
    IReadOnlyCollection<ActiveSnoozeEntry> ActiveSnoozes { get; }

    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
    Task EvaluateNowAsync(string reason = "manual", CancellationToken cancellationToken = default);
    Task RecalculateAfterSystemResumeAsync(string reason = "resume", CancellationToken cancellationToken = default);
    void NotifyAlarmsModified();
    ActiveSnoozeEntry ScheduleSnooze(AlarmTriggerEventArgs triggeredAlarm, int? overrideMinutes = null);
    void CancelSnoozesForAlarm(Guid alarmId);
    Task<IReadOnlyList<AlarmTriggerEventArgs>> CheckAndTriggerDueAlarmsAsync(string reason = "poll", CancellationToken cancellationToken = default);
}
