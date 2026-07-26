namespace FactoryPlanner.Models;

public sealed class NodeGroup(IEnumerable<Node> nodes) {
    private readonly List<Node> _nodes = [.. nodes];

    public IReadOnlyList<Node> Nodes => _nodes;

    internal void Remove(IEnumerable<Node> nodes) {
        var removedNodes = nodes.ToHashSet();
        _nodes.RemoveAll(removedNodes.Contains);
    }
}
