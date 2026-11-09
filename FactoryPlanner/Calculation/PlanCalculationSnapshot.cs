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

/// <summary>
///     One group of nodes joined by connections. A line solves independently of the others.
/// </summary>
/// <param name="Request">The solve request, or <c>null</c> when the line has an error or no recipe to solve.</param>
public sealed record PlanCalculationLine(
    SolveRequest? Request,
    IReadOnlyList<SurplusOutlet> OverflowOutlets,
    IReadOnlyList<SolveDiagnostic> Diagnostics);

/// <param name="Lines">The independently solved lines of the plan.</param>
/// <param name="Diagnostics">The diagnostics that apply to the whole plan. An error here blocks every line.</param>
public sealed record PlanCalculationSnapshot(
    IReadOnlyList<PlanCalculationLine> Lines,
    IReadOnlyDictionary<GraphElementReference, PlanElementReference> Elements,
    IReadOnlyList<SolveDiagnostic> Diagnostics);

public sealed record PlanCalculationResult(
    SolveResult Solve,
    IReadOnlyDictionary<GraphElementReference, PlanElementReference> Elements,
    IReadOnlyList<ComputedSurplusOutlet> Overflow);
