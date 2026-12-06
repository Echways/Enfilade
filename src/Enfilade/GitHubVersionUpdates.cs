using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Enfilade;

public sealed class GitHubVersionUpdates(HttpClient http, string repository) : IVersionUpdates
{
    public async Task<VersionUpdate?> CheckAsync(string currentVersion, CancellationToken cancellationToken)
    {
        if (!TryReadVersion(currentVersion, out var current, out var currentIsPrerelease))
            throw new ArgumentException("Expected a version in the form 1.2.3.", nameof(currentVersion));

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"https://api.github.com/repos/{repository}/releases/latest"));
        request.Headers.UserAgent.ParseAdd("Enfilade");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");

        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        var release = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var tag = release.GetProperty("tag_name").GetString();
        if (tag is null || !TryReadVersion(tag, out var latest, out var latestIsPrerelease) || latestIsPrerelease)
            throw new InvalidDataException("GitHub did not return a stable release version.");

        return latest > current || latest == current && currentIsPrerelease
            ? new VersionUpdate(latest!.ToString(), new Uri($"https://github.com/{repository}/releases/tag/{Uri.EscapeDataString(tag)}"))
            : null;
    }

    private static bool TryReadVersion(string version, out Version? number, out bool prerelease)
    {
        var label = version.Split('+', 2)[0].TrimStart('v');
        var parts = label.Split('-', 2);
        prerelease = parts.Length == 2;
        return Version.TryParse(parts[0], out number) && number.Build >= 0 && number.Revision < 0;
    }
}
