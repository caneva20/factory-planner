using FactoryPlanner.Models;

namespace FactoryPlanner.Calculation;

public enum PlanCalculationStatus { Optimal, Feasible, InvalidPlan, Infeasible, Unbounded, Failed }
public enum PlanDiagnosticSeverity { Information, Warning, Error }

public sealed record PlanDiagnostic(
    string Code, PlanDiagnosticSeverity Severity, string Message, IReadOnlyList<PlanElementReference> Elements);

/// <summary>
///     The outcome of one connected graph of the plan, independent of the other graphs.
/// </summary>
public sealed record PlanGraphFeedback(
    PlanCalculationStatus Status,
    IReadOnlyList<Guid> NodeIds,
    IReadOnlyList<PlanDiagnostic> Diagnostics) {
    public bool HasProblem => Status is not (PlanCalculationStatus.Optimal or PlanCalculationStatus.Feasible)
        || Diagnostics.Any(diagnostic => diagnostic.Severity == PlanDiagnosticSeverity.Error);
}

/// <param name="Status">The most severe status of any graph or plan-wide diagnostic.</param>
/// <param name="Graphs">The outcome of each connected graph.</param>
public sealed record PlanCalculationFeedback(
    PlanCalculationStatus Status,
    IReadOnlyDictionary<Guid, decimal> MachineCounts,
    IReadOnlyList<PlanDiagnostic> Diagnostics) {
    public IReadOnlyList<PlanGraphFeedback> Graphs { get; init; } = [];

    /// <summary>
    ///     The planned rate through each port, in items per second, keyed by port ID.
    /// </summary>
    public IReadOnlyDictionary<Guid, double> PortRates { get; init; } = new Dictionary<Guid, double>();

    public static PlanCalculationFeedback Failure() => new(PlanCalculationStatus.Failed,
        new Dictionary<Guid, decimal>(),
        [new(PlanDiagnosticCodes.CalculationFailed, PlanDiagnosticSeverity.Error, "Calculation failed.", [])]);
}

public interface IPlanCalculationInput;

public interface IPlanCalculationService {
    IPlanCalculationInput Capture(Plan plan);
    PlanCalculationFeedback Calculate(IPlanCalculationInput input);
}
