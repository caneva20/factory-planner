using FactoryPlanner.Models;

namespace FactoryPlanner.Definitions;

/// <summary>A verified definition with its source, ready to be embedded in a factory folder.</summary>
public sealed record DownloadedDefinition(DefinitionSource Source, DefinitionBundle Bundle) {
    public GameReference Game => Source.Metadata.Game;
}
