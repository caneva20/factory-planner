namespace FactoryPlanner.Models;

public sealed class RecipeNode : Node {
    public string MachineId { get; set; }
    public string RecipeId { get; set; }
    public decimal MachineCount { get; set; } = 1;

    /// <summary>The speed multiplier each machine of the node runs at.</summary>
    public decimal Clock { get; set; } = 1;

    /// <summary>The module count per module id, slotted in each machine of the node.</summary>
    public Dictionary<string, int> Modules { get; set; } = [];
    public NodeMachine? Machine { get; set; }

    public RecipeNode(string machineId, string recipeId, Position position)
        : this(Guid.NewGuid(), machineId, recipeId, position) {
    }

    public RecipeNode(Guid id, string machineId, string recipeId, Position position) : base(id, position) {
        MachineId = machineId;
        RecipeId = recipeId;
    }
}
