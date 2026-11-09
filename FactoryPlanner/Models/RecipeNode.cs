namespace FactoryPlanner.Models;

public sealed class RecipeNode : Node {
    public string MachineId { get; set; }
    public string RecipeId { get; set; }
    public decimal MachineCount { get; set; } = 1;
    public NodeMachine? Machine { get; set; }

    public RecipeNode(string machineId, string recipeId, Position position)
        : this(Guid.NewGuid(), machineId, recipeId, position) {
    }

    public RecipeNode(Guid id, string machineId, string recipeId, Position position) : base(id, position) {
        MachineId = machineId;
        RecipeId = recipeId;
    }
}
