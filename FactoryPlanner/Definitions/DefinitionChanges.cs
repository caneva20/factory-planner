namespace FactoryPlanner.Definitions;

public readonly record struct ChangeCount(int Added, int Removed, int Changed) {
    public bool IsEmpty => Added == 0 && Removed == 0 && Changed == 0;

    public override string ToString() => $"{Added} added, {Removed} removed, {Changed} changed";
}

/// <summary>What differs between two revisions of a definition, counted by id.</summary>
public sealed record DefinitionChanges(
    ChangeCount Items,
    ChangeCount Machines,
    ChangeCount Recipes,
    ChangeCount Modules,
    bool EffectLimitsChanged
) {
    public bool IsEmpty => Items.IsEmpty && Machines.IsEmpty && Recipes.IsEmpty && Modules.IsEmpty && !EffectLimitsChanged;

    public static DefinitionChanges Between(GameDefinitionDocument current, GameDefinitionDocument updated) {
        return new DefinitionChanges(
            Count(current.Items, updated.Items, item => item.Id, (left, right) => left == right),
            Count(current.Machines, updated.Machines, machine => machine.Id, MachinesEqual),
            Count(current.Recipes, updated.Recipes, recipe => recipe.Id, RecipesEqual),
            Count(current.Modules, updated.Modules, module => module.Id, (left, right) => left == right),
            current.EffectLimits != updated.EffectLimits
        );
    }

    private static ChangeCount Count<T>(
        IReadOnlyList<T> current,
        IReadOnlyList<T> updated,
        Func<T, string> idOf,
        Func<T, T, bool> same
    ) {
        var currentById = current.ToDictionary(idOf);
        var updatedById = updated.ToDictionary(idOf);

        return new ChangeCount(
            updatedById.Keys.Count(id => !currentById.ContainsKey(id)),
            currentById.Keys.Count(id => !updatedById.ContainsKey(id)),
            currentById.Count(pair => updatedById.TryGetValue(pair.Key, out var other) && !same(pair.Value, other))
        );
    }

    private static bool MachinesEqual(DefinitionMachineDocument left, DefinitionMachineDocument right) {
        return left.Name == right.Name
               && left.Icon == right.Icon
               && left.Speed == right.Speed
               && left.FamilySpeeds.Count == right.FamilySpeeds.Count
               && left.FamilySpeeds.All(pair => right.FamilySpeeds.TryGetValue(pair.Key, out var speed) && speed == pair.Value)
               && left.Clock == right.Clock
               && ModuleSlotsEqual(left.ModuleSlots, right.ModuleSlots);
    }

    private static bool ModuleSlotsEqual(DefinitionModuleSlotsDocument? left, DefinitionModuleSlotsDocument? right) {
        return left is null || right is null
            ? left is null && right is null
            : left.Count == right.Count
              && left.EffectScale == right.EffectScale
              && left.ForbiddenEffects.SequenceEqual(right.ForbiddenEffects);
    }

    private static bool RecipesEqual(DefinitionRecipeDocument left, DefinitionRecipeDocument right) {
        return left.Name == right.Name
               && left.Icon == right.Icon
               && left.Duration == right.Duration
               && left.Families.SequenceEqual(right.Families)
               && left.ForbiddenEffects.SequenceEqual(right.ForbiddenEffects)
               && left.MachineIds.SequenceEqual(right.MachineIds)
               && left.Inputs.SequenceEqual(right.Inputs)
               && left.Outputs.SequenceEqual(right.Outputs);
    }
}

/// <summary>A newer definition revision for an open factory and how it differs from the embedded one.</summary>
public sealed record DefinitionUpdate(DownloadedDefinition Target, int CurrentRevision, DefinitionChanges Changes);
