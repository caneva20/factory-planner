namespace FactoryPlanner.Definitions;

/// <summary>
/// Builds the definition services the app uses, including the HTTP client, so callers never configure networking.
/// </summary>
public static class DefinitionRepositoryFactory {
    public static RepositoryGameSource CreateGameSource(
        string cacheDirectory,
        Func<IReadOnlyList<string>> repositories,
        Version appVersion,
        Func<string, CancellationToken, Task<RepositoryIndex>>? loadIndex = null
    ) {
        var reader = new ContentReader(CreateHttpClient(appVersion));

        return new RepositoryGameSource(
            new DefinitionRepositoryClient(
                reader,
                new FileDefinitionCache(cacheDirectory),
                new IconService(reader)
            ),
            repositories,
            appVersion,
            loadIndex
        );
    }

    /// <summary>
    /// Identifies the client. Hosts such as foundry.wiki.gg reject requests without a User-Agent, and .NET sends none
    /// by default, which silently turns every icon download into a fallback.
    /// </summary>
    private static HttpClient CreateHttpClient(Version appVersion) {
        var httpClient = new HttpClient();
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
            $"FactoryPlanner/{appVersion} (+https://github.com/caneva20/factory-planner)"
        );
        return httpClient;
    }
}
