using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;

namespace FactoryPlanner.Sources;

public sealed record SourceRegistration {
    public required string Location { get; init; }
    public RepositoryIndexDocument? Index { get; init; }
    public IReadOnlyList<IconPackSource> IconPacks { get; init; } = [];
}
