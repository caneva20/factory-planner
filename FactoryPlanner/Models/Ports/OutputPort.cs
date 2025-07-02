using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models.Ports;

public record OutputPort(string Name) : NodePort(Name), IOutputPort;