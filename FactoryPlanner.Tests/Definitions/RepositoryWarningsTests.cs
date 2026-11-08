using FactoryPlanner.Definitions;
using FactoryPlanner.Models;

namespace FactoryPlanner.Tests.Definitions;

public sealed class RepositoryWarningsTests {
    private static RepositoryListing Repository(string id, string name, params GameReference[] games) => new() {
        Location = $"file:///{id}.json",
        Id = id,
        Name = name,
        Offerings = games
            .Select(game => new GameOffering(new SupportedGameMetadata(game, "Game", game.VersionId, game.VariantId), id, name, $"file:///{id}.json"))
            .ToArray()
    };

    [Fact]
    public void ReportsNothingForDistinctRepositories() {
        var listing = new GameListing([
            Repository("a", "A", new GameReference("g", "1", "v")),
            Repository("b", "B", new GameReference("g", "2", "v"))
        ]);

        Assert.Empty(RepositoryWarnings.Find(listing));
    }

    [Fact]
    public void ReportsRepositoriesThatShareAnId() {
        var listing = new GameListing([Repository("same", "A"), Repository("same", "B")]);

        var warning = Assert.Single(RepositoryWarnings.Find(listing));
        Assert.Contains("'A', 'B'", warning);
        Assert.Contains("'same'", warning);
    }

    [Fact]
    public void ReportsAGameOfferedByTwoRepositories() {
        var game = new GameReference("g", "1", "v");
        var listing = new GameListing([Repository("a", "A", game), Repository("b", "B", game)]);

        var warning = Assert.Single(RepositoryWarnings.Find(listing));
        Assert.Contains("offered by 'A', 'B'", warning);
    }

    [Fact]
    public void IgnoresUnreachableRepositories() {
        var listing = new GameListing([new RepositoryListing { Location = "x", Error = "down" }, new RepositoryListing { Location = "y", Error = "down" }]);

        Assert.Empty(RepositoryWarnings.Find(listing));
    }
}
