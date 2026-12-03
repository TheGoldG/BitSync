using System;

namespace BitSync.Core;

public readonly record struct AudioFormat(int BitDepth, int SampleRate, int Channels)
{
    public bool IsValid => BitDepth > 0 && SampleRate > 0;

    public string ShortRateLabel => SampleRate <= 0 ? "--" : $"{SampleRate / 1000}";

    public override string ToString() => $"{BitDepth}-bit / {SampleRate / 1000.0:0.##} kHz";
}

public sealed record AudioDeviceInfo(string Id, string FriendlyName, AudioFormat CurrentFormat, bool IsDefault = false);

public enum SwitchOutcome
{
    Switched,
    AlreadyAtFormat,
    SkippedDeviceNotAllowed,
    Failed
}

public sealed record SwitchResult(
    SwitchOutcome Outcome,
    AudioFormat? AppliedFormat,
    string DeviceName,
    string Message,
    bool WasFallback = false,
    bool WasCapped = false)
{
    public bool IsSuccess => Outcome is SwitchOutcome.Switched or SwitchOutcome.AlreadyAtFormat;
}

public sealed record TrackInfo(
    string Title,
    string Artist,
    string Album,
    bool IsPlaying,
    string? LegacyCacheKey = null)
{
    private static readonly string[] ArtistAlbumSeparators = [" \u2014 ", " \u2013 ", " - "];

    public string CacheKey => $"{Artist}\u001f{Album}\u001f{Title}";

    public string DisplayName => string.IsNullOrWhiteSpace(Artist) ? Title : $"{Artist} \u2014 {Title}";

    /// <summary>
    /// Normalizes Apple Music Windows SMTC metadata, where Artist is frequently formatted as
    /// "Artist — Album" while AlbumTitle is empty or duplicated, while preserving a fallback
    /// LegacyCacheKey so previously cached tracks continue to match.
    /// </summary>
    public static TrackInfo FromSmtc(string? rawTitle, string? rawArtist, string? rawAlbum, bool isPlaying)
    {
        string title = rawTitle?.Trim() ?? string.Empty;
        string origArtist = rawArtist?.Trim() ?? string.Empty;
        string origAlbum = rawAlbum?.Trim() ?? string.Empty;
        string legacyKey = $"{origArtist}\u001f{origAlbum}\u001f{title}";

        string cleanArtist = origArtist;
        string cleanAlbum = origAlbum;

        if (!string.IsNullOrEmpty(origArtist))
        {
            if (!string.IsNullOrEmpty(origAlbum))
            {
                // Strip trailing " — <Album>" if Apple Music appended Album onto Artist.
                foreach (string sep in ArtistAlbumSeparators)
                {
                    string suffix = sep + origAlbum;
                    if (origArtist.Length > suffix.Length &&
                        origArtist.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    {
                        cleanArtist = origArtist[..^suffix.Length].Trim();
                        break;
                    }
                }
            }
            else
            {
                // Split "Artist — Album" when AlbumTitle was left blank by SMTC (prefer em/en-dash).
                foreach (string sep in new[] { " \u2014 ", " \u2013 " })
                {
                    int idx = origArtist.IndexOf(sep, StringComparison.Ordinal);
                    if (idx > 0 && idx + sep.Length < origArtist.Length)
                    {
                        cleanArtist = origArtist[..idx].Trim();
                        cleanAlbum = origArtist[(idx + sep.Length)..].Trim();
                        break;
                    }
                }
            }
        }

        string normalizedKey = $"{cleanArtist}\u001f{cleanAlbum}\u001f{title}";
        string? fallbackKey = string.Equals(normalizedKey, legacyKey, StringComparison.Ordinal) ? null : legacyKey;

        return new TrackInfo(title, cleanArtist, cleanAlbum, isPlaying, fallbackKey);
    }
}

public enum AudioStreamKind
{
    Lossless,
    HiResLossless,
    DolbyAtmos,
    StandardLossy,
    Unknown
}

public sealed record DetectedAudioFormat(
    int BitDepth,
    int SampleRate,
    string Source,
    bool IsExact,
    AudioStreamKind Kind = AudioStreamKind.Lossless)
{
    public string BadgeLabel => Kind switch
    {
        AudioStreamKind.HiResLossless => "HI-RES",
        AudioStreamKind.Lossless => "LOSSLESS",
        AudioStreamKind.DolbyAtmos => "ATMOS",
        AudioStreamKind.StandardLossy => "AAC",
        _ => "AUDIO"
    };
}
