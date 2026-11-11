using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;

namespace FactoryPlanner.UI.Commands;

public sealed class AddConnectionCommand(NodeConnectionService connections, NodeConnection connection)
    : IUndoableCommand {
    public PlanChangeKind Change => PlanChangeKind.Content;

    public void Execute() {
        if (!connections.AddConnection(connection)) {
            throw new InvalidOperationException("The connection could not be added.");
        }
    }

    public void Undo() => connections.RemoveConnection(connection);
}

public sealed class RemoveConnectionCommand(NodeConnectionService connections, NodeConnection connection)
    : IUndoableCommand {
    private int _index;

    public PlanChangeKind Change => PlanChangeKind.Content;

    public void Execute() {
        _index = connections.Connections.IndexOf(connection);
        connections.RemoveConnection(connection);
    }

    public void Undo() {
        if (!connections.AddConnection(connection, _index)) {
            throw new InvalidOperationException("The connection could not be restored.");
        }
    }
}

/// <summary>Replaces a connection's waypoints; covers adding, moving and removing a waypoint.</summary>
public sealed class SetWaypointsCommand : IUndoableCommand {
    private readonly NodeConnectionService _connections;
    private readonly NodeConnection _connection;
    private readonly IReadOnlyList<Position> _before;
    private readonly IReadOnlyList<Position> _after;

    public PlanChangeKind Change => PlanChangeKind.Layout;

    public SetWaypointsCommand(
        NodeConnectionService connections,
        NodeConnection connection,
        IEnumerable<Position> before,
        IEnumerable<Position> after
    ) {
        _connections = connections;
        _connection = connection;
        _before = [.. before];
        _after = [.. after];
    }

    public void Execute() => Apply(_after);

    public void Undo() => Apply(_before);

    private void Apply(IReadOnlyList<Position> waypoints) {
        _connection.Waypoints.Clear();
        _connection.Waypoints.AddRange(waypoints);
        _connections.NotifyChanged(_connection);
    }
}
