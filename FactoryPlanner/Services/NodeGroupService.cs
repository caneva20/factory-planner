using FactoryPlanner.Models;

namespace FactoryPlanner.Services;

public sealed class NodeGroupService {
    private readonly List<NodeGroup> _groups = [];
    private readonly Dictionary<Node, NodeGroup> _groupsByNode = [];

    public IReadOnlyList<NodeGroup> Groups => _groups;

    public event Action<NodeGroup>? GroupAdded;
    public event Action<NodeGroup>? GroupChanged;
    public event Action<NodeGroup>? GroupRemoved;

    public NodeGroup? CreateGroup(IEnumerable<Node> nodes) {
        var selectedNodes = nodes.Distinct().ToList();

        if (selectedNodes.Count < 2) {
            return null;
        }

        var existingGroups = selectedNodes
            .Select(GetGroup)
            .OfType<NodeGroup>()
            .Distinct()
            .ToList();

        if (
            existingGroups.Count == 1
            && existingGroups[0].Nodes.Count == selectedNodes.Count
            && existingGroups[0].Nodes.All(selectedNodes.Contains)
        ) {
            return existingGroups[0];
        }

        RemoveFromCurrentGroups(selectedNodes);

        var newGroup = new NodeGroup(selectedNodes);

        foreach (var node in selectedNodes) {
            _groupsByNode[node] = newGroup;
        }

        _groups.Add(newGroup);
        GroupAdded?.Invoke(newGroup);

        return newGroup;
    }

    public bool AddToGroup(NodeGroup group, IEnumerable<Node> nodes) {
        if (!_groups.Contains(group)) {
            return false;
        }

        var addedNodes = nodes
            .Distinct()
            .Where(node => GetGroup(node) != group)
            .ToList();

        if (addedNodes.Count == 0) {
            return false;
        }

        RemoveFromCurrentGroups(addedNodes);
        group.Add(addedNodes);

        foreach (var node in addedNodes) {
            _groupsByNode[node] = group;
        }

        GroupChanged?.Invoke(group);

        return true;
    }

    public bool RemoveFromGroups(IEnumerable<Node> nodes) {
        var groupedNodes = nodes
            .Distinct()
            .Where(node => GetGroup(node) != null)
            .ToList();

        if (groupedNodes.Count == 0) {
            return false;
        }

        RemoveFromCurrentGroups(groupedNodes);

        return true;
    }

    public NodeGroup? GetGroup(Node node) => _groupsByNode.GetValueOrDefault(node);

    private void RemoveFromCurrentGroups(IReadOnlyCollection<Node> nodes) {
        var affectedGroups = nodes
            .Select(GetGroup)
            .OfType<NodeGroup>()
            .Distinct()
            .ToList();

        foreach (var node in nodes) {
            _groupsByNode.Remove(node);
        }

        foreach (var group in affectedGroups) {
            group.Remove(nodes);

            if (group.Nodes.Count == 0) {
                _groups.Remove(group);
                GroupRemoved?.Invoke(group);
            } else {
                GroupChanged?.Invoke(group);
            }
        }
    }
}
