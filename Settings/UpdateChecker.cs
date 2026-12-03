using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BitSync.Core;

namespace BitSync.Settings;

public sealed record UpdateCheckResult(
    bool Success,
    bool UpdateAvailable,
    Version CurrentVersion,
    Version? LatestVersion,
    string? ReleaseUrl,
    string Message);

public static class UpdateChecker
{
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/TheGoldG/BitSync/releases/latest";
    private const string DefaultReleasesPageUrl = "https://github.com/TheGoldG/BitSync/releases/latest";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        var ver = GetCurrentVersion();
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("BitSync", ver.ToString(3)));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public static Version GetCurrentVersion()
    {
        var asmVersion = Assembly.GetEntryAssembly()?.GetName().Version
            ?? typeof(UpdateChecker).Assembly.GetName().Version
            ?? new Version(1, 1, 0);

        return VersionHelper.Normalize(asmVersion);
    }

    public static async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
    {
        var current = GetCurrentVersion();
        try
        {
            using var response = await Http.GetAsync(LatestReleaseApiUrl, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(
                    Success: false,
                    UpdateAvailable: false,
                    CurrentVersion: current,
                    LatestVersion: null,
                    ReleaseUrl: DefaultReleasesPageUrl,
                    Message: $"GitHub update check returned HTTP {(int)response.StatusCode}.");
            }

            string json = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            string? tagName = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
            string releaseUrl = (root.TryGetProperty("html_url", out var urlProp) ? urlProp.GetString() : null)
                ?? DefaultReleasesPageUrl;

            if (string.IsNullOrWhiteSpace(tagName) || !VersionHelper.TryParseReleaseTag(tagName, out var latest))
            {
                return new UpdateCheckResult(
                    Success: false,
                    UpdateAvailable: false,
                    CurrentVersion: current,
                    LatestVersion: null,
                    ReleaseUrl: releaseUrl,
                    Message: "Could not parse latest release version from GitHub.");
            }

            bool isNewer = latest > current;
            string message = isNewer
                ? $"Update available: BitSync v{latest.ToString(3)} (current: v{current.ToString(3)})."
                : $"BitSync v{current.ToString(3)} is up to date.";

            return new UpdateCheckResult(
                Success: true,
                UpdateAvailable: isNewer,
                CurrentVersion: current,
                LatestVersion: latest,
                ReleaseUrl: releaseUrl,
                Message: message);
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(
                Success: false,
                UpdateAvailable: false,
                CurrentVersion: current,
                LatestVersion: null,
                ReleaseUrl: DefaultReleasesPageUrl,
                Message: $"Update check failed: {ex.Message}");
        }
    }
}
