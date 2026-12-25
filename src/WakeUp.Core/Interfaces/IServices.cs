namespace WakeUp.Core.Interfaces;

public sealed record YouTubeMetadataResult(
    bool Success,
    string? VideoId = null,
    string? Title = null,
    string? AuthorName = null,
    string? ThumbnailUrl = null,
    string? CanonicalUrl = null,
    string? ErrorMessage = null,
    bool IsNetworkError = false,
    bool IsUnavailable = false);

public interface IYouTubeMetadataService
{
    Task<YouTubeMetadataResult> GetMetadataAsync(string url, CancellationToken cancellationToken = default);
}

public interface IConnectivityService
{
    bool HasInternetConnection();
}

public interface IStartupService
{
    bool IsEnabled();
    void SetEnabled(bool enabled);
}

public interface IFallbackSoundService
{
    IReadOnlyList<string> AvailableSounds { get; }
    bool IsPlaying { get; }
    void Play(string soundName, int volume, bool loop = true);
    void SetVolume(int volume);
    void Stop();
}

public interface INotificationService
{
    void ShowAlarmNotification(Guid alarmId, string title, string? songTitle);
    void ShowMissedAlarmsNotification(IReadOnlyList<string> missedTitles);
    void ShowInfoNotification(string title, string message);
}
