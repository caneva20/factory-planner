using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models;

public class NodeConnection {
    public List<Position> Waypoints { get; } = [];

    public Node InputNode { get; }
    public int InputIndex { get; }
    public IInputPort InputPort { get; set; }

    public Node OutputNode { get; }
    public int OutputIndex { get; }
    public IOutputPort OutputPort { get; set; }

    public NodeConnection(Node outputNode, int outputIndex, Node inputNode, int inputIndex) {
        InputNode = inputNode;
        InputIndex = inputIndex;
        OutputNode = outputNode;
        OutputIndex = outputIndex;

        InputPort = inputNode.InputPorts[inputIndex];
        OutputPort = outputNode.OutputPorts[outputIndex];
    }

    public NodeConnection(Node outputNode, IOutputPort outputPort, Node inputNode, IInputPort inputPort) {
        InputNode = inputNode;
        InputIndex = inputNode.InputPorts.IndexOf(inputPort);
        OutputNode = outputNode;
        OutputIndex = outputNode.OutputPorts.IndexOf(outputPort);

        InputPort = inputPort;
        OutputPort = outputPort;
    }
}
