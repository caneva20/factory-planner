using FactoryPlanner.Models;

namespace FactoryPlanner.Definitions;

/// <summary>Where a factory's embedded definition came from and how to label its game.</summary>
public sealed record DefinitionSource {
    public required string RepositoryId { get; init; }
    public required string RepositoryUrl { get; init; }
    public required int Revision { get; init; }
    public required string Sha256 { get; init; }
    public required SupportedGameMetadata Metadata { get; init; }
}
