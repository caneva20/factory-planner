using FactoryPlanner.Models;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Commands;

/// <summary>Removes nodes together with what the removal cascades into: their connections and their
/// group membership. Undo puts the same instances back at their original list positions.</summary>
public sealed class RemoveNodesCommand : IUndoableCommand {
    private readonly NodeService _nodes;
    private readonly NodeConnectionService _connections;
    private readonly NodeGroupService _groups;
    private readonly IReadOnlyList<Node> _targets;
    private List<(Node Node, int Index)> _removedNodes = [];
    private List<(NodeConnection Connection, int Index)> _removedConnections = [];
    private IReadOnlyList<NodeGroupState> _groupsBefore = [];

    public PlanChangeKind Change => PlanChangeKind.Content;

    /// <summary>True when none of the requested nodes are in the plan, so executing would do nothing.</summary>
    public bool IsEmpty => _targets.Count == 0;

    public RemoveNodesCommand(
        NodeService nodes,
        NodeConnectionService connections,
        NodeGroupService groups,
        IEnumerable<Node> targets
    ) {
        _nodes = nodes;
        _connections = connections;
        _groups = groups;
        _targets = [.. targets.Distinct().Where(nodes.Nodes.Contains)];
    }

    public void Execute() {
        var removed = _targets.ToHashSet();

        _removedNodes = [.. _targets.Select(node => (node, _nodes.Nodes.IndexOf(node))).OrderBy(entry => entry.Item2)];
        _removedConnections = [
            .. _connections.Connections
                .Select((connection, index) => (connection, index))
                .Where(entry => removed.Contains(entry.connection.InputNode)
                    || removed.Contains(entry.connection.OutputNode))
        ];
        _groupsBefore = _groups.CaptureState();

        foreach (var (node, _) in _removedNodes) {
            _nodes.Remove(node);
        }

        _groups.RemoveFromGroups(removed);
    }

    public void Undo() {
        foreach (var (node, index) in _removedNodes) {
            _nodes.Insert(index, node);
        }

        foreach (var (connection, index) in _removedConnections) {
            if (!_connections.AddConnection(connection, index)) {
                throw new InvalidOperationException("A removed connection could not be restored.");
            }
        }

        _groups.RestoreState(_groupsBefore);
    }
}
