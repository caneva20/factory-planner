using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models;

public class Node : IEditorItem {
    public Guid Id { get; }
    public string Label { get; set; }
    public string? IconId { get; set; }
    public string? Detail { get; set; }
    public Position Position { get; set; }
    public NodeMachine? Machine { get; set; }
    public decimal MachineCount { get; set; } = 1;
    public NodeOrientation Orientation { get; set; }
    public List<IInputPort> InputPorts { get; init; } = [];
    public List<IOutputPort> OutputPorts { get; init; } = [];

    public Node(string label, Position position) : this(Guid.NewGuid(), label, position) {
    }

    public Node(Guid id, string label, Position position) {
        if (id == Guid.Empty) {
            throw new ArgumentException("A node identity is required.", nameof(id));
        }

        Id = id;
        Label = label;
        Position = position;
    }
}
