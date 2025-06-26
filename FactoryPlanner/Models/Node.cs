namespace FactoryPlanner.Models;

public class Node(string label, Position position) {
    public string Label { get; set; } = label;
    public Position Position { get; set; } = position;
    public List<NodePort> InputPorts { get; set; } = [];
    public List<NodePort> OutputPorts { get; set; } = [];
}