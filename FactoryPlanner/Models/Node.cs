using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models;

public class Node : IEditorItem {
    public Guid Id { get; }
    public string MachineId { get; set; }
    public string RecipeId { get; set; }
    public Position Position { get; set; }
    public decimal MachineCount { get; set; } = 1;
    public NodeOrientation Orientation { get; set; }
    public List<IInputPort> InputPorts { get; init; } = [];
    public List<IOutputPort> OutputPorts { get; init; } = [];

    // Display state filled by RecipeCatalog.Resolve; never persisted.
    public string Label { get; set; } = "";
    public string? IconId { get; set; }
    public NodeMachine? Machine { get; set; }
    public string? Error { get; set; }

    public Node(string machineId, string recipeId, Position position)
        : this(Guid.NewGuid(), machineId, recipeId, position) {
    }

    public Node(Guid id, string machineId, string recipeId, Position position) {
        if (id == Guid.Empty) {
            throw new ArgumentException("A node identity is required.", nameof(id));
        }

        Id = id;
        MachineId = machineId;
        RecipeId = recipeId;
        Position = position;
    }
}
