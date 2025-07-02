using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Services;

public class NodeService {
    public List<Node> Nodes { get; init; } = [];

    public Node? GetNodeFromPort(IInputPort port) {
        return Nodes.FirstOrDefault(x => x.InputPorts.Contains(port));
    }

    public Node? GetNodeFromPort(IOutputPort port) {
        return Nodes.FirstOrDefault(x => x.OutputPorts.Contains(port));
    }
}