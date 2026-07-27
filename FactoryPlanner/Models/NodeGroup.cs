namespace FactoryPlanner.Models;

public sealed class NodeGroup(IEnumerable<Node> nodes) : IEditorItem {
    private readonly List<Node> _nodes = [.. nodes];

    public IReadOnlyList<Node> Nodes => _nodes;

    internal void Add(IEnumerable<Node> nodes) {
        _nodes.AddRange(nodes);
    }

    internal void Remove(IEnumerable<Node> nodes) {
        var removedNodes = nodes.ToHashSet();
        _nodes.RemoveAll(removedNodes.Contains);
    }
}
