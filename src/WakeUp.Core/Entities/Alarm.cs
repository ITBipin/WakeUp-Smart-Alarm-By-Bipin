using WakeUp.Core.Enums;

namespace WakeUp.Core.Entities;

public class Alarm
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "Alarm";
    public DateOnly AlarmDate { get; set; } = DateOnly.FromDateTime(DateTime.Now);
    public TimeOnly AlarmTime { get; set; } = new(7, 0);
    public string? YouTubeUrl { get; set; }
    public string? YouTubeVideoTitle { get; set; }
    public string? YouTubeThumbnailUrl { get; set; }
    public int Volume { get; set; } = 80;
    public bool IsEnabled { get; set; } = true;
    public RepeatType RepeatType { get; set; } = RepeatType.Once;
    public string RepeatDays { get; set; } = string.Empty;
    public int SnoozeDuration { get; set; } = 10;
    public DateTimeOffset? LastTriggeredAt { get; set; }
    public DateTimeOffset? NextTriggerAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<AlarmHistory> HistoryEntries { get; set; } = new List<AlarmHistory>();
}
