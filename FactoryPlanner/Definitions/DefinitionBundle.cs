namespace FactoryPlanner.Definitions;

public enum IconFormat {
    Png,
    Svg
}

public sealed record DefinitionIcon(IconFormat Format, byte[] Content);

public sealed record RepositoryIndex(Uri Location, RepositoryIndexDocument Document);

/// <summary>A verified definition with its raw file and the icons that could be downloaded.</summary>
public sealed record DefinitionBundle {
    public required GameDefinitionDocument Definition { get; init; }
    public required byte[] Content { get; init; }
    public required string Sha256 { get; init; }

    /// <summary>Downloaded icons keyed by the location written in the definition.</summary>
    public IReadOnlyDictionary<string, DefinitionIcon> Icons { get; init; } =
        new Dictionary<string, DefinitionIcon>();

    /// <summary>Icon locations that were missing, oversized, or not PNG or SVG.</summary>
    public IReadOnlyList<string> SkippedIcons { get; init; } = [];
}
