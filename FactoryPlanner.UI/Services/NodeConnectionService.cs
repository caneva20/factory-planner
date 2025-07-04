using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Utils;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Services;

public class NodeConnectionService(NodeService nodeService) {
    private readonly EventManager<NodeConnection> _connectionAddedManager = new();
    private readonly EventManager<NodeConnection> _connectionRemovedManager = new();

    public List<NodeConnection> Connections { get; init; } = [];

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

    public bool AddConnection(NodeConnection connection) {
        if (Connections.Contains(connection)) {
            return false;
        }

        Connections.Add(connection);

        _connectionAddedManager.Fire(connection);

        return true;
    }

    public void CreateConnection(IOutputPort outputPort, IInputPort inputPort) {
        var outputNode = nodeService.GetNodeFromPort(outputPort);
        var inputNode = nodeService.GetNodeFromPort(inputPort);

        if (outputNode == null || inputNode == null) {
            return;
        }

        AddConnection(new NodeConnection(outputNode, outputPort, inputNode, inputPort));
    }

    public NodeConnection? GetConnection(IOutputPort outputPort, IInputPort inputPort) {
        return Connections.SingleOrDefault(x => x.InputPort == inputPort && x.OutputPort == outputPort);
    }

    public void RemoveConnection(NodeConnection connection) {
        Connections.Remove(connection);

        _connectionRemovedManager.Fire(connection);
    }
}