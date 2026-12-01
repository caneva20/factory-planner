namespace FactoryPlanner.Definitions;

public sealed record RepositoryIndexDocument {
    public const int CurrentSchemaVersion = 1;

    public required int SchemaVersion { get; init; }
    public required string Id { get; init; }
    public required string Name { get; init; }
    public IReadOnlyList<string> RequiredFeatures { get; init; } = [];
    public IReadOnlyList<IndexGameDocument> Games { get; init; } = [];
    public IReadOnlyList<IndexIconPackDocument> IconPacks { get; init; } = [];
    public IReadOnlyList<IndexIntegrationDocument> Integrations { get; init; } = [];
    public IReadOnlyList<IndexExtractorDocument> Extractors { get; init; } = [];
}

/// <summary>A game's extractor in the catalog: where to get the latest release and how to use it.</summary>
public sealed record IndexExtractorDocument {
    public required string GameId { get; init; }
    public required string Name { get; init; }
    public required string SourceId { get; init; }
    public required string Version { get; init; }
    public required string Download { get; init; }
    public required string Guide { get; init; }
    public string? Art { get; init; }
}

/// <summary>
/// A game's extractor folders per OS, for mods that cannot write to the local-sources folder.
/// Folders may start with <c>~</c> or contain <c>%VARIABLE%</c> references.
/// </summary>
public sealed record IndexIntegrationDocument {
    public required string GameId { get; init; }
    public IReadOnlyList<string> WindowsFolders { get; init; } = [];
    public IReadOnlyList<string> LinuxFolders { get; init; } = [];

    public IEnumerable<string> FoldersFor(bool windows) =>
        (windows ? WindowsFolders : LinuxFolders).Select(Expand);

    private static string Expand(string folder) {
        var expanded = Environment.ExpandEnvironmentVariables(folder);
        if (expanded != "~" && !expanded.StartsWith("~/", StringComparison.Ordinal)) return expanded;
        return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + expanded[1..];
    }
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
