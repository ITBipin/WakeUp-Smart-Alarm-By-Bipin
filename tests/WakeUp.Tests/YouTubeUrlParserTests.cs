using WakeUp.Core.Utilities;

namespace WakeUp.Tests;

public class YouTubeUrlParserTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ?si=abcdef", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://music.youtube.com/watch?v=dQw4w9WgXcQ&list=PL123", "dQw4w9WgXcQ")]
    [InlineData("https://m.youtube.com/watch?v=dQw4w9WgXcQ&t=42", "dQw4w9WgXcQ")]
    public void Validate_ValidUrls_ExtractsVideoIdAndCanonicalUrl(string url, string expectedId)
    {
        var result = YouTubeUrlParser.Validate(url);

        Assert.True(result.IsValid);
        Assert.Equal(expectedId, result.VideoId);
        Assert.Equal($"https://www.youtube.com/watch?v={expectedId}", result.CanonicalUrl);
        Assert.Equal($"https://www.youtube.com/embed/{expectedId}", result.EmbedUrl);
        Assert.Equal($"https://i.ytimg.com/vi/{expectedId}/hqdefault.jpg", result.ThumbnailUrl);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-url")]
    [InlineData("https://vimeo.com/123456789")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://www.youtube.com/watch?v=short")]
    [InlineData("https://www.youtube.com/channel/UC123456789")]
    public void Validate_InvalidUrls_ReturnsFailure(string url)
    {
        var result = YouTubeUrlParser.Validate(url);

        Assert.False(result.IsValid);
        Assert.Null(result.VideoId);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }
}
