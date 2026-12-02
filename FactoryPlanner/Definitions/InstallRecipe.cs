using System.Text.Json;

namespace FactoryPlanner.Definitions;

/// <summary>A validated install recipe: steps from the vocabulary version it requires.</summary>
public sealed record InstallRecipe {
    public required int Requires { get; init; }
    public required int SteamAppId { get; init; }
    public required string ArchiveUrl { get; init; }
    public required string ArchiveSha256 { get; init; }

    /// <summary>Path relative to the game folder, with forward slashes.</summary>
    public required string ExtractTo { get; init; }

    public int? LaunchSteamAppId { get; init; }
}

public static class InstallRecipes {
    /// <summary>Highest step vocabulary version this app runs.</summary>
    public const int SupportedVocabulary = 1;

    /// <summary>Picks the supported recipe with the highest <c>requires</c>, or null when none is supported.</summary>
    /// <param name="indexLocation">Where the recipes' index was loaded from.</param>
    public static InstallRecipe? Select(IEnumerable<JsonElement> recipes, Uri indexLocation) {
        InstallRecipe? best = null;
        foreach (var element in recipes) {
            if (TryParse(element, indexLocation) is { } recipe && (best is null || recipe.Requires > best.Requires)) {
                best = recipe;
            }
        }
        return best;
    }

    /// <summary>
    /// Parses one recipe. A recipe that needs a newer vocabulary, or has an unknown step, field or invalid value,
    /// is unsupported as a whole and yields null.
    /// </summary>
    public static InstallRecipe? TryParse(JsonElement element, Uri indexLocation) {
        if (element.ValueKind != JsonValueKind.Object) return null;
        if (!element.TryGetProperty("requires", out var requiresElement)
            || !requiresElement.TryGetInt32(out var requires)
            || requires < 1 || requires > SupportedVocabulary) return null;
        if (!HasOnly(element, "requires", "locate", "archive", "extractTo", "launch")) return null;

        if (!TryGetSteamAppId(element, "locate", out var locateAppId) || locateAppId is not { } appId) return null;
        if (!TryGetSteamAppId(element, "launch", out var launchAppId)) return null;
        if (!TryGetArchive(element, indexLocation, out var url, out var sha256)) return null;
        if (!TryGetString(element, "extractTo", out var extractTo) || !TryNormalizeRelative(extractTo, out var relative)) {
            return null;
        }

        return new InstallRecipe {
            Requires = requires,
            SteamAppId = appId,
            ArchiveUrl = url,
            ArchiveSha256 = sha256,
            ExtractTo = relative,
            LaunchSteamAppId = launchAppId
        };
    }

    /// <summary>Whether a relative path stays inside the folder it is joined to.</summary>
    public static bool TryNormalizeRelative(string path, out string normalized) {
        normalized = "";
        if (path.Length == 0 || path.Contains('\\') || path.Contains(':') || path.StartsWith('/')) return false;
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(segment => segment is "." or "..")) return false;
        normalized = string.Join('/', segments);
        return true;
    }

    private static bool TryGetSteamAppId(JsonElement recipe, string step, out int? appId) {
        appId = null;
        if (!recipe.TryGetProperty(step, out var stepElement)) return step == "launch";
        if (stepElement.ValueKind != JsonValueKind.Object || !HasOnly(stepElement, "steam")) return false;
        if (!stepElement.TryGetProperty("steam", out var steam) || steam.ValueKind != JsonValueKind.Object
            || !HasOnly(steam, "appId")
            || !steam.TryGetProperty("appId", out var id) || !id.TryGetInt32(out var value) || value < 1) return false;
        appId = value;
        return true;
    }

    // A remote index needs an absolute HTTPS archive. An index on the user's own disk may also point to a file beside it.
    private static bool TryGetArchive(JsonElement recipe, Uri indexLocation, out string url, out string sha256) {
        url = sha256 = "";
        if (!recipe.TryGetProperty("archive", out var archive) || archive.ValueKind != JsonValueKind.Object
            || !HasOnly(archive, "url", "sha256")
            || !TryGetString(archive, "url", out var written) || !TryGetString(archive, "sha256", out sha256)) return false;
        if (Uri.TryCreate(written, UriKind.Absolute, out var absolute)) {
            if (absolute.Scheme != Uri.UriSchemeHttps) return false;
            url = absolute.AbsoluteUri;
        } else if (indexLocation.IsFile && TryNormalizeRelative(written, out var relative)) {
            url = new Uri(indexLocation, relative).AbsoluteUri;
        } else {
            return false;
        }
        try {
            DefinitionRules.RequireSha256(sha256, "Archive hash");
        } catch (InvalidDataException) {
            return false;
        }
        return true;
    }

    private static bool TryGetString(JsonElement element, string name, out string value) {
        value = "";
        if (!element.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String) return false;
        value = property.GetString() ?? "";
        return true;
    }

    private static bool HasOnly(JsonElement element, params string[] names) =>
        element.EnumerateObject().All(property => names.Contains(property.Name));
}
