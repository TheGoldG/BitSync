using BitSync.Core;
using Xunit;

namespace BitSync.Tests;

public sealed class SampleRateFallbackTests
{
    [Fact]
    public void GetFallbackChain_192kHz_StepsDown48kFamily()
    {
        var chain = SampleRateFallback.GetFallbackChain(192000);
        Assert.Equal([192000, 96000, 48000], chain);
    }

    [Fact]
    public void GetFallbackChain_176_4kHz_StepsDown44_1kFamily()
    {
        var chain = SampleRateFallback.GetFallbackChain(176400);
        Assert.Equal([176400, 88200, 44100], chain);
    }

    [Fact]
    public void GetFallbackChain_384kHz_StepsDown48kFamily()
    {
        var chain = SampleRateFallback.GetFallbackChain(384000);
        Assert.Equal([384000, 192000, 96000, 48000], chain);
    }

    [Fact]
    public void GetFallbackChain_352_8kHz_StepsDown44_1kFamily()
    {
        var chain = SampleRateFallback.GetFallbackChain(352800);
        Assert.Equal([352800, 176400, 88200, 44100], chain);
    }

    [Fact]
    public void GetFallbackChain_Disabled_ReturnsOnlyTarget()
    {
        var chain = SampleRateFallback.GetFallbackChain(192000, enableFallback: false);
        Assert.Equal([192000], chain);
    }

    [Fact]
    public void GetFallbackChain_With96kHzCap_PreservesClockFamilies()
    {
        Assert.Equal([96000, 48000], SampleRateFallback.GetFallbackChain(192000, enableFallback: true, maxSampleRate: 96000));
        Assert.Equal([88200, 44100], SampleRateFallback.GetFallbackChain(176400, enableFallback: true, maxSampleRate: 96000));
        Assert.Equal([88200], SampleRateFallback.GetFallbackChain(176400, enableFallback: false, maxSampleRate: 96000));
    }

    [Fact]
    public void GetFallbackChain_WhenCapBelowFamilyBase_EnforcesCap()
    {
        Assert.Equal([44100], SampleRateFallback.GetFallbackChain(96000, enableFallback: true, maxSampleRate: 44100));
    }

    [Theory]
    [InlineData(44100)]
    [InlineData(48000)]
    public void GetFallbackChain_BaseRates_ReturnSingleElement(int rate)
    {
        var chain = SampleRateFallback.GetFallbackChain(rate);
        Assert.Equal([rate], chain);
    }
}
