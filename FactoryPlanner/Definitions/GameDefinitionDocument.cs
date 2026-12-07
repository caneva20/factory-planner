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
    public required IReadOnlyList<DefinitionMachineDocument> Machines { get; init; }
    public required IReadOnlyList<DefinitionRecipeDocument> Recipes { get; init; }
}

public sealed record DefinitionGameDocument {
    public required string Id { get; init; }
    public required string Version { get; init; }
    public required string Variant { get; init; }
}

public sealed record DefinitionItemDocument {
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Icon { get; init; }
}

public sealed record DefinitionMachineDocument {
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Icon { get; init; }
    public double Speed { get; init; } = 1;
    public IReadOnlyDictionary<string, double> FamilySpeeds { get; init; } = new Dictionary<string, double>();

    /// <summary>The speed this machine crafts the recipe at: the speed of the recipe family it lists, else <see cref="Speed"/>.</summary>
    public double SpeedFor(DefinitionRecipeDocument recipe) =>
        recipe.Families.Where(FamilySpeeds.ContainsKey).Select(family => FamilySpeeds[family]).DefaultIfEmpty(Speed).First();
}

public sealed record DefinitionRecipeDocument {
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Icon { get; init; }
    public IReadOnlyList<string> Families { get; init; } = [];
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
