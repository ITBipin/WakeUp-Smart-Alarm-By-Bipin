using WakeUp.Core.Enums;

namespace WakeUp.Core.Entities;

public class ApplicationSettings
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public bool StartupEnabled { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public int DefaultVolume { get; set; } = 80;
    public int DefaultSnoozeDuration { get; set; } = 10;
    public TimeFormatPreference TimeFormat { get; set; } = TimeFormatPreference.TwelveHour;
    public string DefaultAlarmSound { get; set; } = "ClassicChime";
    public bool YouTubeAutoplayEnabled { get; set; } = true;
    public bool UseFallbackOnFailure { get; set; } = true;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
