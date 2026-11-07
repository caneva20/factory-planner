using FactoryPlanner.Models;

namespace FactoryPlanner.Sessions;

public sealed record PlanImportPreview(
    Guid SourcePlanId,
    string Name,
    GameReference Game,
    bool IsMismatched
) {
    public string GameDisplay => Game.ToDisplayString();
}

public sealed record FactoryPlanImportPreview(
    string FactoryName,
    IReadOnlyList<PlanImportPreview> Plans
);
