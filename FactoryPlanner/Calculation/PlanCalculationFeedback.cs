using FactoryPlanner.Models;

namespace FactoryPlanner.Calculation;

public enum PlanCalculationStatus { Optimal, Feasible, InvalidPlan, Infeasible, Unbounded, Failed }
public enum PlanDiagnosticSeverity { Information, Warning, Error }

public sealed record PlanDiagnostic(
    string Code, PlanDiagnosticSeverity Severity, string Message, IReadOnlyList<PlanElementReference> Elements);

public sealed record PlanCalculationFeedback(
    PlanCalculationStatus Status,
    IReadOnlyDictionary<Guid, decimal> MachineCounts,
    IReadOnlyList<PlanDiagnostic> Diagnostics) {
    public static PlanCalculationFeedback Failure() => new(PlanCalculationStatus.Failed,
        new Dictionary<Guid, decimal>(),
        [new(PlanDiagnosticCodes.CalculationFailed, PlanDiagnosticSeverity.Error, "Calculation failed.", [])]);
}

public interface IPlanCalculationInput;

public interface IPlanCalculationService {
    IPlanCalculationInput Capture(Plan plan);
    PlanCalculationFeedback Calculate(IPlanCalculationInput input);
}
