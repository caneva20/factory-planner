namespace FactoryPlanner.IconPacks;

public sealed record IconPackSource {
    public required string Location { get; init; }
    public required string SnapshotId { get; init; }
}

public sealed record IconPackSourceListing(
    IReadOnlyList<IconPackSource> Sources,
    IReadOnlyList<string> Warnings
);
