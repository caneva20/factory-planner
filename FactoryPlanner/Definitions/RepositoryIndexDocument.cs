namespace FactoryPlanner.Definitions;

public sealed record RepositoryIndexDocument {
    public const int CurrentSchemaVersion = 1;

    public required int SchemaVersion { get; init; }
    public required string Id { get; init; }
    public required string Name { get; init; }
    public IReadOnlyList<string> RequiredFeatures { get; init; } = [];
    public IReadOnlyList<IndexGameDocument> Games { get; init; } = [];
    public IReadOnlyList<IndexIconPackDocument> IconPacks { get; init; } = [];
}

public sealed record IndexIconPackDocument {
    public required string Url { get; init; }
}

public sealed record IndexGameDocument {
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Icon { get; init; }
    public required IReadOnlyList<IndexVersionDocument> Versions { get; init; }
}

public sealed record IndexVersionDocument {
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required IReadOnlyList<IndexVariantDocument> Variants { get; init; }
}

public sealed record IndexVariantDocument {
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required IndexDefinitionDocument Definition { get; init; }
}

public sealed record IndexDefinitionDocument {
    public required string Url { get; init; }
    public required int Revision { get; init; }
    public required string Sha256 { get; init; }
    public string? MinAppVersion { get; init; }
}
