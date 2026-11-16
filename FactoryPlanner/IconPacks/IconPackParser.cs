using System.Text.Json;
using System.Text;
using FactoryPlanner.Definitions;
using FactoryPlanner.Serialization;

namespace FactoryPlanner.IconPacks;

public static class IconPackParser {
    public static IconPackDocument Parse(string json) {
        if (Encoding.UTF8.GetByteCount(json) > IconPackClient.MaxManifestBytes) {
            throw new InvalidDataException("The icon pack manifest is too large.");
        }
        try {
            using var tree = JsonDocument.Parse(json);
            ValidateJson(tree.RootElement);
            var pack = JsonSerialization.Deserialize<IconPackDocument>(json);
            DefinitionRules.RequireSchemaVersion(pack.SchemaVersion, IconPackDocument.CurrentSchemaVersion, "Icon pack");
            DefinitionRules.RequireSlug(pack.Id, "Icon pack id");
            DefinitionRules.RequireText(pack.Name, "Icon pack name");
            if (pack.Icons.Count > IconPackClient.MaxIcons) {
                throw new InvalidDataException($"An icon pack may contain at most {IconPackClient.MaxIcons} icons.");
            }

            foreach (var (id, location) in pack.Icons) {
                DefinitionRules.RequireText(id, "Icon id");
                DefinitionRules.RequireText(location, $"Icon '{id}' location");
            }

            var targets = new HashSet<string>(StringComparer.Ordinal);
            foreach (var mapping in pack.Mappings) {
                var target = mapping.Target;
                DefinitionRules.RequireText(target.Source, "Mapping source");
                if (!Path.IsPathFullyQualified(target.Source)
                    && !target.Source.Contains("://", StringComparison.Ordinal)) {
                    throw new InvalidDataException("A mapping source must be an absolute repository location.");
                }
                DefinitionRules.RequireSlug(target.Game, "Mapping game");
                DefinitionRules.RequireVersionId(target.Version, "Mapping version");
                DefinitionRules.RequireSlug(target.Variant, "Mapping variant");
                if (!targets.Add(IconPackTargets.Key(target))) {
                    throw new InvalidDataException("An icon pack cannot repeat a mapping target.");
                }

                ValidateMapping(mapping.Items, pack.Icons);
                ValidateMapping(mapping.Machines, pack.Icons);
                ValidateMapping(mapping.Recipes, pack.Icons);
            }

            return pack;
        } catch (JsonException exception) {
            throw new InvalidDataException("Invalid icon pack JSON.", exception);
        }
    }

    private static void ValidateMapping(
        IReadOnlyDictionary<string, string> mapping,
        IReadOnlyDictionary<string, string> icons
    ) {
        foreach (var (entityId, iconId) in mapping) {
            DefinitionRules.RequireText(entityId, "Mapped definition id");
            if (!icons.ContainsKey(iconId)) {
                throw new InvalidDataException($"Mapping '{entityId}' references unknown icon '{iconId}'.");
            }
        }
    }

    private static void ValidateJson(JsonElement element, bool dictionary = false) {
        switch (element.ValueKind) {
            case JsonValueKind.Null:
                throw new InvalidDataException("Icon pack values cannot be null.");
            case JsonValueKind.Object:
                var names = new HashSet<string>(dictionary ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
                foreach (var property in element.EnumerateObject()) {
                    if (!names.Add(property.Name)) {
                        throw new InvalidDataException($"Duplicate icon pack property '{property.Name}'.");
                    }
                    var isDictionary = !dictionary && property.Name.ToLowerInvariant() is "icons" or "items" or "machines" or "recipes";
                    ValidateJson(property.Value, isDictionary);
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray()) ValidateJson(item);
                break;
        }
    }
}
