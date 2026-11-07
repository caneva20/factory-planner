using System.Text.Json.Serialization;

namespace FactoryPlanner.Models;

public sealed record GameReference {
    public string GameId { get; }
    public string VersionId { get; }
    public string VariantId { get; }

    [JsonConstructor]
    public GameReference(string gameId, string versionId, string variantId) {
        GameId = NormalizeId(gameId, nameof(gameId));
        VersionId = NormalizeId(versionId, nameof(versionId));
        VariantId = NormalizeId(variantId, nameof(variantId));
    }

    public string ToDisplayString() => $"{GameId} / {VersionId} / {VariantId}";

    private static string NormalizeId(string id, string parameterName) {
        var normalizedId = id.Trim();

        return normalizedId.Length > 0
            ? normalizedId
            : throw new ArgumentException("An identifier is required.", parameterName);
    }
}
