using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;

namespace FactoryPlanner.Tests.Calculation;

public sealed class PlanPowerTests {
    private static InputPort PowerInput(string itemId = "watts") => new("Watts") { ItemId = itemId, PowerUnit = "W" };

    private static OutputPort PowerOutput() => new("Watts") { ItemId = "watts", PowerUnit = "W" };

    [Fact]
    public void SumsUnconnectedPowerPortsByDirection() {
        var plan = new Plan(Guid.NewGuid(), "Plan", new GameReference("g", "1", "v"));
        var consumer = new RecipeNode("m", "r", default) { InputPorts = [PowerInput()], OutputPorts = [] };
        var generator = new RecipeNode("g", "r", default) { InputPorts = [], OutputPorts = [PowerOutput()] };
        plan.Nodes.AddRange([consumer, generator]);
        var rates = new Dictionary<Guid, double> {
            [((NodePort)consumer.InputPorts[0]).Id] = 8000,
            [((NodePort)generator.OutputPorts[0]).Id] = 75000
        };

        var total = Assert.Single(PlanPower.Summarize(plan, rates));

        Assert.Equal(8000, total.DrawnFromOutside);
        Assert.Equal(75000, total.SentOutside);
    }

    [Fact]
    public void IgnoresConnectedPowerPorts() {
        var plan = new Plan(Guid.NewGuid(), "Plan", new GameReference("g", "1", "v"));
        var consumer = new RecipeNode("m", "r", default) { InputPorts = [PowerInput()], OutputPorts = [] };
        var generator = new RecipeNode("g", "r", default) { InputPorts = [], OutputPorts = [PowerOutput()] };
        plan.Nodes.AddRange([consumer, generator]);
        plan.Connections.Add(new NodeConnection(generator, 0, consumer, 0));

        Assert.Empty(PlanPower.Summarize(plan, new Dictionary<Guid, double>()));
    }

    [Theory]
    [InlineData(8, "8 W")]
    [InlineData(8000, "8 kW")]
    [InlineData(1_500_000, "1.5 MW")]
    [InlineData(0, "0 W")]
    public void FormatsWithSiPrefix(double amount, string expected) {
        Assert.Equal(expected, PlanPower.Format(amount, "W"));
    }
}
