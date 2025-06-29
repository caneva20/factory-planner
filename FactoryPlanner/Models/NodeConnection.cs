namespace FactoryPlanner.Models;

public class NodeConnection {
    public Node InputNode { get; }
    public int InputIndex { get; }
    public NodePort InputPort { get; set; }

    public Node OutputNode { get; }
    public int OutputIndex { get; }
    public NodePort OutputPort { get; set; }

    public NodeConnection(Node outputNode, int outputIndex, Node inputNode, int inputIndex) {
        InputNode = inputNode;
        InputIndex = inputIndex;
        OutputNode = outputNode;
        OutputIndex = outputIndex;

        InputPort = inputNode.InputPorts[inputIndex];
        OutputPort = outputNode.OutputPorts[outputIndex];
    }

    public NodeConnection(Node outputNode, NodePort outputPort, Node inputNode, NodePort inputPort) {
        InputNode = inputNode;
        InputIndex = inputNode.InputPorts.IndexOf(inputPort);
        OutputNode = outputNode;
        OutputIndex = outputNode.OutputPorts.IndexOf(outputPort);

        InputPort = inputPort;
        OutputPort = outputPort;
    }
}