using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WakeUp.Application.Models;
using WakeUp.Core.Enums;

namespace WakeUp.App.ViewModels;

public sealed partial class AlarmRingingViewModel : ObservableObject
{
    public AlarmTriggerEventArgs Trigger { get; }
    public TimeFormatPreference TimeFormat { get; }

    public string AlarmTitle => Trigger.Title;
    public string SongTitle => string.IsNullOrWhiteSpace(Trigger.YouTubeVideoTitle)
        ? (string.IsNullOrWhiteSpace(Trigger.YouTubeUrl) ? "Built-in Fallback Alarm Sound" : "YouTube Track")
        : Trigger.YouTubeVideoTitle;
    public string? ThumbnailUrl => Trigger.YouTubeThumbnailUrl;
    public bool HasYouTube => !string.IsNullOrWhiteSpace(Trigger.YouTubeUrl);
    public string SnoozeButtonLabel => $"Snooze ({Trigger.SnoozeDuration} min)";
    public string BadgeText => Trigger.IsSnooze ? "SNOOZED ALARM" : "WAKE UP";

    [ObservableProperty] private string _currentTimeDisplay = string.Empty;
    [ObservableProperty] private string _currentDateDisplay = string.Empty;
    [ObservableProperty] private int _volume;
    [ObservableProperty] private bool _isPaused;
    [ObservableProperty] private bool _showAutoplayPrompt;
    [ObservableProperty] private bool _isUsingFallback;
    [ObservableProperty] private string _playbackStatus = "Starting playback...";

    public event EventHandler? StopRequested;
    public event EventHandler<int?>? SnoozeRequested;
    public event EventHandler<int>? VolumeChanged;
    public event EventHandler? PlayPauseRequested;
    public event EventHandler? EnableAudioRequested;

    public AlarmRingingViewModel(AlarmTriggerEventArgs trigger, TimeFormatPreference timeFormat)
    {
        Trigger = trigger;
        TimeFormat = timeFormat;
        _volume = trigger.Volume;
        UpdateClock();
    }

    public void UpdateClock()
    {
        var now = DateTime.Now;
        CurrentTimeDisplay = TimeFormat == TimeFormatPreference.TwentyFourHour
            ? now.ToString("HH:mm:ss")
            : now.ToString("hh:mm:ss tt");
        CurrentDateDisplay = now.ToString("dddd, MMMM d, yyyy");
    }

    partial void OnVolumeChanged(int value)
    {
        VolumeChanged?.Invoke(this, Math.Clamp(value, 0, 100));
    }

    [RelayCommand]
    private void StopAlarm() => StopRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void Snooze() => SnoozeRequested?.Invoke(this, null);

    [RelayCommand]
    private void SnoozeCustom(string? minutesText)
    {
        if (int.TryParse(minutesText, out var mins) && mins > 0)
        {
            SnoozeRequested?.Invoke(this, mins);
        }
    }

    [RelayCommand]
    private void TogglePlayPause()
    {
        IsPaused = !IsPaused;
        PlayPauseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void EnableAudio()
    {
        ShowAutoplayPrompt = false;
        EnableAudioRequested?.Invoke(this, EventArgs.Empty);
    }
}
