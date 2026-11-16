namespace FactoryPlanner.IconPacks;

public sealed record IconPackDocument {
    public const int CurrentSchemaVersion = 1;

    public required int SchemaVersion { get; init; }
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required IReadOnlyDictionary<string, string> Icons { get; init; }
    public IReadOnlyList<IconPackMapping> Mappings { get; init; } = [];
}

public sealed record IconPackMapping {
    public required IconPackTarget Target { get; init; }
    public IReadOnlyDictionary<string, string> Items { get; init; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, string> Machines { get; init; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, string> Recipes { get; init; } = new Dictionary<string, string>();
}

public sealed record IconPackTarget {
    public required string Source { get; init; }
    public required string Game { get; init; }
    public required string Version { get; init; }
    public required string Variant { get; init; }
}

public enum IconEntityKind {
    Item,
    Machine,
    Recipe
}
