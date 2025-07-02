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

    public void CreateConnection(NodePort outputPort, NodePort inputPort) {
        var outputNode = nodeService.GetNodeFromOutputPort(outputPort);
        var inputNode = nodeService.GetNodeFromInputPort(inputPort);

        if (outputNode == null || inputNode == null) {
            return;
        }

        AddConnection(new NodeConnection(outputNode, outputPort, inputNode, inputPort));
    }
}