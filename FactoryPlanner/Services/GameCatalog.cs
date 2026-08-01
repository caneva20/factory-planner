using System.Text.Json.Serialization;
using FactoryPlanner.Models;

namespace FactoryPlanner.Services;

public sealed class GameCatalog {
    private readonly Dictionary<GameReference, SupportedGameMetadata> _metadataByGame;

    public static GameCatalog Default { get; } = new([
        new(
            new GameReference("sample-game", "1.0", "standard"),
            "Sample Game",
            "1.0",
            "Standard"
        ),
        new(
            new GameReference("sample-game", "1.0", "experimental"),
            "Sample Game",
            "1.0",
            "Experimental"
        ),
        new(
            new GameReference("sample-game", "2.0", "standard"),
            "Sample Game",
            "2.0",
            "Standard"
        )
    ]);

    public IReadOnlyList<SupportedGameMetadata> SupportedGames { get; }

    [JsonConstructor]
    public GameCatalog(IReadOnlyList<SupportedGameMetadata> supportedGames) {
        var games = supportedGames.ToArray();

        _metadataByGame = games.ToDictionary(metadata => metadata.Game);
        SupportedGames = Array.AsReadOnly(games);
    }

    public bool Supports(GameReference game) => _metadataByGame.ContainsKey(game);

    public SupportedGameMetadata? Find(GameReference game) => _metadataByGame.GetValueOrDefault(game);
}
