using BitSync.Core;
using Xunit;

namespace BitSync.Tests;

public sealed class FormatParserTests
{
    [Theory]
    [InlineData("24-bit/192 kHz ALAC", 24, 192000, AudioStreamKind.HiResLossless)]
    [InlineData("24-bit / 96 kHz", 24, 96000, AudioStreamKind.HiResLossless)]
    [InlineData("24 bit, 88.2 kHz", 24, 88200, AudioStreamKind.HiResLossless)]
    [InlineData("16-bit/44.1 kHz", 16, 44100, AudioStreamKind.Lossless)]
    [InlineData("24-bit | 48 kHz", 24, 48000, AudioStreamKind.Lossless)]
    [InlineData("24-bit @ 176.4 kHz", 24, 176400, AudioStreamKind.HiResLossless)]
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

    [Fact]
    public void TryParseFormatText_SampleRateOnly_IsNotExact()
    {
        bool ok = FormatParser.TryParseFormatText("Hi-Res Lossless 96 kHz", out var format);

        Assert.True(ok);
        Assert.Equal(24, format.BitDepth);
        Assert.Equal(96000, format.SampleRate);
        Assert.False(format.IsExact);
        Assert.Equal(AudioStreamKind.HiResLossless, format.Kind);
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
    [InlineData("AAC", 16, 44100, AudioStreamKind.StandardLossy)]
    [InlineData("High Quality (AAC 256 kbps)", 16, 44100, AudioStreamKind.StandardLossy)]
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
}
