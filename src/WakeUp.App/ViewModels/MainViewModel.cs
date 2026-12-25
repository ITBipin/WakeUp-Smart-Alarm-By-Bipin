using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WakeUp.App.Services;
using WakeUp.Application.Interfaces;
using WakeUp.Application.Models;
using WakeUp.Core.Entities;
using WakeUp.Core.Enums;
using WakeUp.Core.Interfaces;

namespace WakeUp.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IAlarmScheduler _scheduler;
    private readonly ThemeService _themeService;
    private readonly IStartupService _startupService;
    private readonly IFallbackSoundService _fallbackSoundService;
    private readonly TrayIconService _trayIconService;
    private readonly IYouTubeMetadataService _metadataService;
    private readonly ILogger<MainViewModel> _logger;
    private readonly DispatcherTimer _clockTimer;

    private ApplicationSettings _settings = new();
    private Alarm? _nextAlarmModel;
    private IReadOnlyList<AlarmItemViewModel> _allAlarmCache = Array.Empty<AlarmItemViewModel>();

    public event EventHandler<AlarmEditorViewModel>? OpenAlarmEditorRequested;
    public event EventHandler<string>? ConfirmationToastRequested;

    public ObservableCollection<AlarmItemViewModel> Alarms { get; } = new();
    public ObservableCollection<AlarmItemViewModel> TodayAlarms { get; } = new();
    public ObservableCollection<HistoryItemViewModel> RecentHistory { get; } = new();
    public ObservableCollection<HistoryItemViewModel> FullHistory { get; } = new();

    public IReadOnlyList<string> AvailableSounds => _fallbackSoundService.AvailableSounds;
    public IReadOnlyList<int> SnoozeOptions { get; } = new[] { 5, 10, 15, 20, 30 };

    [ObservableProperty] private int _selectedTabIndex;
    [ObservableProperty] private string _currentTimeDisplay = "00:00";
    [ObservableProperty] private string _currentSecondsDisplay = ":00";
    [ObservableProperty] private string _currentAmPmDisplay = "AM";
    [ObservableProperty] private string _currentDateDisplay = "";
    [ObservableProperty] private string _currentDayDisplay = "";
    [ObservableProperty] private bool _showAmPm = true;

    [ObservableProperty] private int _activeAlarmCount;
    [ObservableProperty] private int _todayAlarmCount;
    [ObservableProperty] private int _activeSnoozeCount;
    [ObservableProperty] private bool _hasNextAlarm;
    [ObservableProperty] private string _nextAlarmTitle = "No upcoming alarm";
    [ObservableProperty] private string _nextAlarmTimeDisplay = "--:--";
    [ObservableProperty] private string _nextAlarmCountdown = "Tap + New Alarm to schedule";
    [ObservableProperty] private string _nextAlarmSong = "";

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private int _selectedFilterIndex; // 0 All, 1 Active, 2 Disabled, 3 Today
    [ObservableProperty] private string? _missedAlertBanner;
    [ObservableProperty] private bool _hasAlarms;
    [ObservableProperty] private bool _hasTodayAlarms;
    [ObservableProperty] private bool _hasHistory;

    // Settings bindings
    [ObservableProperty] private bool _isDarkTheme = true;
    [ObservableProperty] private bool _isTwentyFourHour;
    [ObservableProperty] private bool _startupEnabled;
    [ObservableProperty] private bool _minimizeToTray = true;
    [ObservableProperty] private int _defaultVolume = 80;
    [ObservableProperty] private int _defaultSnoozeDuration = 10;
    [ObservableProperty] private string _defaultAlarmSound = FallbackSoundService.ClassicChime;
    [ObservableProperty] private bool _youTubeAutoplayEnabled = true;
    [ObservableProperty] private bool _useFallbackOnFailure = true;
    [ObservableProperty] private string? _settingsStatusMessage;

    public string AppVersion => "v1.0.0";

    public MainViewModel(
        IServiceScopeFactory scopeFactory,
        IAlarmScheduler scheduler,
        ThemeService themeService,
        IStartupService startupService,
        IFallbackSoundService fallbackSoundService,
        TrayIconService trayIconService,
        IYouTubeMetadataService metadataService,
        ILogger<MainViewModel> logger)
    {
        _scopeFactory = scopeFactory;
        _scheduler = scheduler;
        _themeService = themeService;
        _startupService = startupService;
        _fallbackSoundService = fallbackSoundService;
        _trayIconService = trayIconService;
        _metadataService = metadataService;
        _logger = logger;

        _clockTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _clockTimer.Tick += (_, _) => UpdateClockAndCountdown();
        _clockTimer.Start();

        _scheduler.ScheduleChanged += OnScheduleChanged;
        _scheduler.MissedAlarmsDetected += OnMissedAlarmsDetected;

        UpdateClockAndCountdown();
    }

    public async Task InitializeAsync()
    {
        await LoadSettingsAsync();
        await RefreshDataAsync();
    }

    partial void OnSearchQueryChanged(string value) => ApplyAlarmFilter();
    partial void OnSelectedFilterIndexChanged(int value) => ApplyAlarmFilter();

    private void OnScheduleChanged(object? sender, EventArgs e)
    {
        System.Windows.Application.Current?.Dispatcher.InvokeAsync(async () =>
        {
            await RefreshDataAsync();
        });
    }

    private void OnMissedAlarmsDetected(object? sender, IReadOnlyList<MissedAlarmInfo> missed)
    {
        if (missed.Count == 0) return;
        System.Windows.Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            MissedAlertBanner = missed.Count == 1
                ? $"Missed alarm: \"{missed[0].Title}\" while WakeUp was closed or asleep."
                : $"{missed.Count} alarms were missed while WakeUp was closed or asleep. Check History for details.";
        });
    }

    public async Task LoadSettingsAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var settingsService = scope.ServiceProvider.GetRequiredService<ISettingsService>();
        _settings = await settingsService.GetSettingsAsync();

        IsDarkTheme = _settings.Theme == AppTheme.Dark;
        IsTwentyFourHour = _settings.TimeFormat == TimeFormatPreference.TwentyFourHour;
        StartupEnabled = _startupService.IsEnabled() || _settings.StartupEnabled;
        MinimizeToTray = _settings.MinimizeToTray;
        DefaultVolume = _settings.DefaultVolume;
        DefaultSnoozeDuration = _settings.DefaultSnoozeDuration;
        DefaultAlarmSound = _settings.DefaultAlarmSound;
        YouTubeAutoplayEnabled = _settings.YouTubeAutoplayEnabled;
        UseFallbackOnFailure = _settings.UseFallbackOnFailure;

        _themeService.ApplyTheme(_settings.Theme);
        UpdateClockAndCountdown();
    }

    public async Task RefreshDataAsync()
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var alarmService = scope.ServiceProvider.GetRequiredService<IAlarmService>();

            var all = await alarmService.GetAllAlarmsAsync();
            var today = await alarmService.GetTodayAlarmsAsync();
            var next = await alarmService.GetNextUpcomingAlarmAsync();
            var history = await alarmService.GetRecentHistoryAsync(100);

            _nextAlarmModel = next;
            ActiveAlarmCount = all.Count(a => a.IsEnabled);
            TodayAlarmCount = today.Count;
            ActiveSnoozeCount = _scheduler.ActiveSnoozes.Count;

            _allAlarmCache = all.Select(a => new AlarmItemViewModel(a, _settings.TimeFormat)).ToList();
            ApplyAlarmFilter();

            TodayAlarms.Clear();
            foreach (var item in today.Select(a => new AlarmItemViewModel(a, _settings.TimeFormat)))
            {
                TodayAlarms.Add(item);
            }
            HasTodayAlarms = TodayAlarms.Count > 0;

            FullHistory.Clear();
            RecentHistory.Clear();
            var historyVms = history.Select(h => new HistoryItemViewModel(h, _settings.TimeFormat)).ToList();
            foreach (var h in historyVms) FullHistory.Add(h);
            foreach (var h in historyVms.Take(6)) RecentHistory.Add(h);
            HasHistory = FullHistory.Count > 0;

            UpdateClockAndCountdown();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to refresh dashboard data.");
        }
    }

    private void ApplyAlarmFilter()
    {
        var query = SearchQuery.Trim();
        var todayIds = TodayAlarms.Select(t => t.Id).ToHashSet();

        IEnumerable<AlarmItemViewModel> filtered = _allAlarmCache;
        filtered = SelectedFilterIndex switch
        {
            1 => filtered.Where(a => a.IsEnabled),
            2 => filtered.Where(a => !a.IsEnabled),
            3 => filtered.Where(a => todayIds.Contains(a.Id)),
            _ => filtered
        };

        if (!string.IsNullOrWhiteSpace(query))
        {
            filtered = filtered.Where(a =>
                a.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                a.SongDisplay.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        Alarms.Clear();
        foreach (var item in filtered)
            Alarms.Add(item);

        HasAlarms = Alarms.Count > 0;
    }

    private void UpdateClockAndCountdown()
    {
        var now = DateTime.Now;
        ShowAmPm = _settings.TimeFormat == TimeFormatPreference.TwelveHour;
        CurrentTimeDisplay = ShowAmPm ? now.ToString("hh:mm") : now.ToString("HH:mm");
        CurrentSecondsDisplay = now.ToString(":ss");
        CurrentAmPmDisplay = now.ToString("tt");
        CurrentDayDisplay = now.ToString("dddd");
        CurrentDateDisplay = now.ToString("MMMM d, yyyy");

        if (_nextAlarmModel?.NextTriggerAt is not null)
        {
            var localNext = TimeZoneInfo.ConvertTime(_nextAlarmModel.NextTriggerAt.Value, TimeZoneInfo.Local);
            var remaining = localNext - DateTimeOffset.Now;
            if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;

            HasNextAlarm = true;
            NextAlarmTitle = _nextAlarmModel.Title;
            NextAlarmTimeDisplay = ShowAmPm ? localNext.ToString("hh:mm tt") : localNext.ToString("HH:mm");
            NextAlarmSong = string.IsNullOrWhiteSpace(_nextAlarmModel.YouTubeVideoTitle)
                ? (string.IsNullOrWhiteSpace(_nextAlarmModel.YouTubeUrl) ? "Built-in Fallback Chime" : "YouTube Track")
                : _nextAlarmModel.YouTubeVideoTitle;

            NextAlarmCountdown = remaining.TotalDays >= 1
                ? $"In {(int)remaining.TotalDays}d {remaining.Hours}h {remaining.Minutes}m"
                : remaining.TotalHours >= 1
                    ? $"In {(int)remaining.TotalHours}h {remaining.Minutes}m"
                    : remaining.TotalMinutes >= 1
                        ? $"In {remaining.Minutes}m {remaining.Seconds}s"
                        : "Ringing very soon";

            _trayIconService.UpdateNextAlarmText($"Next: {NextAlarmTimeDisplay} ({NextAlarmTitle})");
        }
        else
        {
            HasNextAlarm = false;
            NextAlarmTitle = "No upcoming alarm";
            NextAlarmTimeDisplay = "--:--";
            NextAlarmSong = "Add an alarm to wake up to YouTube music";
            NextAlarmCountdown = "All clear";
            _trayIconService.UpdateNextAlarmText("Next: No upcoming alarm");
        }
    }

    public async Task<Alarm> CommitAlarmUpsertAsync(AlarmUpsertRequest request)
    {
        using var scope = _scopeFactory.CreateScope();
        var alarmService = scope.ServiceProvider.GetRequiredService<IAlarmService>();
        var saved = await alarmService.SaveAlarmAsync(request);
        _scheduler.NotifyAlarmsModified();
        await RefreshDataAsync();
        ConfirmationToastRequested?.Invoke(this, $"Alarm \"{saved.Title}\" saved.");
        return saved;
    }

    [RelayCommand]
    private void QuickAddAlarm()
    {
        var editorVm = new AlarmEditorViewModel(_metadataService, _settings);
        OpenAlarmEditorRequested?.Invoke(this, editorVm);
    }

    [RelayCommand]
    private void EditAlarm(AlarmItemViewModel? item)
    {
        if (item is null) return;
        var editorVm = new AlarmEditorViewModel(_metadataService, _settings, item.Model);
        OpenAlarmEditorRequested?.Invoke(this, editorVm);
    }

    [RelayCommand]
    private async Task ToggleAlarmAsync(AlarmItemViewModel? item)
    {
        if (item is null) return;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var alarmService = scope.ServiceProvider.GetRequiredService<IAlarmService>();
            await alarmService.ToggleAlarmAsync(item.Id, item.IsEnabled);
            if (!item.IsEnabled)
            {
                _scheduler.CancelSnoozesForAlarm(item.Id);
            }
            _scheduler.NotifyAlarmsModified();
            await RefreshDataAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to toggle alarm {AlarmId}", item.Id);
        }
    }

    [RelayCommand]
    private async Task DeleteAlarmAsync(AlarmItemViewModel? item)
    {
        if (item is null) return;
        var result = System.Windows.MessageBox.Show(
            $"Delete alarm \"{item.Title}\"?",
            "WakeUp – Confirm Delete",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Question);

        if (result != System.Windows.MessageBoxResult.Yes) return;

        using var scope = _scopeFactory.CreateScope();
        var alarmService = scope.ServiceProvider.GetRequiredService<IAlarmService>();
        _scheduler.CancelSnoozesForAlarm(item.Id);
        await alarmService.DeleteAlarmAsync(item.Id);
        _scheduler.NotifyAlarmsModified();
        await RefreshDataAsync();
    }

    [RelayCommand]
    private async Task ClearHistoryAsync()
    {
        if (FullHistory.Count == 0) return;
        var result = System.Windows.MessageBox.Show(
            "Clear all alarm history records?",
            "WakeUp – Clear History",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Question);

        if (result != System.Windows.MessageBoxResult.Yes) return;

        using var scope = _scopeFactory.CreateScope();
        var alarmService = scope.ServiceProvider.GetRequiredService<IAlarmService>();
        await alarmService.ClearHistoryAsync();
        await RefreshDataAsync();
    }

    [RelayCommand]
    private void DismissMissedBanner() => MissedAlertBanner = null;

    [RelayCommand]
    private void TestFallbackSound()
    {
        if (_fallbackSoundService.IsPlaying)
        {
            _fallbackSoundService.Stop();
        }
        else
        {
            _fallbackSoundService.Play(DefaultAlarmSound, DefaultVolume, loop: false);
        }
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        var updated = new ApplicationSettings
        {
            Id = ApplicationSettings.SingletonId,
            Theme = IsDarkTheme ? AppTheme.Dark : AppTheme.Light,
            StartupEnabled = StartupEnabled,
            MinimizeToTray = MinimizeToTray,
            DefaultVolume = Math.Clamp(DefaultVolume, 0, 100),
            DefaultSnoozeDuration = Math.Clamp(DefaultSnoozeDuration, 1, 120),
            TimeFormat = IsTwentyFourHour ? TimeFormatPreference.TwentyFourHour : TimeFormatPreference.TwelveHour,
            DefaultAlarmSound = DefaultAlarmSound,
            YouTubeAutoplayEnabled = YouTubeAutoplayEnabled,
            UseFallbackOnFailure = UseFallbackOnFailure
        };

        using var scope = _scopeFactory.CreateScope();
        var settingsService = scope.ServiceProvider.GetRequiredService<ISettingsService>();
        _settings = await settingsService.SaveSettingsAsync(updated);

        _startupService.SetEnabled(_settings.StartupEnabled);
        _themeService.ApplyTheme(_settings.Theme);
        SettingsStatusMessage = "Settings saved successfully.";
        await RefreshDataAsync();
    }

    public ApplicationSettings CurrentSettings => _settings;

    public void Dispose()
    {
        _clockTimer.Stop();
        _scheduler.ScheduleChanged -= OnScheduleChanged;
        _scheduler.MissedAlarmsDetected -= OnMissedAlarmsDetected;
    }
}
