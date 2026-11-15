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
            Graphs = graphs,
            PortRates = ToPortRates(result.Solve.Graph, result.Ports)
        };
    }

    // The solver balances recipe stacks by item, so ports sharing an item split that item's rate evenly.
    private static IReadOnlyDictionary<Guid, double> ToPortRates(ComputedFactoryGraph? graph,
        IReadOnlyList<PlanPortReference> ports) {
        var rates = new Dictionary<Guid, double>();
        if (graph == null) {
            return rates;
        }

        var groups = graph.MachineGroups.ToDictionary(group => group.Id);
        var supplies = graph.Supplies.ToDictionary(supply => supply.Id);
        var targets = graph.Targets.ToDictionary(target => target.Id);
        var siblings = ports.ToLookup(port => (port.NodeId, port.IsOutput, port.ItemId), port => port.PortId);
        foreach (var port in ports) {
            double? rate = null;
            if (groups.TryGetValue(port.NodeId, out var group)) {
                var itemRates = port.IsOutput ? group.OutputRates : group.InputRates;
                rate = itemRates.Where(itemRate => itemRate.ItemId == port.ItemId).Sum(itemRate => itemRate.Rate)
                    / siblings[(port.NodeId, port.IsOutput, port.ItemId)].Count();
            } else if (port.IsOutput && supplies.TryGetValue(port.NodeId, out var supply)) {
                rate = supply.ProvidedRate;
            } else if (!port.IsOutput && targets.TryGetValue(port.NodeId, out var target)) {
                rate = target.AchievedRate;
            }
            if (rate is { } value && double.IsFinite(value)) {
                rates.Add(port.PortId, value);
            }
        }
        return rates;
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
