using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Utils;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Services;

public class NodeService {
    private readonly EventManager<Node> _nodeAddedManager = new();
    private readonly EventManager<Node> _nodeRemovedManager = new();

    public List<Node> Nodes { get; init; } = [];

    public event Action<Node> OnNodeAdded
    {
        add => _nodeAddedManager.Add(value);
        remove => _nodeAddedManager.Remove(value);
    }

    public event Action<Node> OnNodeRemoved
    {
        add => _nodeRemovedManager.Add(value);
        remove => _nodeRemovedManager.Remove(value);
    }

    public void Add(Node node) {
        Nodes.Add(node);

        _nodeAddedManager.Fire(node);
    }

    public bool Remove(Node node) {
        if (!Nodes.Remove(node)) {
            return false;
        }

        _nodeRemovedManager.Fire(node);

        return true;
    }

    public Node? GetNodeFromPort(IInputPort port) {
        return Nodes.FirstOrDefault(x => x.InputPorts.Contains(port));
    }

    public Node? GetNodeFromPort(IOutputPort port) {
        return Nodes.FirstOrDefault(x => x.OutputPorts.Contains(port));
    }
}
