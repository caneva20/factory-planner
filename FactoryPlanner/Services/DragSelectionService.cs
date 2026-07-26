using FactoryPlanner.Models;

namespace FactoryPlanner.Services;

public readonly record struct NodeSelectionBounds(Node Node, Position Position, double Width, double Height);

public sealed class DragSelectionService {
    public IReadOnlyList<Node> SelectedNodes { get; private set; } = [];

    public event Action<IReadOnlyList<Node>>? SelectionChanged;

    public void Select(Node node) {
        SetSelection([node]);
    }

    public void Toggle(Node node) {
        var selectedNodes = SelectedNodes.ToList();

        if (!selectedNodes.Remove(node)) {
            selectedNodes.Add(node);
        }

        SetSelection(selectedNodes.AsReadOnly());
    }

    public void Select(
        Position start,
        Position end,
        IEnumerable<NodeSelectionBounds> candidates,
        IEnumerable<Node>? retainedNodes = null
    ) {
        var left = Math.Min(start.X, end.X);
        var top = Math.Min(start.Y, end.Y);
        var right = Math.Max(start.X, end.X);
        var bottom = Math.Max(start.Y, end.Y);

        var selectedNodes = (retainedNodes ?? [])
            .Concat(candidates
                .Where(candidate =>
                    candidate.Position.X <= right
                    && candidate.Position.X + candidate.Width >= left
                    && candidate.Position.Y <= bottom
                    && candidate.Position.Y + candidate.Height >= top
                )
                .Select(candidate => candidate.Node))
            .Distinct()
            .ToList()
            .AsReadOnly();

        SetSelection(selectedNodes);
    }

    public void Clear() {
        SetSelection([]);
    }

    private void SetSelection(IReadOnlyList<Node> selectedNodes) {
        if (SelectedNodes.SequenceEqual(selectedNodes)) {
            return;
        }

        SelectedNodes = selectedNodes;
        SelectionChanged?.Invoke(SelectedNodes);
    }
}
