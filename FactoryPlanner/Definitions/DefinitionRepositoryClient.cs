using System.Security.Cryptography;

namespace FactoryPlanner.Definitions;

public sealed class DefinitionRepositoryClient(IContentReader reader, IDefinitionCache cache) {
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

        var (icons, skipped) = await LoadIconsAsync(definition, definitionUri, root, cancellationToken);

        return new DefinitionBundle {
            Definition = definition,
            Content = content,
            Sha256 = sha256,
            Icons = icons,
            SkippedIcons = skipped
        };
    }

    private async Task<(Dictionary<string, DefinitionIcon>, List<string>)> LoadIconsAsync(
        GameDefinitionDocument definition,
        Uri definitionUri,
        Uri root,
        CancellationToken cancellationToken
    ) {
        var icons = new Dictionary<string, DefinitionIcon>();
        var skipped = new List<string>();
        var locations = definition.Items.Select(item => item.Icon)
            .Concat(definition.Machines.Select(machine => machine.Icon))
            .Concat(definition.Recipes.Select(recipe => recipe.Icon))
            .OfType<string>()
            .Distinct();

        foreach (var location in locations) {
            var icon = await TryLoadIconAsync(definitionUri, location, root, cancellationToken);

            if (icon is null) {
                skipped.Add(location);
            } else {
                icons[location] = icon;
            }
        }

        return (icons, skipped);
    }

    private async Task<DefinitionIcon?> TryLoadIconAsync(
        Uri definitionUri,
        string location,
        Uri root,
        CancellationToken cancellationToken
    ) {
        try {
            var uri = LocationResolver.Resolve(definitionUri, location, root);
            var content = await reader.ReadAsync(uri, IconFiles.MaxBytes, cancellationToken);

            return IconFiles.Detect(content) is { } format ? new DefinitionIcon(format, content) : null;
        } catch (Exception exception) when (exception is IOException or InvalidDataException) {
            return null;
        }
    }

    private static string HashOf(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));
}
