using BitSync.Core;
using Xunit;

namespace BitSync.Tests;

public sealed class FormatParserTests
{
    [Theory]
    [InlineData("24-bit/192 kHz ALAC", 24, 192000, AudioStreamKind.HiResLossless)]
    [InlineData("24-bit / 96 kHz", 24, 96000, AudioStreamKind.HiResLossless)]
    [InlineData("24 bit, 88.2 kHz", 24, 88200, AudioStreamKind.HiResLossless)]
    [InlineData("24-bit / 88,2 kHz", 24, 88200, AudioStreamKind.HiResLossless)]
    [InlineData("16-bit/44.1 kHz", 16, 44100, AudioStreamKind.Lossless)]
    [InlineData("16-bit\u00A0/\u00A044.1\u00A0kHz", 16, 44100, AudioStreamKind.Lossless)]
    [InlineData("24-bit | 48 kHz", 24, 48000, AudioStreamKind.Lossless)]
    [InlineData("24-bit @ 176.4 kHz", 24, 176400, AudioStreamKind.HiResLossless)]
    [InlineData("32-bit • 384 kHz", 32, 384000, AudioStreamKind.HiResLossless)]
    [InlineData("Lossless\n24-bit/96 kHz ALAC", 24, 96000, AudioStreamKind.HiResLossless)]
    public void TryParseFormatText_ParsesExactLosslessFormats(
        string input,
        int expectedBits,
        int expectedRate,
        AudioStreamKind expectedKind)
    {
        bool ok = FormatParser.TryParseFormatText(input, out var format);

        Assert.True(ok);
        Assert.Equal(expectedBits, format.BitDepth);
        Assert.Equal(expectedRate, format.SampleRate);
        Assert.True(format.IsExact);
        Assert.Equal(expectedKind, format.Kind);
    }

    [Theory]
    [InlineData("Hi-Res Lossless 96 kHz", 96000, AudioStreamKind.HiResLossless)]
    [InlineData("Lossless 44,1 kHz", 44100, AudioStreamKind.Lossless)]
    public void TryParseFormatText_SampleRateOnly_IsNotExact(
        string input,
        int expectedRate,
        AudioStreamKind expectedKind)
    {
        bool ok = FormatParser.TryParseFormatText(input, out var format);

        Assert.True(ok);
        Assert.Equal(24, format.BitDepth);
        Assert.Equal(expectedRate, format.SampleRate);
        Assert.False(format.IsExact);
        Assert.Equal(expectedKind, format.Kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Lossless")]
    [InlineData("12-bit/44.1 kHz")]
    [InlineData("24-bit/50 kHz")]
    [InlineData("24-bit/1000 kHz")]
    public void TryParseFormatText_RejectsInvalidOrNonFormatText(string? input)
    {
        bool ok = FormatParser.TryParseFormatText(input, out _);
        Assert.False(ok);
    }

    [Theory]
    [InlineData("Dolby Atmos", 24, 48000, AudioStreamKind.DolbyAtmos)]
    [InlineData("Spatial Audio", 24, 48000, AudioStreamKind.DolbyAtmos)]
    [InlineData("Dolby Audio", 24, 48000, AudioStreamKind.DolbyAtmos)]
    [InlineData("AAC", 16, 44100, AudioStreamKind.StandardLossy)]
    [InlineData("High Quality (AAC 256 kbps)", 16, 44100, AudioStreamKind.StandardLossy)]
    [InlineData("AAC 256 kbps", 16, 44100, AudioStreamKind.StandardLossy)]
    public void TryParseNonLosslessBadge_DetectsAtmosAndAac(
        string input,
        int expectedBits,
        int expectedRate,
        AudioStreamKind expectedKind)
    {
        bool ok = FormatParser.TryParseNonLosslessBadge(input, out var format);

        Assert.True(ok);
        Assert.Equal(expectedBits, format.BitDepth);
        Assert.Equal(expectedRate, format.SampleRate);
        Assert.False(format.IsExact);
        Assert.Equal(expectedKind, format.Kind);
    }

    [Fact]
    public void IsLikelyStaleTrackUi_ReturnsTrue_WhenOnlyPreviousTitleIsVisible()
    {
        string[] uiTexts = ["Play", "Old Song Title", "Lossless"];
        bool stale = FormatParser.IsLikelyStaleTrackUi(uiTexts, "New Song Title", "Old Song Title");

        Assert.True(stale);
    }

    [Fact]
    public void IsLikelyStaleTrackUi_ReturnsFalse_WhenCurrentTitleIsVisible()
    {
        string[] uiTexts = ["Play", "New Song Title", "Lossless"];
        bool stale = FormatParser.IsLikelyStaleTrackUi(uiTexts, "New Song Title", "Old Song Title");

        Assert.False(stale);
    }

    [Fact]
    public void IsLikelyStaleTrackUi_ReturnsFalse_WhenNeitherTitleVisibleOrSameTitle()
    {
        string[] uiTexts = ["Play", "Lossless"];
        Assert.False(FormatParser.IsLikelyStaleTrackUi(uiTexts, "New Song", "Old Song"));
        Assert.False(FormatParser.IsLikelyStaleTrackUi(["Same Song"], "Same Song", "Same Song"));
    }
}
