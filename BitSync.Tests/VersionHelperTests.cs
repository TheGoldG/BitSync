using System;
using BitSync.Core;
using Xunit;

namespace BitSync.Tests;

public sealed class VersionHelperTests
{
    [Theory]
    [InlineData("v1.0.0", 1, 0, 0)]
    [InlineData("v.1.0.1", 1, 0, 1)]
    [InlineData("V1.2.3-beta.1", 1, 2, 3)]
    [InlineData("2.0", 2, 0, 0)]
    public void TryParseReleaseTag_HandlesStandardAndQuirkyTags(
        string tag,
        int major,
        int minor,
        int build)
    {
        bool ok = VersionHelper.TryParseReleaseTag(tag, out var version);

        Assert.True(ok);
        Assert.Equal(new Version(major, minor, build), version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("latest")]
    public void TryParseReleaseTag_RejectsInvalidTags(string? tag)
    {
        Assert.False(VersionHelper.TryParseReleaseTag(tag, out _));
    }

    [Fact]
    public void IsUpdateAvailable_DetectsNewerAndEqualVersions()
    {
        var current = new Version(1, 1, 0, 0);

        Assert.True(VersionHelper.IsUpdateAvailable(current, "v1.2.0", out var newer));
        Assert.Equal(new Version(1, 2, 0), newer);

        Assert.False(VersionHelper.IsUpdateAvailable(current, "v1.1.0", out _));
        Assert.False(VersionHelper.IsUpdateAvailable(current, "v.1.0.1", out _));
    }
}
