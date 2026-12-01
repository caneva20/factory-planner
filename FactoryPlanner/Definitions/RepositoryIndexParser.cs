using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FactoryPlanner.Serialization;

namespace FactoryPlanner.Definitions;

public static class RepositoryIndexParser {
    public static RepositoryIndexDocument Parse(string json) {
        var document = JsonSerialization.Deserialize<RepositoryIndexDocument>(json);

        RequireOffering(json);
        Validate(document);

        return document;
    }

    public static bool IsSupportedBy(IndexVariantDocument variant, Version appVersion) {
        return variant.Definition.MinAppVersion is not { } minimum
            || Version.Parse(minimum) <= appVersion;
    }

    /// <summary>
    /// Checks a downloaded definition against the index entry that advertised it.
    /// </summary>
    public static GameDefinitionDocument ParseDefinition(
        IndexGameDocument game,
        IndexVersionDocument version,
        IndexVariantDocument variant,
        byte[] content
    ) {
        var hash = Convert.ToHexStringLower(SHA256.HashData(content));

        if (hash != variant.Definition.Sha256) {
            throw new InvalidDataException(
                $"Definition '{game.Id}/{version.Id}/{variant.Id}' does not match its published hash."
            );
        }

        var definition = GameDefinitionParser.Parse(Encoding.UTF8.GetString(content));

        if (
            definition.Game.Id != game.Id
            || definition.Game.Version != version.Id
            || definition.Game.Variant != variant.Id
        ) {
            throw new InvalidDataException(
                $"Definition game identity does not match index entry '{game.Id}/{version.Id}/{variant.Id}'."
            );
        }

        if (definition.Revision != variant.Definition.Revision) {
            throw new InvalidDataException(
                $"Definition revision {definition.Revision} does not match index revision {variant.Definition.Revision}."
            );
        }

        return definition;
    }

    // An index must declare what it offers, which keeps other manifests (such as icon packs) from passing as indexes.
    private static void RequireOffering(string json) {
        using var root = JsonDocument.Parse(json);
        var declared = root.RootElement.ValueKind == JsonValueKind.Object
            && root.RootElement.EnumerateObject().Any(property =>
                property.NameEquals("games") || property.NameEquals("iconPacks") || property.NameEquals("integrations")
                || property.NameEquals("extractors"));
        if (!declared) {
            throw new InvalidDataException("A source index must declare games, iconPacks, integrations, or extractors.");
        }
    }

    private static void Validate(RepositoryIndexDocument document) {
        const string subject = "Repository index";

        DefinitionRules.RequireSchemaVersion(
            document.SchemaVersion,
            RepositoryIndexDocument.CurrentSchemaVersion,
            subject
        );
        DefinitionRules.RequireFeatures(document.RequiredFeatures, subject);
        DefinitionRules.RequireSlug(document.Id, "Repository id");
        DefinitionRules.RequireText(document.Name, "Repository name");
        if (document.IconPacks.Any(pack => pack is null)) {
            throw new InvalidDataException("An icon pack reference cannot be null.");
        }
        DefinitionRules.RequireUnique(document.IconPacks.Select(pack => pack.Url), "icon pack URL");
        foreach (var pack in document.IconPacks) {
            DefinitionRules.RequireText(pack.Url, "Icon pack URL");
        }
        ValidateIntegrations(document.Integrations);
        ValidateExtractors(document.Extractors);
        DefinitionRules.RequireUnique(document.Games.Select(game => game.Id), "game");

        foreach (var game in document.Games) {
            DefinitionRules.RequireSlug(game.Id, "Game id");
            DefinitionRules.RequireText(game.Name, $"Game '{game.Id}' name");
            DefinitionRules.RequireUnique(game.Versions.Select(version => version.Id), $"'{game.Id}' version");

            foreach (var version in game.Versions) {
                ValidateVersion(game, version);
            }
        }
    }

    private static void ValidateIntegrations(IReadOnlyList<IndexIntegrationDocument> integrations) {
        DefinitionRules.RequireUnique(integrations.Select(integration => integration.GameId), "integration game");

        foreach (var integration in integrations) {
            DefinitionRules.RequireSlug(integration.GameId, "Integration game id");
            foreach (var folder in integration.WindowsFolders.Concat(integration.LinuxFolders)) {
                if (!IsLocalAbsolute(folder)) {
                    throw new InvalidDataException(
                        $"Integration '{integration.GameId}' folder '{folder}' must be an absolute local path."
                    );
                }
            }
        }
    }

    private static void ValidateExtractors(IReadOnlyList<IndexExtractorDocument> extractors) {
        DefinitionRules.RequireUnique(extractors.Select(extractor => extractor.GameId), "extractor game");

        foreach (var extractor in extractors) {
            var subject = $"Extractor '{extractor.GameId}'";

            DefinitionRules.RequireSlug(extractor.GameId, "Extractor game id");
            DefinitionRules.RequireText(extractor.Name, $"{subject} name");
            DefinitionRules.RequireSlug(extractor.SourceId, $"{subject} source id");
            DefinitionRules.RequireText(extractor.Version, $"{subject} version");
            RequireHttpsUrl(extractor.Download, $"{subject} download");
            RequireHttpsUrl(extractor.Guide, $"{subject} guide");
            if (extractor.Art is { } art) RequireHttpsUrl(art, $"{subject} art");
        }
    }

    private static void RequireHttpsUrl(string value, string what) {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) {
            throw new InvalidDataException($"{what} must be an absolute HTTPS URL.");
        }
    }

    // Rooted at '~', an environment variable, '/', or a drive letter; network (UNC) paths are rejected.
    private static bool IsLocalAbsolute(string folder) {
        if (folder.StartsWith(@"\\", StringComparison.Ordinal) || folder.StartsWith("//", StringComparison.Ordinal)) {
            return false;
        }
        return folder.StartsWith('%')
            || folder == "~"
            || folder.StartsWith("~/", StringComparison.Ordinal)
            || folder.StartsWith('/')
            || (folder.Length >= 3 && char.IsAsciiLetter(folder[0]) && folder[1] == ':' && folder[2] is '/' or '\\');
    }

    private static void ValidateVersion(
        IndexGameDocument game,
        IndexVersionDocument version
    ) {
        var path = $"{game.Id}/{version.Id}";

        DefinitionRules.RequireVersionId(version.Id, "Version id");
        DefinitionRules.RequireText(version.Name, $"Version '{path}' name");

        if (version.Variants.Count == 0) {
            throw new InvalidDataException($"Version '{path}' must list at least one variant.");
        }

        DefinitionRules.RequireUnique(version.Variants.Select(variant => variant.Id), $"'{path}' variant");

        foreach (var variant in version.Variants) {
            var variantPath = $"{path}/{variant.Id}";
            var definition = variant.Definition;

            DefinitionRules.RequireSlug(variant.Id, "Variant id");
            DefinitionRules.RequireText(variant.Name, $"Variant '{variantPath}' name");
            DefinitionRules.RequireText(definition.Url, $"Variant '{variantPath}' definition url");
            DefinitionRules.RequireRevision(definition.Revision, $"Variant '{variantPath}' revision");
            DefinitionRules.RequireSha256(definition.Sha256, $"Variant '{variantPath}' hash");

            if (definition.MinAppVersion is { } minimum && !Version.TryParse(minimum, out _)) {
                throw new InvalidDataException(
                    $"Variant '{variantPath}' has an invalid minimum app version '{minimum}'."
                );
            }
        }
    }
}
