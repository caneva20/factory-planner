using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Services;

/// <summary>Lists the published releases of the Factory Planner repository.</summary>
public sealed class GitHubReleaseFeed(HttpClient client) : IReleaseFeed {
    public const string RepositoryUrl = "https://github.com/caneva20/factory-planner";
    private const string ReleasesApi = "https://api.github.com/repos/caneva20/factory-planner/releases";

    public async Task<IReadOnlyList<ReleaseInfo>> ListAsync(CancellationToken cancellationToken) {
        using var response = await client.GetAsync(ReleasesApi, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        return Parse(await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken));
    }

    internal static IReadOnlyList<ReleaseInfo> Parse(JsonDocument document) =>
        document.RootElement.EnumerateArray()
            .Where(release => !release.GetProperty("draft").GetBoolean())
            .Select(release => new ReleaseInfo(
                release.GetProperty("tag_name").GetString()!,
                release.GetProperty("html_url").GetString()!,
                release.GetProperty("prerelease").GetBoolean()))
            .ToArray();
}
