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
        var results = new List<SolveResult> { Unsolved(snapshot.Diagnostics) };
        var lines = new List<PlanLineResult>();
        var overflow = new List<ComputedSurplusOutlet>();
        foreach (var line in snapshot.Lines) {
            var (result, lineOverflow) = CalculateLine(line);
            results.Add(result);
            lines.Add(new PlanLineResult(result, line.NodeIds));
            overflow.AddRange(lineOverflow);
        }
        return new PlanCalculationResult(SolveResultMerger.Merge(results), lines, snapshot.Elements, overflow,
            snapshot.Ports);
    }

    private (SolveResult Result, IReadOnlyList<ComputedSurplusOutlet> Overflow) CalculateLine(PlanCalculationLine line) {
        if (line.Request is not { } request) {
            return (Unsolved(line.Diagnostics), []);
        }

        var result = _solve(request);
        IReadOnlyList<ComputedSurplusOutlet> overflow = [];
        if (result.Status == SolveStatus.Infeasible && line.OverflowOutlets.Count > 0) {
            var retry = request with {
                Graph = request.Graph with {
                    SurplusOutlets = Array.AsReadOnly<SurplusOutlet>([.. request.Graph.SurplusOutlets, .. line.OverflowOutlets])
                }
            };
            result = _solve(retry);
            if (result.Graph is { } graph) {
                var overflowIds = line.OverflowOutlets.Select(outlet => outlet.Id).ToHashSet();
                overflow = Array.AsReadOnly(graph.SurplusOutlets
                    .Where(outlet => overflowIds.Contains(outlet.Id)
                        && outlet.FlowRate > request.Options.NumericPolicy.NearZeroThreshold)
                    .ToArray());
            }
        }

        var diagnostics = line.Diagnostics.Concat(result.Diagnostics).ToList();
        diagnostics.AddRange(overflow.Select(outlet => new SolveDiagnostic(
            PlanDiagnosticCodes.Overflow, DiagnosticSeverity.Warning, "Output exceeds demand.",
            [new GraphElementReference(GraphElementKind.SurplusOutlet, outlet.Id)])));
        return (result with { Diagnostics = diagnostics.AsReadOnly() }, overflow);
    }

    private static SolveResult Unsolved(IReadOnlyList<SolveDiagnostic> diagnostics) {
        var status = diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            ? SolveStatus.InvalidRequest
            : SolveStatus.Optimal;
        return new SolveResult(status, null, diagnostics, []);
    }
}
