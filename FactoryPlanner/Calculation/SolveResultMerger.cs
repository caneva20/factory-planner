using FactoryGraph.Contracts;

namespace FactoryPlanner.Calculation;

/// <summary>
///     Combines the results of independently solved lines into one plan-wide result.
/// </summary>
internal static class SolveResultMerger {
    /// <summary>
    ///     The merged status is the most severe line status. The merged graph holds only the lines that solved.
    /// </summary>
    public static SolveResult Merge(IReadOnlyList<SolveResult> results) {
        var solved = results.Where(result => result.Graph != null).ToArray();
        var first = solved.FirstOrDefault()?.Graph;
        var graph = first == null ? null : new ComputedFactoryGraph(
            first.Items,
            first.Recipes,
            Concat(solved, g => g.MachineGroups),
            Concat(solved, g => g.Connections),
            Concat(solved, g => g.Supplies),
            Concat(solved, g => g.ProductOutlets),
            Concat(solved, g => g.SurplusOutlets),
            Concat(solved, g => g.Targets));
        return new SolveResult(
            results.MaxBy(result => Severity(result.Status))!.Status,
            graph,
            results.SelectMany(result => result.Diagnostics).ToArray(),
            results.SelectMany(result => result.Bottlenecks).ToArray()) {
            Analysis = new SolveAnalysis(results.SelectMany(result => result.Analysis.CyclicComponents).ToArray())
        };
    }

    private static IReadOnlyList<T> Concat<T>(IEnumerable<SolveResult> solved, Func<ComputedFactoryGraph, IReadOnlyList<T>> select) =>
        solved.SelectMany(result => select(result.Graph!)).ToArray();

    private static int Severity(SolveStatus status) => status switch {
        SolveStatus.Optimal => 0,
        SolveStatus.Feasible => 1,
        SolveStatus.InvalidRequest => 2,
        SolveStatus.Infeasible => 3,
        SolveStatus.Unbounded => 4,
        _ => 5
    };
}
