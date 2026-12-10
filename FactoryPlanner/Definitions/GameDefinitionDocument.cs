namespace FactoryPlanner.Definitions;

public enum RateUnit {
    Second,
    Minute,
    Hour
}

public sealed record GameDefinitionDocument {
    public const int CurrentSchemaVersion = 1;

    public required int SchemaVersion { get; init; }
    public required int Revision { get; init; }
    public required DefinitionGameDocument Game { get; init; }
    public required RateUnit RateUnit { get; init; }
    public IReadOnlyList<string> RequiredFeatures { get; init; } = [];
    public required IReadOnlyList<DefinitionItemDocument> Items { get; init; }
    public IReadOnlyList<DefinitionModuleDocument> Modules { get; init; } = [];
    public DefinitionEffectLimitsDocument EffectLimits { get; init; } = new();
    public required IReadOnlyList<DefinitionMachineDocument> Machines { get; init; }
    public required IReadOnlyList<DefinitionRecipeDocument> Recipes { get; init; }
}

/// <summary>What a machine modification changes. Both values are fractions added to the base: 0.5 is +50%, and speed may be negative.</summary>
public enum ModuleEffect {
    Speed,
    Productivity
}

public sealed record DefinitionEffectsDocument {
    public double Speed { get; init; }
    public double Productivity { get; init; }
}

public sealed record DefinitionModuleDocument {
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Icon { get; init; }
    public required DefinitionEffectsDocument Effects { get; init; }
}

/// <summary>Limits on the summed module effects of one machine.</summary>
public sealed record DefinitionEffectLimitsDocument {
    /// <summary>The lowest speed multiplier modules can bring a machine to.</summary>
    public double MinSpeed { get; init; }

    /// <summary>The highest total productivity bonus, or <c>null</c> for no cap.</summary>
    public double? MaxProductivity { get; init; }
}

/// <summary>A machine's adjustable clock, as a multiplier on its speed.</summary>
public sealed record DefinitionClockDocument {
    public required double Min { get; init; }
    public required double Max { get; init; }

    /// <summary>The item a machine needs for each <see cref="DefinitionClockUnlockDocument.Step"/> of clock above 1, or <c>null</c> when none is needed.</summary>
    public DefinitionClockUnlockDocument? UnlockItem { get; init; }
}

public sealed record DefinitionClockUnlockDocument {
    public required string ItemId { get; init; }
    public required double Step { get; init; }
}

public sealed record DefinitionModuleSlotsDocument {
    public required int Count { get; init; }

    /// <summary>Multiplies the effects of each module in these slots.</summary>
    public double EffectScale { get; init; } = 1;
    public IReadOnlyList<ModuleEffect> ForbiddenEffects { get; init; } = [];
}

public sealed record DefinitionGameDocument {
    public required string Id { get; init; }
    public required string Version { get; init; }
    public required string Variant { get; init; }
}

public enum ItemKind {
    Item,
    Power
}

public sealed record DefinitionItemDocument {
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Icon { get; init; }
    public ItemKind Kind { get; init; } = ItemKind.Item;

    /// <summary>The unit of a power item, such as W. Amounts of the item are this unit times seconds.</summary>
    public string? Unit { get; init; }
}

/// <summary>The power a machine draws while it works, as an input of a power item.</summary>
public sealed record DefinitionPowerDocument {
    public required string ItemId { get; init; }

    /// <summary>The draw of one machine at clock 1 and no modules, in the power item's unit.</summary>
    public required double Rate { get; init; }
    public double ClockExponent { get; init; } = 1;
    public double ProductivityExponent { get; init; }
}

/// <summary>Replaces the machine's power rate for one recipe.</summary>
public sealed record DefinitionRecipePowerDocument {
    public required double Rate { get; init; }
}

public sealed record DefinitionMachineDocument {
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Icon { get; init; }
    public double Speed { get; init; } = 1;
    public IReadOnlyDictionary<string, double> FamilySpeeds { get; init; } = new Dictionary<string, double>();
    public DefinitionClockDocument? Clock { get; init; }
    public DefinitionModuleSlotsDocument? ModuleSlots { get; init; }
    public DefinitionPowerDocument? Power { get; init; }

    /// <summary>The items a node of this machine and recipe takes in: the recipe inputs, then the power item.</summary>
    public IReadOnlyList<string> InputItemIdsFor(DefinitionRecipeDocument recipe) =>
        recipe.Inputs.Select(stack => stack.ItemId).Concat(Power is { } power ? [power.ItemId] : []).ToArray();

    /// <summary>The speed this machine crafts the recipe at: the speed of the recipe family it lists, else <see cref="Speed"/>.</summary>
    public double SpeedFor(DefinitionRecipeDocument recipe) =>
        recipe.Families.Where(FamilySpeeds.ContainsKey).Select(family => FamilySpeeds[family]).DefaultIfEmpty(Speed).First();
}

public sealed record DefinitionRecipeDocument {
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Icon { get; init; }
    public IReadOnlyList<string> Families { get; init; } = [];
    public IReadOnlyList<ModuleEffect> ForbiddenEffects { get; init; } = [];
    public DefinitionRecipePowerDocument? Power { get; init; }
    public required IReadOnlyList<string> MachineIds { get; init; }
    public required double Duration { get; init; }
    public required IReadOnlyList<DefinitionStackDocument> Inputs { get; init; }
    public required IReadOnlyList<DefinitionStackDocument> Outputs { get; init; }
}

public sealed record DefinitionStackDocument {
    public required string ItemId { get; init; }
    public required double Amount { get; init; }
    public double Chance { get; init; } = 1;
}
