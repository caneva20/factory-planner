using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models;

public class Node(string label, Position position) {
    public string Label { get; set; } = label;
    public Position Position { get; set; } = position;
    public List<IInputPort> InputPorts { get; init; } = [];
    public List<IOutputPort> OutputPorts { get; init; } = [];
}