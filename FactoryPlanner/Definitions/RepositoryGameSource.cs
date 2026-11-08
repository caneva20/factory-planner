using FactoryPlanner.Models;

namespace FactoryPlanner.Definitions;

public sealed class RepositoryGameSource(
    DefinitionRepositoryClient client,
    string indexLocation,
    Version appVersion
) : IGameDefinitionSource {
    public async Task<IReadOnlyList<SupportedGameMetadata>> ListGamesAsync(CancellationToken cancellationToken = default) {
        var index = await client.LoadIndexAsync(indexLocation, cancellationToken);

        return Entries(index).Select(entry => entry.Metadata).ToArray();
    }

    public async Task<DownloadedDefinition> DownloadAsync(GameReference game, CancellationToken cancellationToken = default) {
        var index = await client.LoadIndexAsync(indexLocation, cancellationToken);
        var entry = Entries(index).FirstOrDefault(candidate => candidate.Metadata.Game == game)
                    ?? throw new NotSupportedException($"Game {game.ToDisplayString()} is not available in the repository.");

        var bundle = await client.LoadDefinitionAsync(index, entry.Game, entry.Version, entry.Variant, cancellationToken);
        var source = new DefinitionSource {
            RepositoryId = index.Document.Id,
            RepositoryUrl = index.Location.ToString(),
            Revision = entry.Variant.Definition.Revision,
            Sha256 = bundle.Sha256,
            Metadata = entry.Metadata
        };

        return new DownloadedDefinition(source, bundle);
    }

    private IEnumerable<Entry> Entries(RepositoryIndex index) {
        foreach (var game in index.Document.Games) {
            foreach (var version in game.Versions) {
                foreach (var variant in version.Variants.Where(variant => RepositoryIndexParser.IsSupportedBy(variant, appVersion))) {
                    var reference = new GameReference(game.Id, version.Id, variant.Id);

                    yield return new Entry(
                        game,
                        version,
                        variant,
                        new SupportedGameMetadata(reference, game.Name, version.Name, variant.Name)
                    );
                }
            }
        }
    }

    private sealed record Entry(
        IndexGameDocument Game,
        IndexVersionDocument Version,
        IndexVariantDocument Variant,
        SupportedGameMetadata Metadata
    );
}
