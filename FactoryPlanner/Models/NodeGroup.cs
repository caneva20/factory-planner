namespace FactoryPlanner.Models;

public sealed class NodeGroup(
    IEnumerable<Node> nodes,
    string name,
    NodeGroupColor color
) : IEditorItem {
    private readonly List<Node> _nodes = [.. nodes];

    public IReadOnlyList<Node> Nodes => _nodes;
    public string Name { get; private set; } = name;
    public NodeGroupColor Color { get; private set; } = color;

    internal void Rename(string name) {
        Name = name;
    }

    internal void SetColor(NodeGroupColor color) {
        Color = color;
    }

    internal void Add(IEnumerable<Node> nodes) {
        _nodes.AddRange(nodes);
    }

    internal void Remove(IEnumerable<Node> nodes) {
        var removedNodes = nodes.ToHashSet();
        _nodes.RemoveAll(removedNodes.Contains);
    }
}
