using FactoryPlanner.Models;
using FactoryPlanner.Services;

namespace FactoryPlanner.Tests.Services;

public sealed class GameCatalogTests {
    [Theory]
    [InlineData("sample-game", "1.0", "standard")]
    [InlineData("sample-game", "1.0", "experimental")]
    [InlineData("sample-game", "2.0", "standard")]
    public void DefaultCatalogSupportsConfiguredGames(
        string gameId,
        string versionId,
        string variantId
    ) {
        Assert.True(GameCatalog.Default.Supports(new GameReference(gameId, versionId, variantId)));
    }

    [Theory]
    [InlineData("sample-game", "2.0", "experimental")]
    [InlineData("unknown-game", "1.0", "standard")]
    public void DefaultCatalogRejectsUnknownGames(
        string gameId,
        string versionId,
        string variantId
    ) {
        Assert.False(GameCatalog.Default.Supports(new GameReference(gameId, versionId, variantId)));
    }

    [Fact]
    public void CatalogReturnsDisplayMetadata() {
        var game = new GameReference("sample-game", "1.0", "standard");

        var metadata = GameCatalog.Default.Find(game);

        Assert.NotNull(metadata);
        Assert.Equal("Sample Game", metadata.GameName);
        Assert.Equal("1.0", metadata.VersionName);
        Assert.Equal("Standard", metadata.VariantName);
    }

    [Fact]
    public void CatalogCanBePopulatedFromAnotherSource() {
        var game = new GameReference("another-game", "3.0", "modded");

        var catalog = new GameCatalog([
            new SupportedGameMetadata(game, "Another Game", "3.0", "Modded")
        ]);

        Assert.True(catalog.Supports(game));
    }
}
