using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models.Ports;

public class OutputPort : NodePort, IOutputPort {
    public OutputPort(string name) : base(name) {
    }

    public OutputPort(Guid id, string name) : base(id, name) {
    }
}
