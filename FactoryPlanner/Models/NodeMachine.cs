namespace FactoryPlanner.Models;

public sealed record NodeMachine(string Id, string Name) {
    public string? IconId { get; init; }
}
