using FactoryPlanner.Models;

namespace FactoryPlanner.Services;

public readonly record struct NodeSelectionBounds(Node Node, Position Position, double Width, double Height);

public sealed class EditorSelectionService {
    public IReadOnlyList<IEditorItem> Selection { get; private set; } = [];
    public IReadOnlyList<Node> SelectedNodes { get; private set; } = [];
    public IEditorItem? Target { get; private set; }

    public event Action<IReadOnlyList<IEditorItem>>? SelectionChanged;
    public event Action<IEditorItem?>? TargetChanged;

    public void Select(IEditorItem item) {
        SetSelection([item]);
    }

    public void Toggle(IEditorItem item) {
        var selection = Selection.ToList();

        if (!selection.Remove(item)) {
            selection.Add(item);
        }

        SetSelection(selection);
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

    public void ClearSelection() {
        SetSelection([]);
    }

    public void SetTarget(IEditorItem? target) {
        if (ReferenceEquals(Target, target)) {
            return;
        }

        Target = target;
        TargetChanged?.Invoke(Target);
    }

    public void Forget(IEditorItem item) {
        if (Selection.Contains(item)) {
            SetSelection(Selection.Where(selectedItem => selectedItem != item).ToList());
        }

        if (ReferenceEquals(Target, item)) {
            SetTarget(null);
        }
    }

    private void SetSelection(IReadOnlyList<IEditorItem> selection) {
        if (Selection.SequenceEqual(selection)) {
            return;
        }

        Selection = selection;
        SelectedNodes = selection.OfType<Node>().ToList();
        SelectionChanged?.Invoke(Selection);
    }
}
