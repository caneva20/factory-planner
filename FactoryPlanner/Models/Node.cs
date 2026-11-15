using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models;

public abstract class Node : IEditorItem {
    public Guid Id { get; }
    public Position Position { get; set; }
    public NodeOrientation Orientation { get; set; }
    /// <summary>Stacks the ports in reverse order along their sides.</summary>
    public bool Mirrored { get; set; }
    public List<IInputPort> InputPorts { get; init; } = [];
    public List<IOutputPort> OutputPorts { get; init; } = [];

    // Display state filled by RecipeCatalog.Resolve; never persisted.
    public string Label { get; set; } = "";
    public string? IconId { get; set; }
    public string? Error { get; set; }

    protected Node(Guid id, Position position) {
        if (id == Guid.Empty) {
            throw new ArgumentException("A node identity is required.", nameof(id));
        }

        Id = id;
        Position = position;
    }
}
