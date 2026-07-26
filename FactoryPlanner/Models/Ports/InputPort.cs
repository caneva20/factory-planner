using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models.Ports;

public class InputPort(string name) : NodePort(name), IInputPort;
