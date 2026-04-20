using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Slutty.App.Models;

namespace Slutty.App.Services;

public sealed class GithubUpdateService : IUpdateService
{
    private readonly HttpClient _httpClient;
    private readonly Version _currentVersion;

    public GithubUpdateService(HttpClient httpClient, Version currentVersion)
    {
        _httpClient = httpClient;
        _currentVersion = currentVersion;
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "https://api.github.com/repos/mexyusef/slutty/releases/latest");
        request.Headers.UserAgent.ParseAdd("slutty-app");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return new UpdateCheckResult
            {
                IsUpdateAvailable = false,
                CurrentVersion = _currentVersion.ToString(3),
                LatestVersion = null,
                ReleaseUrl = null
            };
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var root = document.RootElement;
        var tagName = root.TryGetProperty("tag_name", out var tagProperty)
            ? tagProperty.GetString()
            : null;
        var releaseUrl = root.TryGetProperty("html_url", out var urlProperty)
            ? urlProperty.GetString()
            : null;

        var normalizedTag = NormalizeVersion(tagName);
        var latestVersion = Version.TryParse(normalizedTag, out var parsedVersion)
            ? parsedVersion
            : _currentVersion;

        return new UpdateCheckResult
        {
            IsUpdateAvailable = latestVersion > _currentVersion,
            CurrentVersion = _currentVersion.ToString(3),
            LatestVersion = tagName,
            ReleaseUrl = releaseUrl
        };
    }

    private static string NormalizeVersion(string? rawVersion)
    {
        if (string.IsNullOrWhiteSpace(rawVersion))
        {
            return "0.0.0";
        }

        return rawVersion.Trim().TrimStart('v', 'V');
    }
}
