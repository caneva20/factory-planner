using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.UI.Utils;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Services;

public class NodeConnectionService {
    private readonly EventManager<NodeConnection> _connectionAddedManager = new();
    private readonly EventManager<NodeConnection> _connectionRemovedManager = new();
    private readonly EventManager<NodeConnection> _connectionChangedManager = new();
    private readonly NodeService _nodeService;

    public List<NodeConnection> Connections { get; init; } = [];

    public event Action<NodeConnection> OnConnectionChanged
    {
        add => _connectionChangedManager.Add(value);
        remove => _connectionChangedManager.Remove(value);
    }

    public event Action<NodeConnection> OnConnectionAdded
    {
        add => _connectionAddedManager.Add(value);
        remove => _connectionAddedManager.Remove(value);
    }

    public event Action<NodeConnection> OnConnectionRemoved
    {
        add => _connectionRemovedManager.Add(value);
        remove => _connectionRemovedManager.Remove(value);
    }

    public NodeConnectionService(NodeService nodeService) {
        _nodeService = nodeService;
        nodeService.OnNodeRemoved += RemoveConnections;
    }

    public bool CanConnect(IOutputPort outputPort, IInputPort inputPort) {
        var outputNode = _nodeService.GetNodeFromPort(outputPort);
        var inputNode = _nodeService.GetNodeFromPort(inputPort);
        return outputNode != null && inputNode != null
               && outputPort is NodePort { ItemId: { } outputItem }
               && inputPort is NodePort { ItemId: { } inputItem }
               && outputItem == inputItem
               && BoundaryConnections.CanAdd(outputNode, inputNode);
    }

    public bool AddConnection(NodeConnection connection) => AddConnection(connection, Connections.Count);

    public bool AddConnection(NodeConnection connection, int index) {
        if (Connections.Any(existing => existing.Id == connection.Id
                || existing.OutputPort == connection.OutputPort && existing.InputPort == connection.InputPort)
            || _nodeService.GetNodeFromPort(connection.OutputPort) != connection.OutputNode
            || _nodeService.GetNodeFromPort(connection.InputPort) != connection.InputNode
            || !CanConnect(connection.OutputPort, connection.InputPort)) {
            return false;
        }

        Connections.Insert(index, connection);

        _connectionAddedManager.Fire(connection);

        return true;
    }

    /// <summary>Tells listeners a connection's model state changed outside add and remove, so views refresh.</summary>
    public void NotifyChanged(NodeConnection connection) => _connectionChangedManager.Fire(connection);

    public void CreateConnection(IOutputPort outputPort, IInputPort inputPort) {
        var outputNode = _nodeService.GetNodeFromPort(outputPort);
        var inputNode = _nodeService.GetNodeFromPort(inputPort);

        if (outputNode == null || inputNode == null || !CanConnect(outputPort, inputPort)) {
            return;
        }

        AddConnection(new NodeConnection(outputNode, outputPort, inputNode, inputPort));
    }

    public NodeConnection? GetConnection(IOutputPort outputPort, IInputPort inputPort) {
        return Connections.SingleOrDefault(x => x.InputPort == inputPort && x.OutputPort == outputPort);
    }

    public void RemoveConnection(NodeConnection connection) {
        if (!Connections.Remove(connection)) {
            return;
        }

        _connectionRemovedManager.Fire(connection);
    }

    private void RemoveConnections(Node node) {
        var nodeConnections = Connections
            .Where(connection => connection.InputNode == node || connection.OutputNode == node)
            .ToList();

        foreach (var connection in nodeConnections) {
            RemoveConnection(connection);
        }
    }
}
