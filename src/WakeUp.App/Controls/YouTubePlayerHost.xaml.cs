using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using WakeUp.Core.Utilities;
using WakeUp.Infrastructure.Persistence;

namespace WakeUp.App.Controls;

public sealed class YouTubePlaybackErrorEventArgs : EventArgs
{
    public int Code { get; }
    public string Message { get; }

    public YouTubePlaybackErrorEventArgs(int code, string message)
    {
        Code = code;
        Message = message;
    }
}

public partial class YouTubePlayerHost : System.Windows.Controls.UserControl
{
    private const string VirtualHostName = "wakeup.local";

    private bool _initialized;
    private bool _playerReady;
    private bool _disposed;
    private string? _pendingVideoId;
    private bool _pendingAutoplay;
    private int _pendingVolume = 80;
    private readonly string _playerHostDir;

    public event EventHandler? PlayerReady;
    public event EventHandler? PlaybackStarted;
    public event EventHandler? PlaybackPaused;
    public event EventHandler? PlaybackEnded;
    public event EventHandler? AutoplayBlocked;
    public event EventHandler<YouTubePlaybackErrorEventArgs>? PlaybackFailed;

    public bool IsReady => _playerReady;

    public YouTubePlayerHost()
    {
        InitializeComponent();
        _playerHostDir = Path.Combine(AppDataPaths.GetAppDataDirectory(), "player");
        Directory.CreateDirectory(_playerHostDir);
        Unloaded += OnUnloaded;
    }

    public async Task InitializeAsync()
    {
        if (_initialized || _disposed) return;

        try
        {
            ShowOverlay("Initializing YouTube player...", "Powered by official WebView2 & YouTube IFrame API");
            WritePlayerHtml();

            var userDataFolder = AppDataPaths.GetWebView2UserDataDirectory();
            var options = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder, options);

            await Browser.EnsureCoreWebView2Async(env);
            if (_disposed) return;

            var core = Browser.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.IsMuted = false;

            core.SetVirtualHostNameToFolderMapping(
                VirtualHostName,
                _playerHostDir,
                CoreWebView2HostResourceAccessKind.Allow);

            core.WebMessageReceived += OnWebMessageReceived;
            core.NavigationCompleted += (_, e) =>
            {
                if (!e.IsSuccess)
                {
                    ShowOverlay("Player failed to load", $"WebView error: {e.WebErrorStatus}");
                    PlaybackFailed?.Invoke(this, new YouTubePlaybackErrorEventArgs(-1, "Could not load YouTube player page."));
                }
            };

            _initialized = true;
            core.Navigate($"https://{VirtualHostName}/player.html");
        }
        catch (WebView2RuntimeNotFoundException)
        {
            ShowOverlay("WebView2 Runtime Missing", "Install Microsoft Edge WebView2 Runtime to play YouTube alarms. Fallback sound will be used.");
            PlaybackFailed?.Invoke(this, new YouTubePlaybackErrorEventArgs(-2, "Microsoft Edge WebView2 Runtime is not installed."));
        }
        catch (Exception ex)
        {
            ShowOverlay("Player Unavailable", ex.Message);
            PlaybackFailed?.Invoke(this, new YouTubePlaybackErrorEventArgs(-3, ex.Message));
        }
    }

    public async Task LoadVideoAsync(string youtubeUrlOrId, int volume = 80, bool autoplay = true)
    {
        var videoId = YouTubeUrlParser.IsValidVideoId(youtubeUrlOrId)
            ? youtubeUrlOrId
            : YouTubeUrlParser.Validate(youtubeUrlOrId).VideoId;

        if (string.IsNullOrEmpty(videoId))
        {
            PlaybackFailed?.Invoke(this, new YouTubePlaybackErrorEventArgs(2, "Invalid YouTube video ID."));
            return;
        }

        _pendingVideoId = videoId;
        _pendingVolume = Math.Clamp(volume, 0, 100);
        _pendingAutoplay = autoplay;

        if (!_initialized)
        {
            await InitializeAsync();
        }

        if (_playerReady)
        {
            await InvokeJsAsync($"window.wakeupPlayer.load('{videoId}', {_pendingVolume}, {(autoplay ? "true" : "false")});");
            HideOverlay();
        }
    }

    public Task PlayAsync() => InvokeJsAsync("window.wakeupPlayer.play();");
    public Task PauseAsync() => InvokeJsAsync("window.wakeupPlayer.pause();");
    public Task StopAsync() => InvokeJsAsync("window.wakeupPlayer.stop();");
    public Task UnmuteAndPlayAsync() => InvokeJsAsync($"window.wakeupPlayer.unmuteAndPlay({_pendingVolume});");

    public Task SetVolumeAsync(int volume)
    {
        _pendingVolume = Math.Clamp(volume, 0, 100);
        return InvokeJsAsync($"window.wakeupPlayer.setVolume({_pendingVolume});");
    }

    public void DisposePlayer()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            if (_playerReady && Browser.CoreWebView2 is not null)
            {
                _ = Browser.ExecuteScriptAsync("window.wakeupPlayer.stop();");
            }
            Browser.Dispose();
        }
        catch { }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        // Keep disposal explicit via DisposePlayer so transient tab switches don't kill playback.
    }

    private async void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement;
            var evt = root.TryGetProperty("event", out var evProp) ? evProp.GetString() : null;

            switch (evt)
            {
                case "ready":
                    _playerReady = true;
                    HideOverlay();
                    PlayerReady?.Invoke(this, EventArgs.Empty);
                    if (!string.IsNullOrEmpty(_pendingVideoId))
                    {
                        await InvokeJsAsync($"window.wakeupPlayer.load('{_pendingVideoId}', {_pendingVolume}, {(_pendingAutoplay ? "true" : "false")});");
                    }
                    break;

                case "playing":
                    HideOverlay();
                    PlaybackStarted?.Invoke(this, EventArgs.Empty);
                    break;

                case "paused":
                    PlaybackPaused?.Invoke(this, EventArgs.Empty);
                    break;

                case "ended":
                    PlaybackEnded?.Invoke(this, EventArgs.Empty);
                    break;

                case "autoplayBlocked":
                    AutoplayBlocked?.Invoke(this, EventArgs.Empty);
                    break;

                case "error":
                    var code = root.TryGetProperty("code", out var cProp) ? cProp.GetInt32() : -1;
                    var msg = MapYouTubeError(code);
                    ShowOverlay("YouTube Playback Error", msg);
                    PlaybackFailed?.Invoke(this, new YouTubePlaybackErrorEventArgs(code, msg));
                    break;

                case "apiFailed":
                    ShowOverlay("YouTube Unreachable", "Check your internet connection. Switching to fallback alarm sound.");
                    PlaybackFailed?.Invoke(this, new YouTubePlaybackErrorEventArgs(-10, "Could not load official YouTube IFrame API (offline or blocked)."));
                    break;
            }
        }
        catch { }
    }

    private async Task InvokeJsAsync(string script)
    {
        if (_disposed || !_initialized || Browser.CoreWebView2 is null) return;
        try
        {
            await Browser.ExecuteScriptAsync(script);
        }
        catch { }
    }

    private void ShowOverlay(string title, string subtitle)
    {
        Dispatcher.Invoke(() =>
        {
            StatusOverlayTitle.Text = title;
            StatusOverlaySubtitle.Text = subtitle;
            StatusOverlay.Visibility = Visibility.Visible;
        });
    }

    private void HideOverlay()
    {
        Dispatcher.Invoke(() => StatusOverlay.Visibility = Visibility.Collapsed);
    }

    private static string MapYouTubeError(int code) => code switch
    {
        2 => "The YouTube video link contains an invalid parameter.",
        5 => "The video could not be played in the embedded HTML5 player.",
        100 => "This YouTube video was not found, deleted, or is private.",
        101 or 150 => "The video owner has disabled embedded playback for this video.",
        153 => "Embedded playback requires a valid referrer/configuration.",
        _ => $"YouTube playback failed (error {code})."
    };

    private void WritePlayerHtml()
    {
        var html = """
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="utf-8" />
  <meta name="referrer" content="strict-origin-when-cross-origin" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <style>
    html, body {
      margin: 0;
      padding: 0;
      width: 100%;
      height: 100%;
      background: #0D1117;
      overflow: hidden;
      font-family: 'Segoe UI', sans-serif;
    }
    #player {
      position: absolute;
      inset: 0;
      width: 100%;
      height: 100%;
      border: 0;
    }
  </style>
</head>
<body>
  <div id="player"></div>
  <script>
    function post(payload) {
      if (window.chrome && window.chrome.webview) {
        window.chrome.webview.postMessage(payload);
      }
    }

    var player = null;
    var ready = false;
    var pendingCmd = null;
    var autoplayCheckTimer = null;
    var desiredAutoplay = false;
    var currentVolume = 80;

    function clearAutoplayTimer() {
      if (autoplayCheckTimer) {
        clearTimeout(autoplayCheckTimer);
        autoplayCheckTimer = null;
      }
    }

    window.wakeupPlayer = {
      load: function (videoId, volume, autoplay) {
        currentVolume = volume;
        desiredAutoplay = !!autoplay;
        if (!ready || !player) {
          pendingCmd = { videoId: videoId, volume: volume, autoplay: autoplay };
          return;
        }
        clearAutoplayTimer();
        player.setVolume(volume);
        if (autoplay) {
          player.loadVideoById(videoId);
          player.unMute();
          player.playVideo();
          autoplayCheckTimer = setTimeout(function () {
            try {
              var state = player.getPlayerState();
              if (state !== YT.PlayerState.PLAYING && state !== YT.PlayerState.BUFFERING) {
                post({ event: "autoplayBlocked" });
              }
            } catch (e) {}
          }, 3200);
        } else {
          player.cueVideoById(videoId);
        }
      },
      play: function () {
        if (ready && player) { player.unMute(); player.setVolume(currentVolume); player.playVideo(); }
      },
      unmuteAndPlay: function (volume) {
        currentVolume = volume;
        if (ready && player) { player.unMute(); player.setVolume(volume); player.playVideo(); }
      },
      pause: function () {
        clearAutoplayTimer();
        if (ready && player) { player.pauseVideo(); }
      },
      stop: function () {
        clearAutoplayTimer();
        if (ready && player) { player.stopVideo(); }
      },
      setVolume: function (volume) {
        currentVolume = volume;
        if (ready && player) { player.setVolume(volume); }
      }
    };

    window.onYouTubeIframeAPIReady = function () {
      player = new YT.Player('player', {
        height: '100%',
        width: '100%',
        playerVars: {
          autoplay: 0,
          controls: 1,
          rel: 0,
          modestbranding: 1,
          playsinline: 1,
          enablejsapi: 1,
          origin: 'https://wakeup.local'
        },
        events: {
          onReady: function () {
            ready = true;
            post({ event: "ready" });
            if (pendingCmd) {
              var c = pendingCmd;
              pendingCmd = null;
              window.wakeupPlayer.load(c.videoId, c.volume, c.autoplay);
            }
          },
          onStateChange: function (e) {
            if (e.data === YT.PlayerState.PLAYING) {
              clearAutoplayTimer();
              post({ event: "playing" });
            } else if (e.data === YT.PlayerState.PAUSED) {
              post({ event: "paused" });
            } else if (e.data === YT.PlayerState.ENDED) {
              post({ event: "ended" });
            }
          },
          onError: function (e) {
            clearAutoplayTimer();
            post({ event: "error", code: e.data });
          }
        }
      });
    };

    var tag = document.createElement('script');
    tag.src = 'https://www.youtube.com/iframe_api';
    tag.onerror = function () {
      post({ event: "apiFailed" });
    };
    document.head.appendChild(tag);

    setTimeout(function () {
      if (!ready) {
        post({ event: "apiFailed" });
      }
    }, 10000);
  </script>
</body>
</html>
""";
        File.WriteAllText(Path.Combine(_playerHostDir, "player.html"), html);
    }
}
