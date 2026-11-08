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
    public async Task CommittedDevRepositoryLoadsWithAllItsIcons() {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (!Directory.Exists(Path.Combine(directory.FullName, "dev-repository"))) {
            directory = directory.Parent ?? throw new DirectoryNotFoundException("dev-repository");
        }

        using var http = new HttpClient();
        var client = new DefinitionRepositoryClient(new ContentReader(http), new FileDefinitionCache(_cache));
        var index = await client.LoadIndexAsync(Path.Combine(directory.FullName, "dev-repository", "index.json"));
        var game = index.Document.Games[0];
        var version = game.Versions[0];

        var bundle = await client.LoadDefinitionAsync(index, game, version, version.Variants[0]);

        Assert.Empty(bundle.SkippedIcons);
        Assert.Contains(bundle.Icons.Values, icon => icon.Format == IconFormat.Png);
        Assert.Contains(bundle.Icons.Values, icon => icon.Format == IconFormat.Svg);
    }
}
