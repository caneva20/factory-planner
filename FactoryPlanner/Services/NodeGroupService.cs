using FactoryPlanner.Models;

namespace FactoryPlanner.Services;

public sealed class NodeGroupService {
    private static readonly NodeGroupColor[] GroupColors = Enum.GetValues<NodeGroupColor>();

    private readonly List<NodeGroup> _groups;
    private readonly Dictionary<Node, NodeGroup> _groupsByNode = [];
    private int _nextGroupNumber = 1;
    private NodeGroupColor? _lastAssignedColor;

    public IReadOnlyList<NodeGroup> Groups => _groups;

    public event Action<NodeGroup>? GroupAdded;
    public event Action<NodeGroup>? GroupChanged;
    public event Action<NodeGroup>? GroupRemoved;

    public NodeGroupService() : this([]) {
    }

    public NodeGroupService(List<NodeGroup> groups) {
        _groups = groups;

        foreach (var group in groups) {
            foreach (var node in group.Nodes) {
                if (!_groupsByNode.TryAdd(node, group)) {
                    throw new ArgumentException("A node cannot belong to more than one group.", nameof(groups));
                }
            }
        }

        var existingNames = groups.Select(group => group.Name).ToHashSet(StringComparer.Ordinal);

        while (existingNames.Contains($"Group {_nextGroupNumber}")) {
            _nextGroupNumber++;
        }

        if (groups.Count > 0) {
            _lastAssignedColor = groups[^1].Color;
        }
    }

    public NodeGroup? CreateGroup(IEnumerable<Node> nodes) {
        var selectedNodes = nodes.Distinct().ToList();

        if (selectedNodes.Count == 0) {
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

        var newGroup = new NodeGroup(
            selectedNodes,
            $"Group {_nextGroupNumber++}",
            NextGroupColor()
        );

        foreach (var node in selectedNodes) {
            _groupsByNode[node] = newGroup;
        }

        _groups.Add(newGroup);
        GroupAdded?.Invoke(newGroup);

        return newGroup;
    }

    public bool RenameGroup(NodeGroup group, string name) {
        var trimmedName = name.Trim();

        if (!_groups.Contains(group) || trimmedName.Length == 0 || group.Name == trimmedName) {
            return false;
        }

        group.Rename(trimmedName);
        GroupChanged?.Invoke(group);

        return true;
    }

    public bool SetGroupColor(NodeGroup group, NodeGroupColor color) {
        if (!_groups.Contains(group) || group.Color == color) {
            return false;
        }

        group.SetColor(color);
        GroupChanged?.Invoke(group);

        return true;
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

    public IReadOnlyList<NodeGroupState> CaptureState() {
        return [.. _groups.Select(group => new NodeGroupState(group, group.Name, group.Color, [.. group.Nodes]))];
    }

    /// <summary>Returns the groups to a captured state in place, keeping group instances. Groups missing
    /// from the state are removed, groups missing from the service are re-added in the captured order,
    /// and changed groups are updated; each raises its event after all data is consistent.</summary>
    public void RestoreState(IReadOnlyList<NodeGroupState> state) {
        var previous = _groups.ToHashSet();
        var current = CaptureState().ToDictionary(captured => captured.Group);
        var kept = state.Select(entry => entry.Group).ToHashSet();
        var removed = _groups.Where(group => !kept.Contains(group)).ToList();
        var added = new List<NodeGroup>();
        var changed = new List<NodeGroup>();

        foreach (var entry in state) {
            if (!previous.Contains(entry.Group)) {
                added.Add(entry.Group);
            } else if (!entry.Equals(current[entry.Group])) {
                changed.Add(entry.Group);
            }

            entry.Group.Restore(entry.Name, entry.Color, entry.Nodes);
        }

        _groups.Clear();
        _groups.AddRange(state.Select(entry => entry.Group));
        _groupsByNode.Clear();

        foreach (var group in _groups) {
            foreach (var node in group.Nodes) {
                _groupsByNode[node] = group;
            }
        }

        foreach (var group in removed) {
            GroupRemoved?.Invoke(group);
        }

        foreach (var group in added) {
            GroupAdded?.Invoke(group);
        }

        foreach (var group in changed) {
            GroupChanged?.Invoke(group);
        }
    }

    private NodeGroupColor NextGroupColor() {
        var colorIndex = Random.Shared.Next(
            GroupColors.Length - (_lastAssignedColor == null ? 0 : 1)
        );

        if (_lastAssignedColor is { } previousColor && colorIndex >= Array.IndexOf(GroupColors, previousColor)) {
            colorIndex++;
        }

        var color = GroupColors[colorIndex];
        _lastAssignedColor = color;

        return color;
    }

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
