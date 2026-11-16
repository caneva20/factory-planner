using FactoryPlanner.Definitions;

namespace FactoryPlanner.IconPacks;

public sealed class IconPackResolver(IconPackBundle pack, DefinitionSource source) {
    private readonly IconPackMapping? _mapping = pack.Document.Mappings.SingleOrDefault(
        mapping => IconPackTargets.Key(mapping.Target) == IconPackTargets.Key(IconPackTargets.For(source))
    );

    public bool IsCompatible => _mapping is not null;

    public DefinitionIcon? Resolve(IconEntityKind kind, string entityId, DefinitionIcon? definitionIcon = null) {
        var mapping = Mapping(kind);
        return mapping is not null && mapping.TryGetValue(entityId, out var iconId)
            && pack.Icons.TryGetValue(iconId, out var icon) ? icon : definitionIcon;
    }

    public IconPackCoverage Coverage(GameDefinitionDocument definition) {
        var matched = Count(IconEntityKind.Item, definition.Items.Select(item => item.Id))
            + Count(IconEntityKind.Machine, definition.Machines.Select(machine => machine.Id))
            + Count(IconEntityKind.Recipe, definition.Recipes.Select(recipe => recipe.Id));
        return new IconPackCoverage(matched, definition.Items.Count + definition.Machines.Count + definition.Recipes.Count);
    }

    private int Count(IconEntityKind kind, IEnumerable<string> ids) =>
        ids.Count(id => Resolve(kind, id) is not null);

    private IReadOnlyDictionary<string, string>? Mapping(IconEntityKind kind) => kind switch {
        IconEntityKind.Item => _mapping?.Items,
        IconEntityKind.Machine => _mapping?.Machines,
        IconEntityKind.Recipe => _mapping?.Recipes,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}

public sealed record IconPackCoverage(int Matched, int Total);
