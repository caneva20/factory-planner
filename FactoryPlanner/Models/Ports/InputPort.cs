using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models.Ports;

public record InputPort(string Name) : NodePort(Name), IInputPort;