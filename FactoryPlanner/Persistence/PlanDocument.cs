using FactoryPlanner.Models;
using System.Text.Json.Serialization;

namespace FactoryPlanner.Persistence;

public sealed record PlanDocument {
    public const int CurrentSchemaVersion = 4;
    public const int MinimumSchemaVersion = 3;

    public required int SchemaVersion { get; init; }
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required GameReferenceDocument Game { get; init; }
    public required PlanSettings Settings { get; init; }
    public PlanIcon Icon { get; init; } = PlanIcon.Default;
    public IReadOnlyList<NodeDocument> Nodes { get; init; } = [];
    public IReadOnlyList<ConnectionDocument> Connections { get; init; } = [];
    public IReadOnlyList<NodeGroupDocument> Groups { get; init; } = [];
}

public sealed record GameReferenceDocument {
    public required string GameId { get; init; }
    public required string VersionId { get; init; }
    public required string VariantId { get; init; }
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(RecipeNodeDocument), "recipe")]
[JsonDerivedType(typeof(SupplyNodeDocument), "supply")]
[JsonDerivedType(typeof(TargetNodeDocument), "target")]
public abstract record NodeDocument {
    public required Guid Id { get; init; }
    public required PositionDocument Position { get; init; }
    public NodeOrientation Orientation { get; init; }
    public bool Mirrored { get; init; }
    public IReadOnlyList<PortDocument> InputPorts { get; init; } = [];
    public IReadOnlyList<PortDocument> OutputPorts { get; init; } = [];
}

public sealed record RecipeNodeDocument : NodeDocument {
    public required string MachineId { get; init; }
    public required string RecipeId { get; init; }
    public decimal MachineCount { get; init; } = 1;
    public decimal Clock { get; init; } = 1;
    public IReadOnlyDictionary<string, int> Modules { get; init; } = new Dictionary<string, int>();
}

public sealed record SupplyNodeDocument : NodeDocument {
    public required string ItemId { get; init; }
    public double? MaximumRate { get; init; }
}

public sealed record TargetNodeDocument : NodeDocument {
    public required string ItemId { get; init; }
    public required double Rate { get; init; }
}

public sealed record PositionDocument {
    public required double X { get; init; }
    public required double Y { get; init; }
}

public sealed record PortDocument {
    public required Guid Id { get; init; }
}

public sealed record ConnectionDocument {
    public required Guid Id { get; init; }
    public IReadOnlyList<PositionDocument> Waypoints { get; init; } = [];
    public required Guid OutputNodeId { get; init; }
    public required Guid OutputPortId { get; init; }
    public required Guid InputNodeId { get; init; }
    public required Guid InputPortId { get; init; }
}

public sealed record NodeGroupDocument {
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required NodeGroupColor Color { get; init; }
    public IReadOnlyList<Guid> NodeIds { get; init; } = [];
}
