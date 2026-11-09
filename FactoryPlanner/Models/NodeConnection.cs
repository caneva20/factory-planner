using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models;

public class NodeConnection {
    public Guid Id { get; }
    public List<Position> Waypoints { get; } = [];

    public Node InputNode { get; }
    public int InputIndex { get; }
    public IInputPort InputPort { get; set; }

    public Node OutputNode { get; }
    public int OutputIndex { get; }
    public IOutputPort OutputPort { get; set; }

    public NodeConnection(Node outputNode, int outputIndex, Node inputNode, int inputIndex)
        : this(outputNode, outputNode.OutputPorts[outputIndex], inputNode, inputNode.InputPorts[inputIndex]) {
    }

    public NodeConnection(Node outputNode, IOutputPort outputPort, Node inputNode, IInputPort inputPort)
        : this(Guid.NewGuid(), outputNode, outputPort, inputNode, inputPort) {
    }

    public NodeConnection(Guid id, Node outputNode, IOutputPort outputPort, Node inputNode, IInputPort inputPort) {
        if (id == Guid.Empty) {
            throw new ArgumentException("A connection identity is required.", nameof(id));
        }

        Id = id;
        InputNode = inputNode;
        InputIndex = inputNode.InputPorts.IndexOf(inputPort);
        OutputNode = outputNode;
        OutputIndex = outputNode.OutputPorts.IndexOf(outputPort);

        InputPort = inputPort;
        OutputPort = outputPort;
    }
}
