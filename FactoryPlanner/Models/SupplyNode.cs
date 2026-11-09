using FactoryPlanner.Models.Ports;

namespace FactoryPlanner.Models;

public sealed class SupplyNode : Node {
    public string ItemId { get; private set; }
    public double? MaximumRate { get; set; }

    public SupplyNode(string itemId, Position position) : this(Guid.NewGuid(), itemId, position) {
        OutputPorts.Add(new OutputPort(""));
    }

    public SupplyNode(Guid id, string itemId, Position position) : base(id, position) {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        ItemId = itemId;
    }

    public void ChangeItem(string itemId) {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        ItemId = itemId;
    }
}
