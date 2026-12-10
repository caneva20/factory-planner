using FactoryGraph.Contracts;
using FactoryPlanner.Calculation;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;

namespace FactoryPlanner.Tests.Calculation;

public sealed class PowerCalculationTests {
    private static readonly GameDefinitionDocument Definition = GameDefinitionParser.Parse("""
        {"schemaVersion":1,"revision":1,"game":{"id":"g","version":"1","variant":"v"},"rateUnit":"minute",
        "requiredFeatures":["machineClock","machineModules","power"],
        "items":[{"id":"ore","name":"Ore"},{"id":"plate","name":"Plate"},{"id":"watts","name":"Watts","kind":"power","unit":"W"}],
        "modules":[{"id":"sloop","name":"Sloop","effects":{"productivity":1}}],
        "machines":[{"id":"smelter","name":"Smelter","clock":{"min":0.5,"max":2.5},"moduleSlots":{"count":1},
          "power":{"itemId":"watts","rate":4000,"clockExponent":2,"productivityExponent":2}}],
        "recipes":[{"id":"plate","name":"Plate","machineIds":["smelter"],"duration":2,"inputs":[{"itemId":"ore","amount":2}],"outputs":[{"itemId":"plate","amount":1}]}]}
        """);

    private static PlanCalculationSnapshot Capture(decimal clock = 1, bool connectPower = false, params (string Id, int Count)[] modules) {
        var plan = new Plan(Guid.NewGuid(), "Plan", new GameReference("g", "1", "v"));
        var recipe = new RecipeNode("smelter", "plate", new Position(100, 0)) {
            InputPorts = [new InputPort("Ore"), new InputPort("Watts")],
            OutputPorts = [new OutputPort("Plate")],
            Clock = clock,
            Modules = modules.ToDictionary(module => module.Id, module => module.Count)
        };
        var supply = new SupplyNode("ore", new Position(0, 0));
        var target = new TargetNode("plate", 2.5, new Position(200, 0));
        plan.Nodes.AddRange([supply, recipe, target]);
        plan.Connections.Add(new NodeConnection(supply, 0, recipe, 0));
        plan.Connections.Add(new NodeConnection(recipe, 0, target, 0));

        if (connectPower) {
            var grid = new SupplyNode("watts", new Position(0, 100));
            plan.Nodes.Add(grid);
            plan.Connections.Add(new NodeConnection(grid, 0, recipe, 1));
        }

        return new PlanCalculationSnapshotFactory(Definition).Capture(plan);
    }

    private static Recipe Variant(PlanCalculationSnapshot snapshot) =>
        Assert.Single(snapshot.Lines).Request!.Graph.Recipes.Single(recipe => recipe.Id != "plate");

    [Fact]
    public void PowerIsAnInputOfTheEnergyOneCraftUses() {
        // One craft takes 2 s at clock 1, so 4000 W is 8000 J.
        var power = Assert.Single(Variant(Capture()).Inputs, input => input.ItemId == "watts");

        Assert.Equal(8000, power.Amount, 6);
    }

    [Fact]
    public void ClockScalesPowerByTheExponentAndSpeedByOne() {
        // Clock 2: 4000 W x 2^2 = 16000 W, one craft takes 1 s.
        Assert.Equal(16000, Assert.Single(Variant(Capture(2)).Inputs, input => input.ItemId == "watts").Amount, 6);
    }

    [Fact]
    public void ProductivityScalesPowerByItsExponent() {
        // Productivity doubles the outputs: 4000 W x 2^2 over 2 s.
        Assert.Equal(32000, Assert.Single(Variant(Capture(1, false, ("sloop", 1))).Inputs, input => input.ItemId == "watts").Amount, 6);
    }

    [Fact]
    public void AnUnconnectedPowerInputDrawsFromOutsideWithoutAWarning() {
        var snapshot = Capture();
        var request = Assert.Single(snapshot.Lines).Request!;

        Assert.Contains(request.Graph.Supplies, supply => supply.ItemId == "watts" && supply.IsFallback);
        Assert.DoesNotContain(snapshot.Lines.SelectMany(line => line.Diagnostics), diagnostic => diagnostic.Code == PlanDiagnosticCodes.MissingSupply);
    }

    [Fact]
    public void AConnectedPowerInputUsesTheConnectedSupply() {
        var request = Assert.Single(Capture(1, true).Lines).Request!;

        Assert.DoesNotContain(request.Graph.Supplies, supply => supply.IsFallback);
    }
}
