using FactoryGraph.Contracts;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using System.Collections.Frozen;

namespace FactoryPlanner.Calculation;

public sealed class PlanCalculationService : IPlanCalculationService {
    private sealed record Input(PlanCalculationSnapshot Snapshot) : IPlanCalculationInput;

    private readonly PlanCalculationSnapshotFactory _snapshots;
    private readonly FactoryGraphCalculator _calculator;

    public PlanCalculationService(GameDefinitionDocument definition, FactoryGraphCalculator? calculator = null) {
        _snapshots = new PlanCalculationSnapshotFactory(definition);
        _calculator = calculator ?? new FactoryGraphCalculator();
    }

    public IPlanCalculationInput Capture(Plan plan) => new Input(_snapshots.Capture(plan));

    public PlanCalculationFeedback Calculate(IPlanCalculationInput input) {
        var result = _calculator.Calculate(((Input)input).Snapshot);
        var diagnostics = ToDiagnostics(result.Solve, result.Elements);
        var graphs = result.Lines.Select(line => new PlanGraphFeedback(
            ToStatus(line.Solve.Status), line.NodeIds, ToDiagnostics(line.Solve, result.Elements))).ToArray();

        var counts = new Dictionary<Guid, decimal>();
        if (result.Solve.Graph is { } graph) {
            foreach (var group in graph.MachineGroups) {
                if (!double.IsFinite(group.EffectiveMachineCount) || group.EffectiveMachineCount < 0) {
                    return PlanCalculationFeedback.Failure();
                }
                try {
                    counts.Add(group.Id, checked((decimal)group.EffectiveMachineCount));
                } catch (OverflowException) {
                    return PlanCalculationFeedback.Failure();
                }
            }
        }
        return new PlanCalculationFeedback(ToStatus(result.Solve.Status), counts.ToFrozenDictionary(), diagnostics) {
            Graphs = graphs
        };
    }

    private static PlanCalculationStatus ToStatus(SolveStatus status) => status switch {
        SolveStatus.Optimal => PlanCalculationStatus.Optimal,
        SolveStatus.Feasible => PlanCalculationStatus.Feasible,
        SolveStatus.InvalidRequest => PlanCalculationStatus.InvalidPlan,
        SolveStatus.Infeasible => PlanCalculationStatus.Infeasible,
        SolveStatus.Unbounded => PlanCalculationStatus.Unbounded,
        _ => PlanCalculationStatus.Failed
    };

    private static IReadOnlyList<PlanDiagnostic> ToDiagnostics(SolveResult solve,
        IReadOnlyDictionary<GraphElementReference, PlanElementReference> elements) =>
        solve.Diagnostics.Select(diagnostic => new PlanDiagnostic(
            diagnostic.Code,
            diagnostic.Severity switch {
                DiagnosticSeverity.Information => PlanDiagnosticSeverity.Information,
                DiagnosticSeverity.Warning => PlanDiagnosticSeverity.Warning,
                _ => PlanDiagnosticSeverity.Error
            },
            diagnostic.Message,
            Array.AsReadOnly(diagnostic.Elements.Where(elements.ContainsKey)
                .Select(element => elements[element]).Distinct().ToArray()))).ToArray();
}
