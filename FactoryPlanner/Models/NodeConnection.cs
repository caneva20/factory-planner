namespace FactoryPlanner.Models;

public class NodeConnection(Node inputNode, int inputIndex, Node outputNode, int outputIndex) {
    public Node InputNode { get; } = inputNode;
    public int InputIndex { get; } = inputIndex;

    public Node OutputNode { get; } = outputNode;
    public int OutputIndex { get; } = outputIndex;
}