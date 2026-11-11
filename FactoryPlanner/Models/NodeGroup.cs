namespace FactoryPlanner.Models;

public sealed class NodeGroup : IEditorItem {
    private readonly List<Node> _nodes;

    public NodeGroup(IEnumerable<Node> nodes, string name, NodeGroupColor color)
        : this(Guid.NewGuid(), nodes, name, color) {
    }

    public Guid Id { get; }
    public IReadOnlyList<Node> Nodes => _nodes;
    public string Name { get; private set; }
    public NodeGroupColor Color { get; private set; }

    public NodeGroup(Guid id, IEnumerable<Node> nodes, string name, NodeGroupColor color) {
        if (id == Guid.Empty) {
            throw new ArgumentException("A group identity is required.", nameof(id));
        }

        Id = id;
        _nodes = [.. nodes];
        Name = name;
        Color = color;
    }

    internal void Rename(string name) {
        Name = name;
    }

    internal void SetColor(NodeGroupColor color) {
        Color = color;
    }

    internal void Restore(string name, NodeGroupColor color, IEnumerable<Node> nodes) {
        Name = name;
        Color = color;
        var restoredNodes = nodes.ToList();
        _nodes.Clear();
        _nodes.AddRange(restoredNodes);
    }

    internal void Add(IEnumerable<Node> nodes) {
        _nodes.AddRange(nodes);
    }

    internal void Remove(IEnumerable<Node> nodes) {
        var removedNodes = nodes.ToHashSet();
        _nodes.RemoveAll(removedNodes.Contains);
    }
}
