using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models.Ports;

public abstract class NodePort : IPort {
    public Guid Id { get; }
    public string Name { get; set; }
    public string? IconId { get; set; }
    public string? ValueLabel { get; set; }
    public string? ItemId { get; set; }

    /// <summary>The unit of the port's item when it is a power item, otherwise <c>null</c>. Set when the node is resolved.</summary>
    public string? PowerUnit { get; set; }

    protected NodePort(string name) : this(Guid.NewGuid(), name) {
    }

    protected NodePort(Guid id, string name) {
        if (id == Guid.Empty) {
            throw new ArgumentException("A port identity is required.", nameof(id));
        }

        Id = id;
        Name = name;
    }
}
