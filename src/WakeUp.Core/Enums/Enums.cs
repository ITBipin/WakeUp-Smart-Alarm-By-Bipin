namespace WakeUp.Core.Enums;

public enum RepeatType
{
    Once = 0,
    Daily = 1,
    Weekdays = 2,
    Weekends = 3,
    Custom = 4
}

public enum AlarmHistoryStatus
{
    Triggered = 0,
    Stopped = 1,
    Snoozed = 2,
    Missed = 3,
    PlaybackFailed = 4,
    FallbackPlayed = 5
}

public enum AppTheme
{
    Dark = 0,
    Light = 1
}

public enum TimeFormatPreference
{
    TwelveHour = 0,
    TwentyFourHour = 1
}
