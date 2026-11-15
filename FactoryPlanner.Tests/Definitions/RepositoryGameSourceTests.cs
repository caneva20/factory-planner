using System.Security.Cryptography;
using System.Text;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;

namespace FactoryPlanner.Tests.Definitions;

public sealed class RepositoryGameSourceTests : IDisposable {
    private static readonly GameReference Game = new("g", "1", "v");

    private readonly string _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public RepositoryGameSourceTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string WriteRepository(string id, string name) {
        var directory = Directory.CreateDirectory(Path.Combine(_root, id)).FullName;
        var definition = Encoding.UTF8.GetBytes($$"""
            {"schemaVersion":1,"revision":1,"game":{"id":"g","version":"1","variant":"v"},"rateUnit":"minute",
            "items":[{"id":"a","name":"A"}],"machines":[{"id":"m","name":"M"}],
            "recipes":[{"id":"r","name":"R","machineIds":["m"],"duration":1,"inputs":[],"outputs":[{"itemId":"a","amount":1}]}]}
            """);
        File.WriteAllBytes(Path.Combine(directory, "g.json"), definition);
        var index = Path.Combine(directory, "index.json");
        File.WriteAllText(index, $$$"""
            {"schemaVersion":1,"id":"{{{id}}}","name":"{{{name}}}","games":[{"id":"g","name":"G","versions":[{"id":"1","name":"1","variants":[
            {"id":"v","name":"V","definition":{"url":"g.json","revision":1,"sha256":"{{{Convert.ToHexStringLower(SHA256.HashData(definition))}}}"}}]}]}]}
            """);

        return index;
    }

    private RepositoryGameSource Source(params string[] locations) {
        var reader = new ContentReader(new HttpClient());
        var client = new DefinitionRepositoryClient(
            reader,
            new FileDefinitionCache(Path.Combine(_root, "cache")),
            new IconService(reader)
        );

        return new RepositoryGameSource(client, () => locations, new Version(1, 0));
    }

    [Fact]
    public async Task ListsEveryRepositoryAndKeepsDuplicateGames() {
        var first = WriteRepository("first", "First");
        var second = WriteRepository("second", "Second");

        var listing = await Source(first, second).ListGamesAsync();

        Assert.Empty(listing.Failures);
        Assert.Equal(["First", "Second"], listing.Offerings.Select(offering => offering.RepositoryName));
        Assert.All(listing.Offerings, offering => Assert.Equal(Game, offering.Game));
    }

    [Fact]
    public async Task ReportsAnUnreachableRepositoryWithoutHidingTheOthers() {
        var reachable = WriteRepository("first", "First");
        var missing = Path.Combine(_root, "missing", "index.json");

        var listing = await Source(missing, reachable).ListGamesAsync();

        var failure = Assert.Single(listing.Failures);
        Assert.Equal(missing, failure.Location);
        Assert.NotNull(failure.Error);
        Assert.Single(listing.Offerings);
    }

    [Fact]
    public async Task ReportsAnInvalidIndexAsAFailure() {
        var invalid = Path.Combine(_root, "invalid.json");
        File.WriteAllText(invalid, "{ not json");

        var listing = await Source(invalid).ListGamesAsync();

        Assert.Single(listing.Failures);
        Assert.Empty(listing.Offerings);
    }

    [Fact]
    public async Task ReadsTheLocationsAtCallTime() {
        var first = WriteRepository("first", "First");
        var locations = new List<string>();
        var reader = new ContentReader(new HttpClient());
        var client = new DefinitionRepositoryClient(
            reader,
            new FileDefinitionCache(Path.Combine(_root, "cache")),
            new IconService(reader)
        );
        var source = new RepositoryGameSource(client, () => locations.ToArray(), new Version(1, 0));

        Assert.Empty((await source.ListGamesAsync()).Repositories);

        locations.Add(first);

        Assert.Single((await source.ListGamesAsync()).Offerings);
    }

    [Fact]
    public async Task DownloadsFromTheNamedRepository() {
        var first = WriteRepository("first", "First");
        var second = WriteRepository("second", "Second");

        var download = await Source(first, second).DownloadAsync(second, Game);

        Assert.Equal("second", download.Source.RepositoryId);
        Assert.Equal(new Uri(second).ToString(), download.Source.RepositoryUrl);
    }
}
