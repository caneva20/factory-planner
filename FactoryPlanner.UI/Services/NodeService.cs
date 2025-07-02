using FactoryPlanner.Models;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Services;

public class NodeService {
    public List<Node> Nodes { get; init; } = [];

    //TODO: Add InputPort & OutputPort
    public Node? GetNodeFromInputPort(NodePort port) {
        return Nodes.FirstOrDefault(x => x.InputPorts.Contains(port));
    }

    public Node? GetNodeFromOutputPort(NodePort port) {
        return Nodes.FirstOrDefault(x => x.OutputPorts.Contains(port));
    }
}