using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.UI.Services;

namespace FactoryPlanner.UI.Tests;

public sealed class NodeConnectionServiceTests {
    [Fact]
    public void SupplyAllowsOneConsumerAndExistingConnectionRemainsRemovable() {
        var supply = new SupplyNode("ore", default);
        var first = Recipe();
        var second = Recipe();
        var service = Service(supply, first, second);
        Assert.True(service.AddConnection(new NodeConnection(supply, 0, first, 0)));
        Assert.True(service.CanConnect(supply.OutputPorts[0], first.InputPorts[0]));
        Assert.False(service.CanConnect(supply.OutputPorts[0], second.InputPorts[0]));
        Assert.False(service.AddConnection(new NodeConnection(supply, 0, second, 0)));
        service.CreateConnection(supply.OutputPorts[0], second.InputPorts[0]);
        Assert.Single(service.Connections);
        service.RemoveConnection(service.Connections[0]);
        Assert.True(service.CanConnect(supply.OutputPorts[0], second.InputPorts[0]));
    }

    [Fact]
    public void TargetAllowsOneProducerThroughEveryInsertionPath() {
        var target = new TargetNode("ore", 1, default);
        var first = Recipe();
        var second = Recipe();
        var service = Service(target, first, second);
        service.CreateConnection(first.OutputPorts[0], target.InputPorts[0]);
        Assert.True(service.CanConnect(first.OutputPorts[0], target.InputPorts[0]));
        Assert.False(service.CanConnect(second.OutputPorts[0], target.InputPorts[0]));
        Assert.False(service.AddConnection(new NodeConnection(second, 0, target, 0)));
        service.CreateConnection(second.OutputPorts[0], target.InputPorts[0]);
        Assert.Single(service.Connections);
    }

    [Fact]
    public void SupplyCannotConnectDirectlyToTarget() {
        var supply = new SupplyNode("ore", default);
        var target = new TargetNode("ore", 1, default);
        var service = Service(supply, target);
        Assert.False(service.CanConnect(supply.OutputPorts[0], target.InputPorts[0]));
        Assert.False(service.AddConnection(new NodeConnection(supply, 0, target, 0)));
        Assert.Empty(service.Connections);
    }

    [Fact]
    public void RejectsDuplicatePairsAndIdentitiesWithoutNotifying() {
        var first = Recipe();
        var second = Recipe();
        var third = Recipe();
        var service = Service(first, second, third);
        var notifications = 0;
        service.OnConnectionAdded += _ => notifications++;
        var connection = new NodeConnection(first, 0, second, 0);
        Assert.True(service.AddConnection(connection));
        Assert.False(service.AddConnection(connection));
        Assert.False(service.AddConnection(new NodeConnection(first, 0, second, 0)));
        Assert.False(service.AddConnection(new NodeConnection(connection.Id,
            first, first.OutputPorts[0], third, third.InputPorts[0])));
        Assert.Equal(1, notifications);
    }

    [Fact]
    public void RejectsUnregisteredPortsIncorrectOwnersAndDifferentItems() {
        var first = Recipe();
        var second = Recipe();
        var outsider = Recipe();
        var service = Service(first, second);
        Assert.False(service.AddConnection(new NodeConnection(outsider, 0, second, 0)));
        Assert.False(service.AddConnection(new NodeConnection(second, first.OutputPorts[0], second, second.InputPorts[0])));
        ((NodePort)second.InputPorts[0]).ItemId = "coal";
        Assert.False(service.AddConnection(new NodeConnection(first, 0, second, 0)));
        Assert.Empty(service.Connections);
    }

    [Fact]
    public void RecipePortsStillAllowMultipleConnections() {
        var first = Recipe();
        var second = Recipe();
        var third = Recipe();
        var service = Service(first, second, third);
        Assert.True(service.AddConnection(new NodeConnection(first, 0, second, 0)));
        Assert.True(service.AddConnection(new NodeConnection(first, 0, third, 0)));
        Assert.True(service.AddConnection(new NodeConnection(third, 0, second, 0)));
    }

    private static RecipeNode Recipe() {
        var node = new RecipeNode("machine", "recipe", default);
        node.InputPorts.Add(new InputPort("Ore") { ItemId = "ore" });
        node.OutputPorts.Add(new OutputPort("Ore") { ItemId = "ore" });
        return node;
    }

    private static NodeConnectionService Service(params Node[] nodes) {
        foreach (var node in nodes) {
            foreach (var port in node.InputPorts.Cast<NodePort>().Concat(node.OutputPorts.Cast<NodePort>()))
                port.ItemId = "ore";
        }
        return new NodeConnectionService(new NodeService { Nodes = [.. nodes] });
    }
}
