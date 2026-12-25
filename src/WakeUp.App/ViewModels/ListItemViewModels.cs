using CommunityToolkit.Mvvm.ComponentModel;
using WakeUp.Core.Entities;
using WakeUp.Core.Enums;
using WakeUp.Core.Utilities;

namespace WakeUp.App.ViewModels;

public sealed partial class AlarmItemViewModel : ObservableObject
{
    public Alarm Model { get; }

    public Guid Id => Model.Id;
    public string Title => Model.Title;
    public string? YouTubeUrl => Model.YouTubeUrl;
    public string SongDisplay => string.IsNullOrWhiteSpace(Model.YouTubeVideoTitle)
        ? (string.IsNullOrWhiteSpace(Model.YouTubeUrl) ? "Built-in Fallback Chime" : "YouTube Video")
        : Model.YouTubeVideoTitle;
    public string? ThumbnailUrl => Model.YouTubeThumbnailUrl;
    public int Volume => Model.Volume;
    public int SnoozeDuration => Model.SnoozeDuration;
    public RepeatType RepeatType => Model.RepeatType;
    public string RepeatDisplay => RepeatDaysHelper.FormatDisplay(Model.RepeatType, Model.RepeatDays);
    public bool HasYouTube => !string.IsNullOrWhiteSpace(Model.YouTubeUrl);

    [ObservableProperty]
    private bool _isEnabled;

    [ObservableProperty]
    private string _timeDisplay = string.Empty;

    [ObservableProperty]
    private string _nextOccurrenceDisplay = string.Empty;

    public AlarmItemViewModel(Alarm model, TimeFormatPreference timeFormat)
    {
        Model = model;
        _isEnabled = model.IsEnabled;
        RefreshDisplay(timeFormat);
    }

    public void RefreshDisplay(TimeFormatPreference timeFormat)
    {
        TimeDisplay = timeFormat == TimeFormatPreference.TwentyFourHour
            ? Model.AlarmTime.ToString("HH:mm")
            : Model.AlarmTime.ToString("hh:mm tt");

        if (!Model.IsEnabled)
        {
            NextOccurrenceDisplay = "Disabled";
            return;
        }

        if (Model.NextTriggerAt.HasValue)
        {
            var local = TimeZoneInfo.ConvertTime(Model.NextTriggerAt.Value, TimeZoneInfo.Local);
            var today = DateOnly.FromDateTime(DateTime.Now);
            var date = DateOnly.FromDateTime(local.DateTime);
            var dayLabel = date == today
                ? "Today"
                : date == today.AddDays(1)
                    ? "Tomorrow"
                    : local.ToString("ddd, MMM d");
            var timeStr = timeFormat == TimeFormatPreference.TwentyFourHour
                ? local.ToString("HH:mm")
                : local.ToString("hh:mm tt");
            NextOccurrenceDisplay = $"{dayLabel} • {timeStr}";
        }
        else
        {
            NextOccurrenceDisplay = Model.RepeatType == RepeatType.Once
                ? Model.AlarmDate.ToString("MMM d, yyyy")
                : RepeatDisplay;
        }
    }
}

public sealed class HistoryItemViewModel
{
    public AlarmHistory Model { get; }

    public string Title => string.IsNullOrWhiteSpace(Model.AlarmTitleSnapshot) ? "Alarm" : Model.AlarmTitleSnapshot;
    public string SongTitle => string.IsNullOrWhiteSpace(Model.YouTubeVideoTitleSnapshot) ? "Fallback sound" : Model.YouTubeVideoTitleSnapshot;
    public string StatusText => Model.Status switch
    {
        AlarmHistoryStatus.Triggered => "Triggered",
        AlarmHistoryStatus.Stopped => "Stopped",
        AlarmHistoryStatus.Snoozed => "Snoozed",
        AlarmHistoryStatus.Missed => "Missed",
        AlarmHistoryStatus.PlaybackFailed => "Playback Failed",
        AlarmHistoryStatus.FallbackPlayed => "Fallback Played",
        _ => Model.Status.ToString()
    };
    public string StatusKind => Model.Status switch
    {
        AlarmHistoryStatus.Stopped => "Success",
        AlarmHistoryStatus.Missed or AlarmHistoryStatus.PlaybackFailed => "Danger",
        AlarmHistoryStatus.Snoozed or AlarmHistoryStatus.FallbackPlayed => "Warning",
        _ => "Info"
    };
    public string TriggeredDisplay { get; }
    public string? Notes => Model.Notes;

    public HistoryItemViewModel(AlarmHistory model, TimeFormatPreference timeFormat)
    {
        Model = model;
        var local = TimeZoneInfo.ConvertTime(model.TriggeredAt, TimeZoneInfo.Local);
        TriggeredDisplay = timeFormat == TimeFormatPreference.TwentyFourHour
            ? local.ToString("ddd, MMM d • HH:mm")
            : local.ToString("ddd, MMM d • hh:mm tt");
    }
}
