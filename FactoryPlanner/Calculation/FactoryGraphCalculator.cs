using FactoryGraph;
using FactoryGraph.Contracts;

namespace FactoryPlanner.Calculation;

public sealed class FactoryGraphCalculator {
    private readonly Func<SolveRequest, SolveResult> _solve;

    public FactoryGraphCalculator() : this(request => FactoryGraphProcessorFactory.Create().Solve(request)) { }

    public FactoryGraphCalculator(Func<SolveRequest, SolveResult> solve) {
        _solve = solve;
    }

    public PlanCalculationResult Calculate(PlanCalculationSnapshot snapshot) {
        if (snapshot.Request is not { } request) {
            return new PlanCalculationResult(
                new SolveResult(SolveStatus.InvalidRequest, null, snapshot.Diagnostics, []), snapshot.Elements, []);
        }

        var result = _solve(request);
        IReadOnlyList<ComputedSurplusOutlet> overflow = [];
        if (result.Status == SolveStatus.Infeasible && snapshot.OverflowOutlets.Count > 0) {
            var retry = request with {
                Graph = request.Graph with {
                    SurplusOutlets = Array.AsReadOnly<SurplusOutlet>([.. request.Graph.SurplusOutlets, .. snapshot.OverflowOutlets])
                }
            };
            result = _solve(retry);
            if (result.Graph is { } graph) {
                var overflowIds = snapshot.OverflowOutlets.Select(outlet => outlet.Id).ToHashSet();
                overflow = Array.AsReadOnly(graph.SurplusOutlets
                    .Where(outlet => overflowIds.Contains(outlet.Id)
                        && outlet.FlowRate > request.Options.NumericPolicy.NearZeroThreshold)
                    .ToArray());
            }
        }

        var diagnostics = snapshot.Diagnostics.Concat(result.Diagnostics).ToList();
        diagnostics.AddRange(overflow.Select(outlet => new SolveDiagnostic(
            PlanDiagnosticCodes.Overflow, DiagnosticSeverity.Warning, "Output exceeds connected demand.",
            [new GraphElementReference(GraphElementKind.SurplusOutlet, outlet.Id)])));
        return new PlanCalculationResult(result with { Diagnostics = diagnostics.AsReadOnly() }, snapshot.Elements, overflow);
    }
}
