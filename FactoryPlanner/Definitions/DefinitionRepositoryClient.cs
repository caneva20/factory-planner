using System.Security.Cryptography;

namespace FactoryPlanner.Definitions;

public sealed class DefinitionRepositoryClient(IContentReader reader, IDefinitionCache cache, IconService icons) {
    private const int MaxDocumentBytes = 8 * 1024 * 1024;

    public async Task<RepositoryIndex> LoadIndexAsync(string location, CancellationToken cancellationToken = default) {
        var uri = LocationResolver.FromUserInput(location);
        var content = await reader.ReadAsync(uri, MaxDocumentBytes, cancellationToken);

        return new RepositoryIndex(uri, RepositoryIndexParser.Parse(System.Text.Encoding.UTF8.GetString(content)));
    }

    public async Task<DefinitionBundle> LoadDefinitionAsync(
        RepositoryIndex index,
        IndexGameDocument game,
        IndexVersionDocument version,
        IndexVariantDocument variant,
        CancellationToken cancellationToken = default
    ) {
        var root = LocationResolver.RootOf(index.Location);
        var definitionUri = LocationResolver.Resolve(index.Location, variant.Definition.Url, root);
        var sha256 = variant.Definition.Sha256;

        var content = cache.TryGet(sha256);

        if (content is null || HashOf(content) != sha256) {
            content = await reader.ReadAsync(definitionUri, MaxDocumentBytes, cancellationToken);
        }

        var definition = RepositoryIndexParser.ParseDefinition(game, version, variant, content);

        cache.Store(sha256, content);

        var fetch = await icons.FetchAsync(definition, definitionUri, root, cancellationToken);

        return new DefinitionBundle {
            Definition = definition,
            Content = content,
            Sha256 = sha256,
            Icons = fetch.Icons,
            SkippedIcons = fetch.Skipped
        };
    }

    private static string HashOf(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));
}
