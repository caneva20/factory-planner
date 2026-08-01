namespace FactoryPlanner.Persistence;

public sealed record WorkspaceManifestDocument {
    public const int CurrentSchemaVersion = 1;

    public required int SchemaVersion { get; init; }
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required GameReferenceDocument Game { get; init; }
    public IReadOnlyList<Guid> PlanIds { get; init; } = [];
    public Guid? SelectedPlanId { get; init; }
    public IReadOnlyList<PlanViewportDocument> PlanViewports { get; init; } = [];
}

public sealed record PlanViewportDocument {
    public required Guid PlanId { get; init; }
    public required double PanX { get; init; }
    public required double PanY { get; init; }
    public required double Zoom { get; init; }
}
