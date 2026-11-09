using FactoryPlanner.Models.Ports;

namespace FactoryPlanner.Models;

public sealed class TargetNode : Node {
    public string ItemId { get; private set; }
    public double Rate { get; set; }

    public TargetNode(string itemId, double rate, Position position) : this(Guid.NewGuid(), itemId, rate, position) {
        InputPorts.Add(new InputPort(""));
    }

    public TargetNode(Guid id, string itemId, double rate, Position position) : base(id, position) {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        ItemId = itemId;
        Rate = rate;
    }

    public void ChangeItem(string itemId) {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        ItemId = itemId;
    }
}
