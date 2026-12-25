using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WakeUp.Application.Models;
using WakeUp.Core.Entities;
using WakeUp.Core.Enums;
using WakeUp.Core.Interfaces;
using WakeUp.Core.Utilities;

namespace WakeUp.App.ViewModels;

public sealed partial class AlarmEditorViewModel : ObservableObject
{
    private readonly IYouTubeMetadataService _metadataService;
    private readonly Guid? _editingId;

    public bool IsEditMode => _editingId.HasValue;
    public string DialogTitle => IsEditMode ? "Edit Alarm" : "Create New Alarm";
    public bool IsTwentyFourHour { get; }
    public bool IsTwelveHour => !IsTwentyFourHour;

    public event EventHandler<string>? PreviewRequested;
    public event EventHandler? StopPreviewRequested;
    public event EventHandler<AlarmUpsertRequest>? Saved;
    public event EventHandler? Cancelled;

    [ObservableProperty] private string _title = "Morning Alarm";
    [ObservableProperty] private DateTime _alarmDate = DateTime.Today;
    [ObservableProperty] private int _hour12 = 7;
    [ObservableProperty] private int _hour24 = 7;
    [ObservableProperty] private int _minute;
    [ObservableProperty] private string _amPm = "AM";
    [ObservableProperty] private RepeatType _repeatType = RepeatType.Once;
    [ObservableProperty] private bool _mon;
    [ObservableProperty] private bool _tue;
    [ObservableProperty] private bool _wed;
    [ObservableProperty] private bool _thu;
    [ObservableProperty] private bool _fri;
    [ObservableProperty] private bool _sat;
    [ObservableProperty] private bool _sun;
    [ObservableProperty] private int _volume = 80;
    [ObservableProperty] private int _snoozeDuration = 10;
    [ObservableProperty] private int _snoozePreset = 10; // 5, 10, 15, or 0 for custom
    [ObservableProperty] private bool _isEnabled = true;

    [ObservableProperty] private string _youTubeUrl = string.Empty;
    [ObservableProperty] private string? _youTubeVideoTitle;
    [ObservableProperty] private string? _youTubeThumbnailUrl;
    [ObservableProperty] private string? _youTubeStatusMessage;
    [ObservableProperty] private bool _youTubeIsError;
    [ObservableProperty] private bool _isFetchingMetadata;
    [ObservableProperty] private bool _isPreviewOpen;
    [ObservableProperty] private string? _validationError;

    public bool IsCustomRepeat => RepeatType == RepeatType.Custom;
    public bool IsCustomSnooze => SnoozePreset == 0;

    public IReadOnlyList<int> Hours12 { get; } = Enumerable.Range(1, 12).ToList();
    public IReadOnlyList<int> Hours24 { get; } = Enumerable.Range(0, 24).ToList();
    public IReadOnlyList<int> Minutes { get; } = Enumerable.Range(0, 60).ToList();
    public IReadOnlyList<string> AmPmOptions { get; } = new[] { "AM", "PM" };

    public AlarmEditorViewModel(
        IYouTubeMetadataService metadataService,
        ApplicationSettings settings,
        Alarm? existing = null)
    {
        _metadataService = metadataService;
        IsTwentyFourHour = settings.TimeFormat == TimeFormatPreference.TwentyFourHour;

        if (existing is not null)
        {
            _editingId = existing.Id;
            Title = existing.Title;
            AlarmDate = existing.AlarmDate.ToDateTime(TimeOnly.MinValue);
            SetTime(existing.AlarmTime);
            RepeatType = existing.RepeatType;
            var days = RepeatDaysHelper.Parse(existing.RepeatDays).ToHashSet();
            Mon = days.Contains(DayOfWeek.Monday);
            Tue = days.Contains(DayOfWeek.Tuesday);
            Wed = days.Contains(DayOfWeek.Wednesday);
            Thu = days.Contains(DayOfWeek.Thursday);
            Fri = days.Contains(DayOfWeek.Friday);
            Sat = days.Contains(DayOfWeek.Saturday);
            Sun = days.Contains(DayOfWeek.Sunday);
            Volume = existing.Volume;
            SnoozeDuration = existing.SnoozeDuration;
            SnoozePreset = existing.SnoozeDuration is 5 or 10 or 15 ? existing.SnoozeDuration : 0;
            IsEnabled = existing.IsEnabled;
            YouTubeUrl = existing.YouTubeUrl ?? string.Empty;
            YouTubeVideoTitle = existing.YouTubeVideoTitle;
            YouTubeThumbnailUrl = existing.YouTubeThumbnailUrl;
            if (!string.IsNullOrWhiteSpace(YouTubeVideoTitle))
            {
                YouTubeStatusMessage = "Saved YouTube track ready.";
            }
        }
        else
        {
            var suggested = DateTime.Now.AddMinutes(5);
            AlarmDate = suggested.Date;
            SetTime(new TimeOnly(suggested.Hour, suggested.Minute));
            Volume = settings.DefaultVolume;
            SnoozeDuration = settings.DefaultSnoozeDuration;
            SnoozePreset = settings.DefaultSnoozeDuration is 5 or 10 or 15 ? settings.DefaultSnoozeDuration : 0;
        }
    }

    partial void OnRepeatTypeChanged(RepeatType value) => OnPropertyChanged(nameof(IsCustomRepeat));

    partial void OnSnoozePresetChanged(int value)
    {
        if (value is 5 or 10 or 15)
        {
            SnoozeDuration = value;
        }
        OnPropertyChanged(nameof(IsCustomSnooze));
    }

    private void SetTime(TimeOnly time)
    {
        Hour24 = time.Hour;
        Minute = time.Minute;
        AmPm = time.Hour >= 12 ? "PM" : "AM";
        var h12 = time.Hour % 12;
        Hour12 = h12 == 0 ? 12 : h12;
    }

    private TimeOnly BuildSelectedTime()
    {
        if (IsTwentyFourHour)
            return new TimeOnly(Math.Clamp(Hour24, 0, 23), Math.Clamp(Minute, 0, 59));

        var h = Math.Clamp(Hour12, 1, 12);
        if (AmPm == "AM")
            h = h == 12 ? 0 : h;
        else
            h = h == 12 ? 12 : h + 12;

        return new TimeOnly(h, Math.Clamp(Minute, 0, 59));
    }

    [RelayCommand]
    private async Task ValidateYouTubeAsync()
    {
        ValidationError = null;
        if (string.IsNullOrWhiteSpace(YouTubeUrl))
        {
            YouTubeVideoTitle = null;
            YouTubeThumbnailUrl = null;
            YouTubeStatusMessage = "No URL entered. Built-in fallback alarm sound will play.";
            YouTubeIsError = false;
            return;
        }

        var localCheck = YouTubeUrlParser.Validate(YouTubeUrl);
        if (!localCheck.IsValid)
        {
            YouTubeVideoTitle = null;
            YouTubeThumbnailUrl = null;
            YouTubeStatusMessage = localCheck.ErrorMessage;
            YouTubeIsError = true;
            return;
        }

        YouTubeUrl = localCheck.CanonicalUrl!;
        YouTubeThumbnailUrl = localCheck.ThumbnailUrl;
        YouTubeIsError = false;
        IsFetchingMetadata = true;
        YouTubeStatusMessage = "Checking video details...";

        try
        {
            var meta = await _metadataService.GetMetadataAsync(localCheck.CanonicalUrl!);
            if (meta.Success)
            {
                YouTubeVideoTitle = meta.Title;
                YouTubeThumbnailUrl = meta.ThumbnailUrl;
                YouTubeStatusMessage = string.IsNullOrWhiteSpace(meta.AuthorName)
                    ? "Verified official YouTube track."
                    : $"Verified • {meta.AuthorName}";
                YouTubeIsError = false;
            }
            else
            {
                YouTubeVideoTitle ??= $"YouTube Video ({localCheck.VideoId})";
                YouTubeStatusMessage = meta.ErrorMessage ?? "Could not fetch video title.";
                YouTubeIsError = !meta.IsNetworkError;
            }
        }
        finally
        {
            IsFetchingMetadata = false;
        }
    }

    [RelayCommand]
    private async Task TogglePreviewAsync()
    {
        if (IsPreviewOpen)
        {
            IsPreviewOpen = false;
            StopPreviewRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        var validation = YouTubeUrlParser.Validate(YouTubeUrl);
        if (!validation.IsValid)
        {
            YouTubeStatusMessage = validation.ErrorMessage ?? "Enter a valid YouTube URL before previewing.";
            YouTubeIsError = true;
            return;
        }

        if (string.IsNullOrWhiteSpace(YouTubeVideoTitle))
        {
            await ValidateYouTubeAsync();
        }

        IsPreviewOpen = true;
        PreviewRequested?.Invoke(this, validation.CanonicalUrl!);
    }

    [RelayCommand]
    private void Save()
    {
        ValidationError = null;

        if (string.IsNullOrWhiteSpace(Title))
        {
            ValidationError = "Please enter an alarm title.";
            return;
        }

        var customDays = new List<DayOfWeek>();
        if (Mon) customDays.Add(DayOfWeek.Monday);
        if (Tue) customDays.Add(DayOfWeek.Tuesday);
        if (Wed) customDays.Add(DayOfWeek.Wednesday);
        if (Thu) customDays.Add(DayOfWeek.Thursday);
        if (Fri) customDays.Add(DayOfWeek.Friday);
        if (Sat) customDays.Add(DayOfWeek.Saturday);
        if (Sun) customDays.Add(DayOfWeek.Sunday);

        if (RepeatType == RepeatType.Custom && customDays.Count == 0)
        {
            ValidationError = "Select at least one weekday for Custom repeat.";
            return;
        }

        if (SnoozeDuration is < 1 or > 120)
        {
            ValidationError = "Snooze duration must be between 1 and 120 minutes.";
            return;
        }

        string? normalizedUrl = null;
        string? thumbnailUrl = YouTubeThumbnailUrl;
        if (!string.IsNullOrWhiteSpace(YouTubeUrl))
        {
            var check = YouTubeUrlParser.Validate(YouTubeUrl);
            if (!check.IsValid)
            {
                ValidationError = check.ErrorMessage;
                return;
            }
            normalizedUrl = check.CanonicalUrl;
            thumbnailUrl ??= check.ThumbnailUrl;
        }

        var selectedTime = BuildSelectedTime();
        var selectedDate = DateOnly.FromDateTime(AlarmDate.Date);

        // If user creates a new one-time alarm whose time already passed today, bump to tomorrow smoothly.
        if (!IsEditMode && RepeatType == RepeatType.Once)
        {
            var candidate = AlarmScheduleCalculator.ToDateTimeOffset(selectedDate, selectedTime, TimeZoneInfo.Local);
            if (candidate <= DateTimeOffset.Now)
            {
                selectedDate = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
            }
        }

        StopPreviewRequested?.Invoke(this, EventArgs.Empty);

        var request = new AlarmUpsertRequest(
            Id: _editingId,
            Title: Title.Trim(),
            AlarmDate: selectedDate,
            AlarmTime: selectedTime,
            YouTubeUrl: normalizedUrl,
            YouTubeVideoTitle: string.IsNullOrWhiteSpace(normalizedUrl) ? null : YouTubeVideoTitle,
            YouTubeThumbnailUrl: string.IsNullOrWhiteSpace(normalizedUrl) ? null : thumbnailUrl,
            Volume: Math.Clamp(Volume, 0, 100),
            IsEnabled: IsEnabled,
            RepeatType: RepeatType,
            CustomDays: customDays,
            SnoozeDuration: SnoozeDuration);

        Saved?.Invoke(this, request);
    }

    [RelayCommand]
    private void Cancel()
    {
        StopPreviewRequested?.Invoke(this, EventArgs.Empty);
        Cancelled?.Invoke(this, EventArgs.Empty);
    }
}
