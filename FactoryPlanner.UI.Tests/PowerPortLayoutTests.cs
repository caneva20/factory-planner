using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class PowerPortLayoutTests {
    private static RecipeNode Node(NodeOrientation orientation = NodeOrientation.Horizontal) => new("m", "r", default) {
        Orientation = orientation,
        InputPorts = [new InputPort("Ore") { ItemId = "ore" }, new InputPort("Watts") { ItemId = "watts", PowerUnit = "W" }],
        OutputPorts = [new OutputPort("Plate") { ItemId = "plate" }]
    };

    [Fact]
    public void PowerPortSitsHalfHeightBelowTheHeader() {
        var node = Node();

        var bounds = NodeLayout.GetPortBounds(node, node.InputPorts[1]);

        Assert.Equal(new Avalonia.Rect(25, 25, 100, 25), bounds);
    }

    [Fact]
    public void RegularPortsStartBelowThePowerPort() {
        var node = Node();

        var ore = NodeLayout.GetPortBounds(node, node.InputPorts[0]);

        Assert.True(ore.Y >= 50);
        Assert.Equal(50, ore.Height);
    }

    [Fact]
    public void VerticalNodesKeepFullSizePowerPorts() {
        var node = Node(NodeOrientation.Vertical);

        Assert.Equal(100, NodeLayout.GetPortBounds(node, node.InputPorts[1]).Height);
    }
}
