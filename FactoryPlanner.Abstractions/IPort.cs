namespace FactoryPlanner.Abstractions;

public interface IPort {
    string Name { get; set; }
    string? IconId { get; set; }
    string? ValueLabel { get; set; }
}
