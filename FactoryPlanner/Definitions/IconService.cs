namespace FactoryPlanner.Definitions;

/// <summary>Fetches the icons a definition names, enforcing the icon size limit and detecting each format.</summary>
public sealed class IconService(IContentReader reader) {
    public async Task<IconFetchResult> FetchAsync(
        GameDefinitionDocument definition,
        Uri definitionUri,
        Uri root,
        CancellationToken cancellationToken = default
    ) {
        var icons = new Dictionary<string, DefinitionIcon>();
        var skipped = new List<string>();

        foreach (var location in Locations(definition)) {
            var icon = await TryFetchAsync(definitionUri, location, root, cancellationToken);

            if (icon is null) {
                skipped.Add(location);
            } else {
                icons[location] = icon;
            }
        }

        return new IconFetchResult(icons, skipped);
    }

    private static IEnumerable<string> Locations(GameDefinitionDocument definition) {
        return definition.Items.Select(item => item.Icon)
            .Concat(definition.Machines.Select(machine => machine.Icon))
            .Concat(definition.Modules.Select(module => module.Icon))
            .Concat(definition.Recipes.Select(recipe => recipe.Icon))
            .OfType<string>()
            .Distinct();
    }

    private async Task<DefinitionIcon?> TryFetchAsync(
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
}

/// <summary>Downloaded icons keyed by the location written in the definition, plus the ones that failed.</summary>
public sealed record IconFetchResult(
    IReadOnlyDictionary<string, DefinitionIcon> Icons,
    IReadOnlyList<string> Skipped
);
