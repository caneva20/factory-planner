using FactoryPlanner.Models;

namespace FactoryPlanner.Services;

/// <summary>A group's identity, name, color and member order at one moment.</summary>
public sealed record NodeGroupState(NodeGroup Group, string Name, NodeGroupColor Color, IReadOnlyList<Node> Nodes) {
    public bool Equals(NodeGroupState? other) {
        return other != null
            && Group == other.Group
            && Name == other.Name
            && Color == other.Color
            && Nodes.SequenceEqual(other.Nodes);
    }

    public override int GetHashCode() => HashCode.Combine(Group, Name, Color);
}
