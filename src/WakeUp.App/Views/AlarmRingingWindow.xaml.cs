using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using WakeUp.App.Controls;
using WakeUp.App.ViewModels;
using WakeUp.Core.Interfaces;

namespace WakeUp.App.Views;

public partial class AlarmRingingWindow : Window
{
    private readonly AlarmRingingViewModel _viewModel;
    private readonly IFallbackSoundService _fallbackSound;
    private readonly IConnectivityService _connectivity;
    private readonly string _fallbackSoundName;
    private readonly bool _useFallbackOnFailure;
    private readonly bool _autoplayEnabled;
    private readonly DispatcherTimer _clockTimer;
    private bool _allowClose;

    public event EventHandler<int?>? Snoozed;
    public event EventHandler<bool>? Stopped; // bool = usedFallback

    public AlarmRingingWindow(
        AlarmRingingViewModel viewModel,
        IFallbackSoundService fallbackSound,
        IConnectivityService connectivity,
        string fallbackSoundName,
        bool useFallbackOnFailure,
        bool autoplayEnabled)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _fallbackSound = fallbackSound;
        _connectivity = connectivity;
        _fallbackSoundName = fallbackSoundName;
        _useFallbackOnFailure = useFallbackOnFailure;
        _autoplayEnabled = autoplayEnabled;

        DataContext = _viewModel;

        _viewModel.StopRequested += OnStopRequested;
        _viewModel.SnoozeRequested += OnSnoozeRequested;
        _viewModel.VolumeChanged += OnVolumeChanged;
        _viewModel.PlayPauseRequested += OnPlayPauseRequested;
        _viewModel.EnableAudioRequested += OnEnableAudioRequested;

        YouTubePlayer.PlaybackStarted += OnYouTubeStarted;
        YouTubePlayer.AutoplayBlocked += OnYouTubeAutoplayBlocked;
        YouTubePlayer.PlaybackFailed += OnYouTubeFailed;
        YouTubePlayer.PlaybackEnded += OnYouTubeEnded;

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => _viewModel.UpdateClock();
        _clockTimer.Start();

        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Activate();
        Focus();

        if (!_viewModel.HasYouTube)
        {
            StartFallbackSound("Playing built-in alarm chime.");
            return;
        }

        if (!_connectivity.HasInternetConnection())
        {
            StartFallbackSound("No internet connection. Switched to fallback alarm sound.");
            return;
        }

        _viewModel.PlaybackStatus = _autoplayEnabled
            ? "Connecting to official YouTube player..."
            : "YouTube track loaded. Click Play to start audio.";

        await YouTubePlayer.LoadVideoAsync(_viewModel.Trigger.YouTubeUrl!, _viewModel.Volume, _autoplayEnabled);
    }

    private void OnYouTubeStarted(object? sender, EventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            _viewModel.ShowAutoplayPrompt = false;
            _viewModel.IsPaused = false;
            _viewModel.PlaybackStatus = "Playing from official YouTube player.";
            if (_fallbackSound.IsPlaying)
            {
                _fallbackSound.Stop();
                _viewModel.IsUsingFallback = false;
            }
        });
    }

    private void OnYouTubeAutoplayBlocked(object? sender, EventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            _viewModel.ShowAutoplayPrompt = true;
            _viewModel.PlaybackStatus = "Autoplay was blocked by browser policy. Click below to enable YouTube audio.";
            if (_useFallbackOnFailure && !_fallbackSound.IsPlaying)
            {
                StartFallbackSound("Autoplay blocked — playing fallback alarm sound until you enable audio.");
            }
        });
    }

    private void OnYouTubeFailed(object? sender, YouTubePlaybackErrorEventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            if (_useFallbackOnFailure)
            {
                StartFallbackSound($"{e.Message} Switched to fallback sound.");
            }
            else
            {
                _viewModel.PlaybackStatus = e.Message;
            }
        });
    }

    private async void OnYouTubeEnded(object? sender, EventArgs e)
    {
        // Loop YouTube track while the alarm remains unstopped.
        if (!_allowClose && _viewModel.HasYouTube)
        {
            await YouTubePlayer.PlayAsync();
        }
    }

    private void StartFallbackSound(string statusMessage)
    {
        _viewModel.IsUsingFallback = true;
        _viewModel.PlaybackStatus = statusMessage;
        _fallbackSound.Play(_fallbackSoundName, _viewModel.Volume, loop: true);
    }

    private async void OnVolumeChanged(object? sender, int volume)
    {
        _fallbackSound.SetVolume(volume);
        if (_viewModel.HasYouTube)
        {
            await YouTubePlayer.SetVolumeAsync(volume);
        }
    }

    private async void OnPlayPauseRequested(object? sender, EventArgs e)
    {
        if (_viewModel.IsPaused)
        {
            await YouTubePlayer.PauseAsync();
            _viewModel.PlaybackStatus = "Playback paused.";
        }
        else
        {
            await YouTubePlayer.PlayAsync();
            _viewModel.PlaybackStatus = "Resumed playback.";
        }
    }

    private async void OnEnableAudioRequested(object? sender, EventArgs e)
    {
        if (_fallbackSound.IsPlaying)
        {
            _fallbackSound.Stop();
            _viewModel.IsUsingFallback = false;
        }
        await YouTubePlayer.UnmuteAndPlayAsync();
    }

    private async void OnStopRequested(object? sender, EventArgs e)
    {
        var usedFallback = _viewModel.IsUsingFallback;
        await ShutdownAudioAsync();
        _allowClose = true;
        Stopped?.Invoke(this, usedFallback);
        Close();
    }

    private async void OnSnoozeRequested(object? sender, int? customMinutes)
    {
        await ShutdownAudioAsync();
        _allowClose = true;
        Snoozed?.Invoke(this, customMinutes);
        Close();
    }

    private async Task ShutdownAudioAsync()
    {
        _fallbackSound.Stop();
        if (_viewModel.HasYouTube)
        {
            await YouTubePlayer.StopAsync();
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        // Keep alarm visible until explicitly stopped or snoozed.
        if (!_allowClose)
        {
            e.Cancel = true;
            return;
        }

        _clockTimer.Stop();
        _fallbackSound.Stop();
        YouTubePlayer.DisposePlayer();
        _viewModel.StopRequested -= OnStopRequested;
        _viewModel.SnoozeRequested -= OnSnoozeRequested;
        _viewModel.VolumeChanged -= OnVolumeChanged;
        _viewModel.PlayPauseRequested -= OnPlayPauseRequested;
        _viewModel.EnableAudioRequested -= OnEnableAudioRequested;
    }
}
