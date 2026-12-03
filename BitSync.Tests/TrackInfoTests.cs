using BitSync.Core;
using Xunit;

namespace BitSync.Tests;

public sealed class TrackInfoTests
{
    [Fact]
    public void FromSmtc_SplitsEmDashArtistAlbum_WhenAlbumIsEmpty()
    {
        var track = TrackInfo.FromSmtc(
            "Beauty School",
            "Deftones \u2014 Diamond Eyes (Deluxe)",
            "",
            isPlaying: true);

        Assert.Equal("Beauty School", track.Title);
        Assert.Equal("Deftones", track.Artist);
        Assert.Equal("Diamond Eyes (Deluxe)", track.Album);
        Assert.Equal("Deftones \u2014 Beauty School", track.DisplayName);
        Assert.Equal("Deftones \u2014 Diamond Eyes (Deluxe)\u001f\u001fBeauty School", track.LegacyCacheKey);
    }

    [Fact]
    public void FromSmtc_StripsRedundantAlbumSuffix_WhenAlbumProvided()
    {
        var track = TrackInfo.FromSmtc(
            "Digital Bath",
            "Deftones \u2014 White Pony",
            "White Pony",
            isPlaying: true);

        Assert.Equal("Deftones", track.Artist);
        Assert.Equal("White Pony", track.Album);
        Assert.Equal("Deftones \u2014 Digital Bath", track.DisplayName);
        Assert.NotNull(track.LegacyCacheKey);
    }

    [Fact]
    public void FromSmtc_PreservesCleanMetadata_WithoutLegacyKey()
    {
        var track = TrackInfo.FromSmtc("Everything In Its Right Place", "Radiohead", "Kid A", isPlaying: false);

        Assert.Equal("Radiohead", track.Artist);
        Assert.Equal("Kid A", track.Album);
        Assert.Equal("Radiohead \u2014 Everything In Its Right Place", track.DisplayName);
        Assert.Null(track.LegacyCacheKey);
    }
}
