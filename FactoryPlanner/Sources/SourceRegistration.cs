using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;

namespace FactoryPlanner.Sources;

public sealed record SourceRegistration {
    public required string Location { get; init; }
    public RepositoryIndexDocument? Index { get; init; }
    public IReadOnlyList<IconPackSource> IconPacks { get; init; } = [];
    public bool Discovered { get; init; }

    /// <summary>The user confirmed when adding the source that it may install extractors. Not needed for the default source.</summary>
    public bool ExtractorsApproved { get; init; }
    public DateTimeOffset? LoadedAt { get; init; }
}
