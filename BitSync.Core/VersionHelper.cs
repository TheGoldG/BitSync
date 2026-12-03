using System;

namespace BitSync.Core;

public static class VersionHelper
{
    /// <summary>
    /// Parses GitHub release tags such as "v1.1.0", "v.1.0.1", "1.2.3-beta", or "1.0"
    /// into a normalized 3-component <see cref="Version"/>.
    /// </summary>
    public static bool TryParseReleaseTag(string? tag, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag))
            return false;

        ReadOnlySpan<char> span = tag.AsSpan().Trim();

        // Strip leading 'v'/'V' and any stray dots immediately following (e.g. "v.1.0.1").
        while (span.Length > 0 && (span[0] is 'v' or 'V' or '.'))
        {
            span = span[1..];
        }

        // Strip prerelease or build metadata suffixes (e.g. "-rc1", "+build").
        int suffixIdx = span.IndexOfAny('-', '+');
        if (suffixIdx >= 0)
        {
            span = span[..suffixIdx];
        }

        string clean = span.Trim().ToString();
        if (string.IsNullOrEmpty(clean))
            return false;

        if (!clean.Contains('.'))
        {
            clean += ".0";
        }

        if (!Version.TryParse(clean, out var parsed) || parsed is null)
            return false;

        version = Normalize(parsed);
        return true;
    }

    public static bool IsUpdateAvailable(Version currentVersion, string? latestTagName, out Version latestVersion)
    {
        if (!TryParseReleaseTag(latestTagName, out latestVersion))
            return false;

        return latestVersion > Normalize(currentVersion);
    }

    public static Version Normalize(Version v) =>
        new(
            Math.Max(0, v.Major),
            Math.Max(0, v.Minor),
            v.Build < 0 ? 0 : v.Build);
}
