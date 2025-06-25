namespace FactoryPlanner.Models;

public struct Node {
    public string Label { get; set; }
    public Position Position { get; set; }

    public Node(string label, Position position) {
        Label = label;
        Position = position;
    }
}