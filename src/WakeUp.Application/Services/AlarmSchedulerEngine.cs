using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WakeUp.Application.Interfaces;
using WakeUp.Application.Models;
using WakeUp.Core.Entities;
using WakeUp.Core.Enums;
using WakeUp.Core.Interfaces;
using WakeUp.Core.Utilities;

namespace WakeUp.Application.Services;

/// <summary>
/// Reliable wall-clock alarm scheduler engine using UTC timestamps, a cancellable loop,
/// persistent SQLite state, missed-alarm recovery, snooze queue, and duplicate-trigger prevention.
/// Does NOT rely on WPF DispatcherTimer.
/// </summary>
public sealed class AlarmSchedulerEngine : IAlarmScheduler, IDisposable
{
    public static readonly TimeSpan TriggerGraceWindow = TimeSpan.FromSeconds(90);
    public static readonly TimeSpan MissedWindowMaxAge = TimeSpan.FromHours(24);
    private static readonly TimeSpan MaxPollInterval = TimeSpan.FromSeconds(10);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AlarmSchedulerEngine> _logger;

    private readonly SemaphoreSlim _evalLock = new(1, 1);
    private readonly ConcurrentDictionary<string, byte> _triggeredKeys = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Guid, ActiveSnoozeEntry> _snoozes = new();

    private CancellationTokenSource? _loopCts;
    private CancellationTokenSource _wakeSignal = new();
    private readonly object _wakeLock = new();
    private Task? _loopTask;
    private bool _isRunning;
    private bool _disposed;

    public event EventHandler<AlarmTriggerEventArgs>? AlarmTriggered;
    public event EventHandler<IReadOnlyList<MissedAlarmInfo>>? MissedAlarmsDetected;
    public event EventHandler? ScheduleChanged;

    public bool IsRunning => _isRunning;

    public IReadOnlyCollection<ActiveSnoozeEntry> ActiveSnoozes => _snoozes.Values.ToList();

    public AlarmSchedulerEngine(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<AlarmSchedulerEngine> logger)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_isRunning) return;

        _loopCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _isRunning = true;

        _logger.LogInformation("AlarmSchedulerEngine starting.");

        // Immediate startup evaluation catches missed or currently due alarms.
        await EvaluateNowAsync("startup", _loopCts.Token);

        _loopTask = Task.Run(() => RunLoopAsync(_loopCts.Token), CancellationToken.None);
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (!_isRunning) return;

        _isRunning = false;
        _logger.LogInformation("AlarmSchedulerEngine stopping.");

        if (_loopCts is not null)
        {
            await _loopCts.CancelAsync();
            PulseWakeSignal();
        }

        if (_loopTask is not null)
        {
            try
            {
                await _loopTask.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            }
            catch (Exception ex) when (ex is OperationCanceledException or TimeoutException)
            {
                _logger.LogWarning("AlarmSchedulerEngine stop timed out or was cancelled.");
            }
        }

        _loopCts?.Dispose();
        _loopCts = null;
        _loopTask = null;
    }

    public async Task EvaluateNowAsync(string reason = "manual", CancellationToken cancellationToken = default)
    {
        await CheckAndTriggerDueAlarmsAsync(reason, cancellationToken);
        PulseWakeSignal();
    }

    public async Task RecalculateAfterSystemResumeAsync(string reason = "resume", CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Recalculating alarm schedules after event: {Reason}", reason);
        await CheckAndTriggerDueAlarmsAsync(reason, cancellationToken);
        ScheduleChanged?.Invoke(this, EventArgs.Empty);
        PulseWakeSignal();
    }

    public void NotifyAlarmsModified()
    {
        ScheduleChanged?.Invoke(this, EventArgs.Empty);
        PulseWakeSignal();
    }

    public ActiveSnoozeEntry ScheduleSnooze(AlarmTriggerEventArgs triggeredAlarm, int? overrideMinutes = null)
    {
        var minutes = overrideMinutes ?? triggeredAlarm.SnoozeDuration;
        if (minutes < 1) minutes = 1;
        if (minutes > 120) minutes = 120;

        var triggerAt = _timeProvider.GetUtcNow().AddMinutes(minutes);
        var entry = new ActiveSnoozeEntry(
            Id: Guid.NewGuid(),
            AlarmId: triggeredAlarm.AlarmId,
            Title: triggeredAlarm.Title,
            YouTubeUrl: triggeredAlarm.YouTubeUrl,
            YouTubeVideoTitle: triggeredAlarm.YouTubeVideoTitle,
            YouTubeThumbnailUrl: triggeredAlarm.YouTubeThumbnailUrl,
            Volume: triggeredAlarm.Volume,
            SnoozeDuration: minutes,
            TriggerAtUtc: triggerAt);

        _snoozes[entry.Id] = entry;
        _logger.LogInformation("Snoozed alarm {AlarmId} ({Title}) for {Minutes}m -> {TriggerAtUtc}",
            entry.AlarmId, entry.Title, minutes, entry.TriggerAtUtc);

        ScheduleChanged?.Invoke(this, EventArgs.Empty);
        PulseWakeSignal();
        return entry;
    }

    public void CancelSnoozesForAlarm(Guid alarmId)
    {
        var removed = false;
        foreach (var kvp in _snoozes)
        {
            if (kvp.Value.AlarmId == alarmId && _snoozes.TryRemove(kvp.Key, out _))
                removed = true;
        }

        if (removed)
        {
            ScheduleChanged?.Invoke(this, EventArgs.Empty);
            PulseWakeSignal();
        }
    }

    public async Task<IReadOnlyList<AlarmTriggerEventArgs>> CheckAndTriggerDueAlarmsAsync(
        string reason = "poll",
        CancellationToken cancellationToken = default)
    {
        var triggered = new List<AlarmTriggerEventArgs>();
        var missed = new List<MissedAlarmInfo>();

        await _evalLock.WaitAsync(cancellationToken);
        try
        {
            var now = _timeProvider.GetUtcNow();
            var tz = _timeProvider.LocalTimeZone;

            using var scope = _scopeFactory.CreateScope();
            var alarmRepo = scope.ServiceProvider.GetRequiredService<IAlarmRepository>();
            var historyRepo = scope.ServiceProvider.GetRequiredService<IAlarmHistoryRepository>();

            // 1. Check due snoozes first (independent of recurring alarm rows).
            foreach (var snooze in _snoozes.Values.ToList())
            {
                if (now >= snooze.TriggerAtUtc)
                {
                    if (!_snoozes.TryRemove(snooze.Id, out _))
                        continue;

                    var dedupeKey = $"snooze:{snooze.Id:N}";
                    if (!_triggeredKeys.TryAdd(dedupeKey, 0))
                        continue;

                    var history = new AlarmHistory
                    {
                        Id = Guid.NewGuid(),
                        AlarmId = snooze.AlarmId,
                        AlarmTitleSnapshot = snooze.Title,
                        YouTubeVideoTitleSnapshot = snooze.YouTubeVideoTitle,
                        TriggeredAt = now,
                        Status = AlarmHistoryStatus.Triggered,
                        Notes = "Snoozed alarm triggered"
                    };

                    try
                    {
                        await historyRepo.AddAsync(history, cancellationToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Could not persist snooze history for alarm {AlarmId}", snooze.AlarmId);
                    }

                    var args = new AlarmTriggerEventArgs(
                        AlarmId: snooze.AlarmId,
                        HistoryId: history.Id,
                        Title: snooze.Title,
                        YouTubeUrl: snooze.YouTubeUrl,
                        YouTubeVideoTitle: snooze.YouTubeVideoTitle,
                        YouTubeThumbnailUrl: snooze.YouTubeThumbnailUrl,
                        Volume: snooze.Volume,
                        SnoozeDuration: snooze.SnoozeDuration,
                        ScheduledForUtc: snooze.TriggerAtUtc,
                        TriggeredAtUtc: now,
                        IsSnooze: true);

                    triggered.Add(args);
                }
            }

            // 2. Check persisted enabled alarms.
            var enabledAlarms = await alarmRepo.GetEnabledAsync(cancellationToken);
            foreach (var alarm in enabledAlarms)
            {
                var scheduledUtc = alarm.NextTriggerAt?.ToUniversalTime()
                    ?? AlarmScheduleCalculator.CalculateNextOccurrence(alarm, now.AddMinutes(-1), tz, inclusiveOfReference: true);

                // If timezone changed, recompute recurring alarms relative to their current local rule when not overdue.
                if (reason is "timechange" or "resume" or "startup")
                {
                    if (scheduledUtc is null || scheduledUtc > now)
                    {
                        var recalculated = AlarmScheduleCalculator.CalculateNextOccurrence(alarm, now, tz);
                        if (recalculated != alarm.NextTriggerAt)
                        {
                            alarm.NextTriggerAt = recalculated;
                            alarm.UpdatedAt = now;
                            await alarmRepo.UpdateAsync(alarm, cancellationToken);
                        }
                        continue;
                    }
                }

                if (scheduledUtc is null)
                    continue;

                var age = now - scheduledUtc.Value;
                if (age < TimeSpan.Zero)
                    continue; // Not due yet.

                var occurrenceKey = $"{alarm.Id:N}:{scheduledUtc.Value:yyyyMMddHHmm}";

                // Prevent duplicate triggers for the same minute occurrence.
                if (_triggeredKeys.ContainsKey(occurrenceKey) ||
                    (alarm.LastTriggeredAt.HasValue &&
                     Math.Abs((alarm.LastTriggeredAt.Value - scheduledUtc.Value).TotalSeconds) < 60))
                {
                    await AdvanceAlarmAfterHandlingAsync(alarm, scheduledUtc.Value, now, tz, alarmRepo, cancellationToken);
                    continue;
                }

                if (age <= TriggerGraceWindow)
                {
                    if (!_triggeredKeys.TryAdd(occurrenceKey, 0))
                        continue;

                    alarm.LastTriggeredAt = now;
                    await AdvanceAlarmAfterHandlingAsync(alarm, scheduledUtc.Value, now, tz, alarmRepo, cancellationToken);

                    var history = new AlarmHistory
                    {
                        Id = Guid.NewGuid(),
                        AlarmId = alarm.Id,
                        AlarmTitleSnapshot = alarm.Title,
                        YouTubeVideoTitleSnapshot = alarm.YouTubeVideoTitle,
                        TriggeredAt = now,
                        Status = AlarmHistoryStatus.Triggered,
                        Notes = $"Triggered ({reason})"
                    };
                    await historyRepo.AddAsync(history, cancellationToken);

                    triggered.Add(new AlarmTriggerEventArgs(
                        AlarmId: alarm.Id,
                        HistoryId: history.Id,
                        Title: alarm.Title,
                        YouTubeUrl: alarm.YouTubeUrl,
                        YouTubeVideoTitle: alarm.YouTubeVideoTitle,
                        YouTubeThumbnailUrl: alarm.YouTubeThumbnailUrl,
                        Volume: alarm.Volume,
                        SnoozeDuration: alarm.SnoozeDuration,
                        ScheduledForUtc: scheduledUtc.Value,
                        TriggeredAtUtc: now,
                        IsSnooze: false));

                    _logger.LogInformation("Alarm {AlarmId} ({Title}) triggered for scheduled {ScheduledUtc}",
                        alarm.Id, alarm.Title, scheduledUtc.Value);
                }
                else
                {
                    // Alarm is overdue past the grace window -> record missed alarm.
                    _triggeredKeys.TryAdd(occurrenceKey, 0);
                    alarm.LastTriggeredAt = scheduledUtc.Value;
                    await AdvanceAlarmAfterHandlingAsync(alarm, scheduledUtc.Value, now, tz, alarmRepo, cancellationToken);

                    if (age <= MissedWindowMaxAge)
                    {
                        var history = new AlarmHistory
                        {
                            Id = Guid.NewGuid(),
                            AlarmId = alarm.Id,
                            AlarmTitleSnapshot = alarm.Title,
                            YouTubeVideoTitleSnapshot = alarm.YouTubeVideoTitle,
                            TriggeredAt = scheduledUtc.Value,
                            StoppedAt = now,
                            Status = AlarmHistoryStatus.Missed,
                            Notes = $"Missed while app was closed or asleep (detected on {reason})"
                        };
                        await historyRepo.AddAsync(history, cancellationToken);
                        missed.Add(new MissedAlarmInfo(alarm.Id, alarm.Title, scheduledUtc.Value));

                        _logger.LogWarning("Missed alarm detected: {AlarmId} ({Title}) scheduled for {ScheduledUtc}",
                            alarm.Id, alarm.Title, scheduledUtc.Value);
                    }
                }
            }

            PruneOldTriggeredKeys();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during alarm evaluation ({Reason}).", reason);
        }
        finally
        {
            _evalLock.Release();
        }

        // Raise events outside the semaphore to avoid re-entrancy deadlocks.
        foreach (var item in triggered)
        {
            AlarmTriggered?.Invoke(this, item);
        }

        if (missed.Count > 0)
        {
            MissedAlarmsDetected?.Invoke(this, missed);
        }

        if (triggered.Count > 0 || missed.Count > 0)
        {
            ScheduleChanged?.Invoke(this, EventArgs.Empty);
        }

        return triggered;
    }

    private static async Task AdvanceAlarmAfterHandlingAsync(
        Alarm alarm,
        DateTimeOffset handledOccurrenceUtc,
        DateTimeOffset now,
        TimeZoneInfo tz,
        IAlarmRepository alarmRepo,
        CancellationToken cancellationToken)
    {
        if (alarm.RepeatType == RepeatType.Once)
        {
            alarm.IsEnabled = false;
            alarm.NextTriggerAt = null;
        }
        else
        {
            var reference = handledOccurrenceUtc > now ? handledOccurrenceUtc : now;
            alarm.NextTriggerAt = AlarmScheduleCalculator.CalculateNextOccurrence(alarm, reference, tz);
        }

        alarm.UpdatedAt = now;
        await alarmRepo.UpdateAsync(alarm, cancellationToken);
    }

    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var delay = await ComputeNextWaitAsync(cancellationToken);
                CancellationToken wakeToken;
                lock (_wakeLock)
                {
                    wakeToken = _wakeSignal.Token;
                }

                using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, wakeToken);
                try
                {
                    await Task.Delay(delay, _timeProvider, linked.Token);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    // Woken early because alarms or snoozes changed.
                }

                if (!cancellationToken.IsCancellationRequested)
                {
                    await CheckAndTriggerDueAlarmsAsync("timer", cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error in AlarmSchedulerEngine background loop.");
                await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
            }
        }
    }

    private async Task<TimeSpan> ComputeNextWaitAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        DateTimeOffset? earliest = null;

        foreach (var snooze in _snoozes.Values)
        {
            if (earliest is null || snooze.TriggerAtUtc < earliest)
                earliest = snooze.TriggerAtUtc;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var alarmRepo = scope.ServiceProvider.GetRequiredService<IAlarmRepository>();
            var enabled = await alarmRepo.GetEnabledAsync(cancellationToken);
            foreach (var alarm in enabled)
            {
                if (alarm.NextTriggerAt.HasValue && (earliest is null || alarm.NextTriggerAt.Value < earliest))
                    earliest = alarm.NextTriggerAt.Value;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to compute next wake interval; using default interval.");
        }

        if (earliest is null)
            return MaxPollInterval;

        var diff = earliest.Value - now;
        if (diff <= TimeSpan.Zero)
            return TimeSpan.FromMilliseconds(250);

        return diff < MaxPollInterval ? diff : MaxPollInterval;
    }

    private void PulseWakeSignal()
    {
        CancellationTokenSource old;
        lock (_wakeLock)
        {
            old = _wakeSignal;
            _wakeSignal = new CancellationTokenSource();
        }
        old.Cancel();
        old.Dispose();
    }

    private void PruneOldTriggeredKeys()
    {
        if (_triggeredKeys.Count > 500)
        {
            _triggeredKeys.Clear();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _loopCts?.Cancel();
        _loopCts?.Dispose();
        _wakeSignal.Cancel();
        _wakeSignal.Dispose();
        _evalLock.Dispose();
    }
}
