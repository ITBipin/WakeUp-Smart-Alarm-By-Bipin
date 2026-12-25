using WakeUp.Core.Entities;
using WakeUp.Core.Enums;

namespace WakeUp.Application.Models;

public sealed record AlarmTriggerEventArgs(
    Guid AlarmId,
    Guid HistoryId,
    string Title,
    string? YouTubeUrl,
    string? YouTubeVideoTitle,
    string? YouTubeThumbnailUrl,
    int Volume,
    int SnoozeDuration,
    DateTimeOffset ScheduledForUtc,
    DateTimeOffset TriggeredAtUtc,
    bool IsSnooze);

public sealed record MissedAlarmInfo(
    Guid AlarmId,
    string Title,
    DateTimeOffset ScheduledForUtc);

public sealed record AlarmUpsertRequest(
    Guid? Id,
    string Title,
    DateOnly AlarmDate,
    TimeOnly AlarmTime,
    string? YouTubeUrl,
    string? YouTubeVideoTitle,
    string? YouTubeThumbnailUrl,
    int Volume,
    bool IsEnabled,
    RepeatType RepeatType,
    IReadOnlyCollection<DayOfWeek> CustomDays,
    int SnoozeDuration);

public sealed record ActiveSnoozeEntry(
    Guid Id,
    Guid AlarmId,
    string Title,
    string? YouTubeUrl,
    string? YouTubeVideoTitle,
    string? YouTubeThumbnailUrl,
    int Volume,
    int SnoozeDuration,
    DateTimeOffset TriggerAtUtc);
