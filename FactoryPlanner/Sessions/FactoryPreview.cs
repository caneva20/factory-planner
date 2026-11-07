using FactoryPlanner.Models;

namespace FactoryPlanner.Sessions;

public sealed record PreviewNode(double X, double Y);

public sealed record PreviewConnection(int OutputNodeIndex, int InputNodeIndex);

public sealed record PlanPreview(
    IReadOnlyList<PreviewNode> Nodes,
    IReadOnlyList<PreviewConnection> Connections
) {
    public static PlanPreview From(Plan plan) {
        var indexes = plan.Nodes
            .Select((node, index) => (node, index))
            .ToDictionary(entry => entry.node, entry => entry.index);

        return new PlanPreview(
            plan.Nodes.Select(node => new PreviewNode(node.Position.X, node.Position.Y)).ToArray(),
            plan.Connections
                .Where(connection => indexes.ContainsKey(connection.OutputNode) && indexes.ContainsKey(connection.InputNode))
                .Select(connection => new PreviewConnection(indexes[connection.OutputNode], indexes[connection.InputNode]))
                .ToArray()
        );
    }
}

public sealed record FactoryPreview(IReadOnlyList<string> PlanNames, PlanPreview? SelectedPlan) {
    public static FactoryPreview Empty { get; } = new([], null);
}
