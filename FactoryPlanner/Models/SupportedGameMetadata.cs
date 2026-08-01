using System.Text.Json.Serialization;

namespace FactoryPlanner.Models;

public sealed record SupportedGameMetadata {
    public GameReference Game { get; }
    public string GameName { get; }
    public string VersionName { get; }
    public string VariantName { get; }

    [JsonConstructor]
    public SupportedGameMetadata(
        GameReference game,
        string gameName,
        string versionName,
        string variantName
    ) {
        Game = game;
        GameName = NormalizeName(gameName, nameof(gameName));
        VersionName = NormalizeName(versionName, nameof(versionName));
        VariantName = NormalizeName(variantName, nameof(variantName));
    }

    private static string NormalizeName(string name, string parameterName) {
        var normalizedName = name.Trim();

        return normalizedName.Length > 0
            ? normalizedName
            : throw new ArgumentException("A display name is required.", parameterName);
    }
}
