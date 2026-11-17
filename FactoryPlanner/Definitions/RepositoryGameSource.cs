using FactoryPlanner.Models;

namespace FactoryPlanner.Definitions;

public sealed class RepositoryGameSource(
    DefinitionRepositoryClient client,
    Func<IReadOnlyList<string>> repositoryLocations,
    Version appVersion,
    Func<string, CancellationToken, Task<RepositoryIndex>>? loadIndex = null
) : IGameDefinitionSource {
    public async Task<GameListing> ListGamesAsync(CancellationToken cancellationToken = default) {
        var listings = await Task.WhenAll(
            repositoryLocations().Select(location => ListRepositoryAsync(location, cancellationToken))
        );

        return new GameListing(listings);
    }

    public async Task<DownloadedDefinition> DownloadAsync(
        string repositoryLocation,
        GameReference game,
        CancellationToken cancellationToken = default
    ) {
        var index = await LoadIndex(repositoryLocation, cancellationToken);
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

    private async Task<RepositoryListing> ListRepositoryAsync(string location, CancellationToken cancellationToken) {
        try {
            var index = await LoadIndex(location, cancellationToken);
            var document = index.Document;

            return new RepositoryListing {
                Location = location,
                Id = document.Id,
                Name = document.Name,
                Offerings = Entries(index)
                    .Select(entry => new GameOffering(entry.Metadata, document.Id, document.Name, location))
                    .ToArray()
            };
        } catch (Exception exception) when (exception is IOException or InvalidDataException or NotSupportedException or System.Text.Json.JsonException) {
            return new RepositoryListing { Location = location, Error = exception.Message };
        }
    }

    private Task<RepositoryIndex> LoadIndex(string location, CancellationToken cancellationToken) =>
        loadIndex is null ? client.LoadIndexAsync(location, cancellationToken) : loadIndex(location, cancellationToken);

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
