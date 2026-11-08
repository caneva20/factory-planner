using FactoryPlanner.Models;

namespace FactoryPlanner.Persistence;

public sealed record PlanDocument {
    public const int CurrentSchemaVersion = 2;

    public required int SchemaVersion { get; init; }
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required GameReferenceDocument Game { get; init; }
    public IReadOnlyList<NodeDocument> Nodes { get; init; } = [];
    public IReadOnlyList<ConnectionDocument> Connections { get; init; } = [];
    public IReadOnlyList<NodeGroupDocument> Groups { get; init; } = [];
}

public sealed record GameReferenceDocument {
    public required string GameId { get; init; }
    public required string VersionId { get; init; }
    public required string VariantId { get; init; }
}

public sealed record NodeDocument {
    public required Guid Id { get; init; }
    public required string MachineId { get; init; }
    public required string RecipeId { get; init; }
    public required PositionDocument Position { get; init; }
    public decimal MachineCount { get; init; } = 1;
    public NodeOrientation Orientation { get; init; }
    public IReadOnlyList<PortDocument> InputPorts { get; init; } = [];
    public IReadOnlyList<PortDocument> OutputPorts { get; init; } = [];
}

public sealed record PositionDocument {
    public required double X { get; init; }
    public required double Y { get; init; }
}

public sealed record PortDocument {
    public required Guid Id { get; init; }
}

public sealed record ConnectionDocument {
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
