using FactoryGraph.Contracts;

namespace FactoryPlanner.Calculation;

public static class PlanDiagnosticCodes {
    public const string InvalidSettings = "planner.invalid-settings";
    public const string InvalidIdentity = "planner.invalid-identity";
    public const string InvalidRecipe = "planner.invalid-recipe";
    public const string InvalidBoundary = "planner.invalid-boundary";
    public const string InvalidConnection = "planner.invalid-connection";
    public const string DisconnectedBoundary = "planner.disconnected-boundary";
    public const string MissingSupply = "planner.missing-supply";
    public const string Overflow = "planner.overflow";
    public const string CalculationFailed = "planner.calculation-failed";
}

public sealed record PlanElementReference(Guid NodeId, Guid? PortId = null, Guid? ConnectionId = null);

public sealed record PlanCalculationSnapshot(
    SolveRequest? Request,
    IReadOnlyList<SurplusOutlet> OverflowOutlets,
    IReadOnlyDictionary<GraphElementReference, PlanElementReference> Elements,
    IReadOnlyList<SolveDiagnostic> Diagnostics);

public sealed record PlanCalculationResult(
    SolveResult Solve,
    IReadOnlyDictionary<GraphElementReference, PlanElementReference> Elements,
    IReadOnlyList<ComputedSurplusOutlet> Overflow);
