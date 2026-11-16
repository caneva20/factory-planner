using FactoryPlanner.Definitions;

namespace FactoryPlanner.IconPacks;

public sealed record IconPackBundle {
    public required string Location { get; init; }
    public required IconPackDocument Document { get; init; }
    public IReadOnlyDictionary<string, DefinitionIcon> Icons { get; init; } = new Dictionary<string, DefinitionIcon>();
    public IReadOnlyList<string> SkippedIcons { get; init; } = [];
}
