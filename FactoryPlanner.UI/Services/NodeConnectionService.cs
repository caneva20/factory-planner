using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Utils;
using System;
using System.Collections.Generic;

namespace FactoryPlanner.UI.Services;

public class NodeConnectionService(NodeService nodeService) {
    private readonly EventManager<NodeConnection> _connectionAddedManager = new();

    public List<NodeConnection> Connections { get; init; } = [];

    public event Action<NodeConnection> OnConnectionAdded
    {
        add => _connectionAddedManager.Add(value);
        remove => _connectionAddedManager.Remove(value);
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
}