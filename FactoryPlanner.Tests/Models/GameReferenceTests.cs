using FactoryPlanner.Models;

namespace FactoryPlanner.Tests.Models;

public sealed class GameReferenceTests {
    [Theory]
    [InlineData("", "1.0", "standard", "gameId")]
    [InlineData("sample-game", " ", "standard", "versionId")]
    [InlineData("sample-game", "1.0", "\t", "variantId")]
    public void ConstructorRequiresEveryIdentifier(
        string gameId,
        string versionId,
        string variantId,
        string parameterName
    ) {
        var exception = Assert.Throws<ArgumentException>(() => new GameReference(gameId, versionId, variantId));

        Assert.Equal(parameterName, exception.ParamName);
    }

    [Fact]
    public void ReferencesWithTheSameIdentifiersAreEqual() {
        var first = new GameReference("sample-game", "1.0", "standard");
        var second = new GameReference("sample-game", "1.0", "standard");

        Assert.Equal(first, second);
    }

    [Fact]
    public void ConstructorTrimsIdentifiers() {
        var game = new GameReference(" sample-game ", " 1.0 ", " standard ");

        Assert.Equal("sample-game", game.GameId);
        Assert.Equal("1.0", game.VersionId);
        Assert.Equal("standard", game.VariantId);
    }
}
