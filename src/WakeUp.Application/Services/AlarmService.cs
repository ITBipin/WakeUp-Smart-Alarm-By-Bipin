using Microsoft.Extensions.Logging;
using WakeUp.Application.Interfaces;
using WakeUp.Application.Models;
using WakeUp.Core.Entities;
using WakeUp.Core.Enums;
using WakeUp.Core.Exceptions;
using WakeUp.Core.Interfaces;
using WakeUp.Core.Utilities;

namespace WakeUp.Application.Services;

public sealed class AlarmService : IAlarmService
{
    private readonly IAlarmRepository _alarmRepository;
    private readonly IAlarmHistoryRepository _historyRepository;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AlarmService> _logger;

    public AlarmService(
        IAlarmRepository alarmRepository,
        IAlarmHistoryRepository historyRepository,
        TimeProvider timeProvider,
        ILogger<AlarmService> logger)
    {
        _alarmRepository = alarmRepository;
        _historyRepository = historyRepository;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<IReadOnlyList<Alarm>> GetAllAlarmsAsync(CancellationToken cancellationToken = default)
    {
        var alarms = await _alarmRepository.GetAllAsync(cancellationToken);
        return alarms
            .OrderByDescending(a => a.IsEnabled)
            .ThenBy(a => a.NextTriggerAt ?? DateTimeOffset.MaxValue)
            .ThenBy(a => a.AlarmTime)
            .ToList();
    }

    public async Task<IReadOnlyList<Alarm>> GetTodayAlarmsAsync(CancellationToken cancellationToken = default)
    {
        var tz = _timeProvider.LocalTimeZone;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), tz).DateTime);
        var alarms = await _alarmRepository.GetAllAsync(cancellationToken);
        return alarms
            .Where(a => AlarmScheduleCalculator.IsScheduledForDate(a, today))
            .OrderBy(a => a.AlarmTime)
            .ToList();
    }

    public async Task<Alarm?> GetNextUpcomingAlarmAsync(CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow();
        var tz = _timeProvider.LocalTimeZone;
        var enabled = await _alarmRepository.GetEnabledAsync(cancellationToken);

        return enabled
            .Select(a => new
            {
                Alarm = a,
                Next = a.NextTriggerAt is not null && a.NextTriggerAt > now
                    ? a.NextTriggerAt
                    : AlarmScheduleCalculator.CalculateNextOccurrence(a, now, tz)
            })
            .Where(x => x.Next is not null)
            .OrderBy(x => x.Next)
            .Select(x =>
            {
                x.Alarm.NextTriggerAt = x.Next;
                return x.Alarm;
            })
            .FirstOrDefault();
    }

    public async Task<int> GetActiveAlarmCountAsync(CancellationToken cancellationToken = default)
    {
        var enabled = await _alarmRepository.GetEnabledAsync(cancellationToken);
        return enabled.Count;
    }

    public async Task<Alarm> SaveAlarmAsync(AlarmUpsertRequest request, CancellationToken cancellationToken = default)
    {
        var title = string.IsNullOrWhiteSpace(request.Title) ? "Alarm" : request.Title.Trim();
        if (title.Length > 200)
            throw new InvalidAlarmException("Alarm title cannot exceed 200 characters.");

        if (request.Volume is < 0 or > 100)
            throw new InvalidAlarmException("Alarm volume must be between 0 and 100.");

        if (request.SnoozeDuration is < 1 or > 120)
            throw new InvalidAlarmException("Snooze duration must be between 1 and 120 minutes.");

        string? normalizedUrl = null;
        string? thumbnailUrl = request.YouTubeThumbnailUrl;
        if (!string.IsNullOrWhiteSpace(request.YouTubeUrl))
        {
            var validation = YouTubeUrlParser.Validate(request.YouTubeUrl);
            if (!validation.IsValid)
                throw new InvalidYouTubeUrlException(validation.ErrorMessage ?? "Invalid YouTube URL.");

            normalizedUrl = validation.CanonicalUrl;
            thumbnailUrl ??= validation.ThumbnailUrl;
        }

        if (request.RepeatType == RepeatType.Custom && (request.CustomDays is null || request.CustomDays.Count == 0))
            throw new InvalidAlarmException("Select at least one weekday for a custom repeat schedule.");

        var repeatDays = request.RepeatType == RepeatType.Custom
            ? RepeatDaysHelper.Serialize(request.CustomDays)
            : string.Empty;

        var now = _timeProvider.GetUtcNow();
        var tz = _timeProvider.LocalTimeZone;

        Alarm entity;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await _alarmRepository.GetByIdAsync(request.Id.Value, cancellationToken)
                ?? throw new InvalidAlarmException("The alarm could not be found.");

            entity.Title = title;
            entity.AlarmDate = request.AlarmDate;
            entity.AlarmTime = request.AlarmTime;
            entity.YouTubeUrl = normalizedUrl;
            entity.YouTubeVideoTitle = string.IsNullOrWhiteSpace(request.YouTubeVideoTitle) ? null : request.YouTubeVideoTitle.Trim();
            entity.YouTubeThumbnailUrl = thumbnailUrl;
            entity.Volume = request.Volume;
            entity.IsEnabled = request.IsEnabled;
            entity.RepeatType = request.RepeatType;
            entity.RepeatDays = repeatDays;
            entity.SnoozeDuration = request.SnoozeDuration;
            entity.UpdatedAt = now;
            entity.NextTriggerAt = AlarmScheduleCalculator.CalculateNextOccurrence(entity, now, tz);

            await _alarmRepository.UpdateAsync(entity, cancellationToken);
            _logger.LogInformation("Updated alarm {AlarmId} ({Title}), next trigger at {NextTriggerAt}", entity.Id, entity.Title, entity.NextTriggerAt);
        }
        else
        {
            entity = new Alarm
            {
                Id = Guid.NewGuid(),
                Title = title,
                AlarmDate = request.AlarmDate,
                AlarmTime = request.AlarmTime,
                YouTubeUrl = normalizedUrl,
                YouTubeVideoTitle = string.IsNullOrWhiteSpace(request.YouTubeVideoTitle) ? null : request.YouTubeVideoTitle.Trim(),
                YouTubeThumbnailUrl = thumbnailUrl,
                Volume = request.Volume,
                IsEnabled = request.IsEnabled,
                RepeatType = request.RepeatType,
                RepeatDays = repeatDays,
                SnoozeDuration = request.SnoozeDuration,
                CreatedAt = now,
                UpdatedAt = now
            };
            entity.NextTriggerAt = AlarmScheduleCalculator.CalculateNextOccurrence(entity, now, tz);

            await _alarmRepository.AddAsync(entity, cancellationToken);
            _logger.LogInformation("Created alarm {AlarmId} ({Title}), next trigger at {NextTriggerAt}", entity.Id, entity.Title, entity.NextTriggerAt);
        }

        return entity;
    }

    public async Task<Alarm> ToggleAlarmAsync(Guid id, bool isEnabled, CancellationToken cancellationToken = default)
    {
        var entity = await _alarmRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new InvalidAlarmException("The alarm could not be found.");

        var now = _timeProvider.GetUtcNow();
        var tz = _timeProvider.LocalTimeZone;

        entity.IsEnabled = isEnabled;
        entity.UpdatedAt = now;

        // If re-enabling a past one-time alarm, bump date to today or tomorrow so it actually rings next.
        if (isEnabled && entity.RepeatType == RepeatType.Once)
        {
            var next = AlarmScheduleCalculator.CalculateNextOccurrence(entity, now, tz);
            if (next is null)
            {
                var localNow = TimeZoneInfo.ConvertTime(now, tz);
                var today = DateOnly.FromDateTime(localNow.DateTime);
                var nowTime = TimeOnly.FromDateTime(localNow.DateTime);
                entity.AlarmDate = entity.AlarmTime > nowTime ? today : today.AddDays(1);
            }
        }

        entity.NextTriggerAt = AlarmScheduleCalculator.CalculateNextOccurrence(entity, now, tz);
        await _alarmRepository.UpdateAsync(entity, cancellationToken);
        _logger.LogInformation("Toggled alarm {AlarmId} enabled={IsEnabled}, next={NextTriggerAt}", entity.Id, isEnabled, entity.NextTriggerAt);
        return entity;
    }

    public async Task DeleteAlarmAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _alarmRepository.DeleteAsync(id, cancellationToken);
        _logger.LogInformation("Deleted alarm {AlarmId}", id);
    }

    public Task<IReadOnlyList<AlarmHistory>> GetRecentHistoryAsync(int count = 50, CancellationToken cancellationToken = default)
        => _historyRepository.GetRecentAsync(count, cancellationToken);

    public Task ClearHistoryAsync(CancellationToken cancellationToken = default)
        => _historyRepository.ClearAllAsync(cancellationToken);

    public async Task RecordHistoryStatusAsync(
        Guid historyId,
        AlarmHistoryStatus status,
        DateTimeOffset? stoppedAt = null,
        string? notes = null,
        CancellationToken cancellationToken = default)
    {
        var entry = await _historyRepository.GetByIdAsync(historyId, cancellationToken);
        if (entry is null) return;

        entry.Status = status;
        if (stoppedAt.HasValue)
            entry.StoppedAt = stoppedAt.Value;
        if (!string.IsNullOrWhiteSpace(notes))
            entry.Notes = notes;

        await _historyRepository.UpdateAsync(entry, cancellationToken);
    }
}
