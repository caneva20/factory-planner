using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models.Ports;

public abstract record NodePort(string Name) : IPort;