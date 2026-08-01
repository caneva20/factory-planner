using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models.Ports;

public class InputPort : NodePort, IInputPort {
    public InputPort(string name) : base(name) {
    }

    public InputPort(Guid id, string name) : base(id, name) {
    }
}
