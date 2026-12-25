using System.Net;
using System.Net.NetworkInformation;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using WakeUp.Core.Interfaces;
using WakeUp.Core.Utilities;

namespace WakeUp.Infrastructure.Services;

public sealed class ConnectivityService : IConnectivityService
{
    public bool HasInternetConnection()
    {
        try
        {
            if (!NetworkInterface.GetIsNetworkAvailable())
                return false;

            return NetworkInterface.GetAllNetworkInterfaces().Any(ni =>
                ni.OperationalStatus == OperationalStatus.Up &&
                ni.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel);
        }
        catch
        {
            return false;
        }
    }
}

public sealed class YouTubeMetadataService : IYouTubeMetadataService
{
    private readonly HttpClient _httpClient;
    private readonly IConnectivityService _connectivityService;
    private readonly ILogger<YouTubeMetadataService> _logger;

    public YouTubeMetadataService(
        HttpClient httpClient,
        IConnectivityService connectivityService,
        ILogger<YouTubeMetadataService> logger)
    {
        _httpClient = httpClient;
        _connectivityService = connectivityService;
        _logger = logger;
    }

    public async Task<YouTubeMetadataResult> GetMetadataAsync(string url, CancellationToken cancellationToken = default)
    {
        var validation = YouTubeUrlParser.Validate(url);
        if (!validation.IsValid || validation.VideoId is null || validation.CanonicalUrl is null)
        {
            return new YouTubeMetadataResult(
                Success: false,
                ErrorMessage: validation.ErrorMessage ?? "Invalid YouTube URL.");
        }

        if (!_connectivityService.HasInternetConnection())
        {
            return new YouTubeMetadataResult(
                Success: false,
                VideoId: validation.VideoId,
                ThumbnailUrl: validation.ThumbnailUrl,
                CanonicalUrl: validation.CanonicalUrl,
                ErrorMessage: "No internet connection. The alarm will save the link and use the fallback sound if offline.",
                IsNetworkError: true);
        }

        try
        {
            var oembedUrl = $"https://www.youtube.com/oembed?url={Uri.EscapeDataString(validation.CanonicalUrl)}&format=json";
            using var response = await _httpClient.GetAsync(oembedUrl, cancellationToken);

            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
            {
                return new YouTubeMetadataResult(
                    Success: false,
                    VideoId: validation.VideoId,
                    CanonicalUrl: validation.CanonicalUrl,
                    ThumbnailUrl: validation.ThumbnailUrl,
                    ErrorMessage: "This video appears to be unavailable, deleted, private, or embedding is disabled.",
                    IsUnavailable: true);
            }

            if (!response.IsSuccessStatusCode)
            {
                return new YouTubeMetadataResult(
                    Success: false,
                    VideoId: validation.VideoId,
                    CanonicalUrl: validation.CanonicalUrl,
                    ThumbnailUrl: validation.ThumbnailUrl,
                    ErrorMessage: $"YouTube returned status {(int)response.StatusCode}.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var root = doc.RootElement;

            var title = root.TryGetProperty("title", out var t) ? t.GetString() : null;
            var author = root.TryGetProperty("author_name", out var a) ? a.GetString() : null;
            var thumbnail = root.TryGetProperty("thumbnail_url", out var th) ? th.GetString() : validation.ThumbnailUrl;

            return new YouTubeMetadataResult(
                Success: true,
                VideoId: validation.VideoId,
                Title: string.IsNullOrWhiteSpace(title) ? $"YouTube Video ({validation.VideoId})" : title.Trim(),
                AuthorName: author?.Trim(),
                ThumbnailUrl: string.IsNullOrWhiteSpace(thumbnail) ? validation.ThumbnailUrl : thumbnail.Trim(),
                CanonicalUrl: validation.CanonicalUrl);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Timed out fetching YouTube metadata for {VideoId}", validation.VideoId);
            return new YouTubeMetadataResult(
                Success: false,
                VideoId: validation.VideoId,
                CanonicalUrl: validation.CanonicalUrl,
                ThumbnailUrl: validation.ThumbnailUrl,
                ErrorMessage: "Timed out contacting YouTube.",
                IsNetworkError: true);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Network error fetching YouTube metadata for {VideoId}", validation.VideoId);
            return new YouTubeMetadataResult(
                Success: false,
                VideoId: validation.VideoId,
                CanonicalUrl: validation.CanonicalUrl,
                ThumbnailUrl: validation.ThumbnailUrl,
                ErrorMessage: "Could not reach YouTube. Check your internet connection.",
                IsNetworkError: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error fetching YouTube metadata for {VideoId}", validation.VideoId);
            return new YouTubeMetadataResult(
                Success: false,
                VideoId: validation.VideoId,
                CanonicalUrl: validation.CanonicalUrl,
                ThumbnailUrl: validation.ThumbnailUrl,
                ErrorMessage: "Could not read video details from YouTube.");
        }
    }
}
