namespace FactoryPlanner.Sessions;

public sealed record PreviewNode(double X, double Y);

public sealed record PreviewConnection(int OutputNodeIndex, int InputNodeIndex);

public sealed record PlanPreview(
    IReadOnlyList<PreviewNode> Nodes,
    IReadOnlyList<PreviewConnection> Connections
);

public sealed record FactoryPreview(IReadOnlyList<string> PlanNames, PlanPreview? SelectedPlan) {
    public static FactoryPreview Empty { get; } = new([], null);
}
