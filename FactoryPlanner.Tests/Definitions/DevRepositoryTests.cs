using FactoryPlanner.Definitions;

namespace FactoryPlanner.Tests.Definitions;

public sealed class DevRepositoryTests : IDisposable {
    private readonly string _cache = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public void Dispose() {
        if (Directory.Exists(_cache)) {
            Directory.Delete(_cache, recursive: true);
        }
    }

    [Fact]
    public async Task CommittedDevRepositoryLoadsEveryVariantWithAllItsIcons() {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (!Directory.Exists(Path.Combine(directory.FullName, "dev-repository"))) {
            directory = directory.Parent ?? throw new DirectoryNotFoundException("dev-repository");
        }

        using var http = new HttpClient();
        var reader = new ContentReader(http);
        var client = new DefinitionRepositoryClient(reader, new FileDefinitionCache(_cache), new IconService(reader));
        var index = await client.LoadIndexAsync(Path.Combine(directory.FullName, "dev-repository", "index.json"));

        foreach (var game in index.Document.Games) {
            foreach (var version in game.Versions) {
                foreach (var variant in version.Variants) {
                    var bundle = await client.LoadDefinitionAsync(index, game, version, variant);

                    Assert.Empty(bundle.SkippedIcons);
                    if (game.Id == "factorio") {
                        Assert.Empty(bundle.Icons);
                        continue;
                    }

                    Assert.NotEmpty(bundle.Icons);
                    Assert.True(bundle.Icons.Values.Any(icon => icon.Format == IconFormat.Svg));
                    Assert.Equal(game.Id == "tiny-game" || variant.Id == "vanilla", bundle.Icons.Values.Any(icon => icon.Format == IconFormat.Png));
                }
            }
        }
    }
}
