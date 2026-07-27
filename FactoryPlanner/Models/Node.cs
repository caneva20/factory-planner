using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models;

public class Node(string label, Position position) : IEditorItem {
    public string Label { get; set; } = label;
    public string? IconId { get; set; }
    public string? Detail { get; set; }
    public Position Position { get; set; } = position;
    public List<IInputPort> InputPorts { get; init; } = [];
    public List<IOutputPort> OutputPorts { get; init; } = [];
}
