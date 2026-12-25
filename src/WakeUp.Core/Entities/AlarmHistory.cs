using WakeUp.Core.Enums;

namespace WakeUp.Core.Entities;

public class AlarmHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? AlarmId { get; set; }
    public string AlarmTitleSnapshot { get; set; } = string.Empty;
    public string? YouTubeVideoTitleSnapshot { get; set; }
    public DateTimeOffset TriggeredAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? StoppedAt { get; set; }
    public AlarmHistoryStatus Status { get; set; } = AlarmHistoryStatus.Triggered;
    public string? Notes { get; set; }

    public Alarm? Alarm { get; set; }
}
