using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models.Ports;

public abstract class NodePort(string name) : IPort {
    public string Name { get; set; } = name;
}
