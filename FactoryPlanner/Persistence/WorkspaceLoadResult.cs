using FactoryPlanner.Definitions;
using FactoryPlanner.Models;

namespace FactoryPlanner.Persistence;

public sealed record PlanViewportState {
    public required Guid PlanId { get; init; }
    public required double PanX { get; init; }
    public required double PanY { get; init; }
    public required double Zoom { get; init; }
}

public sealed record WorkspaceManifestState {
    public required FactoryWorkspace Workspace { get; init; }
    public required DefinitionSource Definition { get; init; }
    public Guid? SelectedPlanId { get; init; }
    public IReadOnlyList<PlanViewportState> PlanViewports { get; init; } = [];
}

public abstract record PlanLoadResult(Guid PlanId);

public sealed record LoadedPlanResult(Plan Plan) : PlanLoadResult(Plan.Id);

public sealed record UnavailablePlanResult(Guid PlanId, string Reason)
    : PlanLoadResult(PlanId);

public sealed record WorkspaceLoadResult {
    public required FactoryWorkspace Workspace { get; init; }
    public required DefinitionSource Definition { get; init; }
    public required GameDefinitionDocument Document { get; init; }
    public Guid? SelectedPlanId { get; init; }
    public IReadOnlyList<PlanViewportState> PlanViewports { get; init; } = [];
    public IReadOnlyList<PlanLoadResult> ActivePlans { get; init; } = [];
    public IReadOnlyList<PlanLoadResult> TrashedPlans { get; init; } = [];
}
