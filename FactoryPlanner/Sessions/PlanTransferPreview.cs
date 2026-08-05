using FactoryPlanner.Models;

namespace FactoryPlanner.Sessions;

public sealed record PlanImportPreview(
    Guid SourcePlanId,
    string Name,
    GameReference Game,
    bool IsMismatched
) {
    public string GameDisplay => $"{Game.GameId} / {Game.VersionId} / {Game.VariantId}";
}

public sealed record FactoryPlanImportPreview(
    string FactoryName,
    IReadOnlyList<PlanImportPreview> Plans
);
