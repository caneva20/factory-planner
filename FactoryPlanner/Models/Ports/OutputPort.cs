using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models.Ports;

public class OutputPort(string name) : NodePort(name), IOutputPort;
