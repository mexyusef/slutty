namespace Slutty.App.Models;

public sealed class UpdateCheckResult
{
    public required bool IsUpdateAvailable { get; init; }

    public required string CurrentVersion { get; init; }

    public string? LatestVersion { get; init; }

    public string? ReleaseUrl { get; init; }

    public string Summary =>
        IsUpdateAvailable && !string.IsNullOrWhiteSpace(LatestVersion)
            ? $"update available: {LatestVersion}"
            : "you are on the latest known version";
}
