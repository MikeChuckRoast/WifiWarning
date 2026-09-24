using WifiWarning.Core;
using Xunit;

namespace WifiWarning.Core.Tests;

public class SnoozeDurationTests
{
    [Theory]
    [InlineData("1", 1)]
    [InlineData("45", 45)]
    [InlineData(" 90 ", 90)]
    [InlineData("1440", 1440)]
    public void AcceptsWholeMinutesInRange(string text, int expected)
    {
        Assert.True(SnoozeDuration.TryParseMinutes(text, out var duration, out var error));
        Assert.Equal(TimeSpan.FromMinutes(expected), duration);
        Assert.Null(error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("2.5")]
    [InlineData("0")]
    [InlineData("1441")]
    [InlineData("99999999999")]
    public void RejectsAnythingElse(string? text)
    {
        Assert.False(SnoozeDuration.TryParseMinutes(text, out var duration, out var error));
        Assert.Equal(TimeSpan.Zero, duration);
        Assert.NotNull(error);
    }
}
