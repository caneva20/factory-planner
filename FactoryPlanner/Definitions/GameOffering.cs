using FactoryPlanner.Models;

namespace FactoryPlanner.Definitions;

/// <summary>A game version and variant that one configured repository offers.</summary>
public sealed record GameOffering(
    SupportedGameMetadata Metadata,
    string RepositoryId,
    string RepositoryName,
    string RepositoryLocation
) {
    public GameReference Game => Metadata.Game;
}

/// <summary>What one configured repository returned. <see cref="Error"/> is set when it could not be read.</summary>
public sealed record RepositoryListing {
    public required string Location { get; init; }
    public string? Id { get; init; }
    public string? Name { get; init; }
    public string? Error { get; init; }
    public IReadOnlyList<GameOffering> Offerings { get; init; } = [];

    public bool IsReachable => Error is null;
}

public sealed record GameListing(IReadOnlyList<RepositoryListing> Repositories) {
    public IReadOnlyList<GameOffering> Offerings { get; } = Repositories.SelectMany(repository => repository.Offerings).ToArray();

    public IReadOnlyList<RepositoryListing> Failures { get; } = Repositories.Where(repository => !repository.IsReachable).ToArray();
}
