using FactoryPlanner.Definitions;
using FactoryPlanner.Installation;

namespace FactoryPlanner.Sources;

/// <summary>An extractor offered by a registered source, with the install recipe this app can run.</summary>
public sealed record CatalogExtractor(IndexExtractorDocument Extractor, SourceRegistration Source, bool IsDefault) {
    public InstallRecipe? Recipe { get; } = InstallRecipes.Select(Extractor.Install, new Uri(Source.Location));

    /// <summary>Name of the offering source, or null for the default source.</summary>
    public string? SourceName => IsDefault ? null : Source.Index?.Name;
}
