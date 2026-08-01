using System.Text.Json;
using FactoryPlanner.Models;
using FactoryPlanner.Services;

namespace FactoryPlanner.Tests.Serialization;

public sealed class GameCatalogSerializationTests {
    [Fact]
    public void CatalogAndMetadataRoundTrip() {
        var original = new GameCatalog([
            new SupportedGameMetadata(
                new GameReference("sample-game", "1.0", "standard"),
                "Sample Game",
                "1.0",
                "Standard"
            ),
            new SupportedGameMetadata(
                new GameReference("sample-game", "2.0", "experimental"),
                "Sample Game",
                "2.0",
                "Experimental"
            )
        ]);

        var json = JsonSerializer.Serialize(original);
        var restored = JsonSerializer.Deserialize<GameCatalog>(json);

        Assert.NotNull(restored);
        Assert.Equal(original.SupportedGames, restored.SupportedGames);
        Assert.True(restored.Supports(new GameReference("sample-game", "2.0", "experimental")));
    }
}
