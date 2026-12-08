using FactoryPlanner.Calculation;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;

namespace FactoryPlanner.Tests.Calculation;

public sealed class MachineSetupCalculationTests {
    private static readonly GameDefinitionDocument Definition = GameDefinitionParser.Parse("""
        {"schemaVersion":1,"revision":1,"game":{"id":"g","version":"1","variant":"v"},"rateUnit":"minute",
        "requiredFeatures":["machineClock","machineModules"],
        "items":[{"id":"ore","name":"Ore"},{"id":"plate","name":"Plate"}],
        "modules":[
          {"id":"speed","name":"Speed","effects":{"speed":0.5}},
          {"id":"sloop","name":"Sloop","effects":{"productivity":1}}],
        "machines":[{"id":"smelter","name":"Smelter","clock":{"min":0.5,"max":2.5},"moduleSlots":{"count":2,"effectScale":0.5}}],
        "recipes":[{"id":"plate","name":"Plate","machineIds":["smelter"],"duration":2,"inputs":[{"itemId":"ore","amount":2}],"outputs":[{"itemId":"plate","amount":1}]}]}
        """);

    private static (PlanCalculationSnapshot Snapshot, RecipeNode Recipe) Capture(decimal clock = 1, params (string Id, int Count)[] modules) {
        var plan = new Plan(Guid.NewGuid(), "Plan", new GameReference("g", "1", "v"));
        var recipe = new RecipeNode("smelter", "plate", new Position(100, 0)) {
            InputPorts = [new InputPort("Ore")],
            OutputPorts = [new OutputPort("Plate")],
            Clock = clock,
            Modules = modules.ToDictionary(module => module.Id, module => module.Count)
        };
        var supply = new SupplyNode("ore", new Position(0, 0));
        var target = new TargetNode("plate", 2.5, new Position(200, 0));
        plan.Nodes.AddRange([supply, recipe, target]);
        plan.Connections.Add(new NodeConnection(supply, 0, recipe, 0));
        plan.Connections.Add(new NodeConnection(recipe, 0, target, 0));

        return (new PlanCalculationSnapshotFactory(Definition).Capture(plan), recipe);
    }

    private static double Machines(PlanCalculationSnapshot snapshot) =>
        new FactoryGraphCalculator().Calculate(snapshot).Solve.Graph!.MachineGroups.Single().EffectiveMachineCount;

    [Fact]
    public void DefaultSetupNeedsTheBaseMachineCount() {
        Assert.Equal(5, Machines(Capture().Snapshot), 6);
    }

    [Fact]
    public void ClockReducesTheMachineCount() {
        Assert.Equal(2, Machines(Capture(2.5m).Snapshot), 6);
    }

    [Fact]
    public void ModulesRaiseSpeed() {
        // Two speed modules at half effect: +50%.
        Assert.Equal(5 / 1.5, Machines(Capture(1, ("speed", 2)).Snapshot), 6);
    }

    [Fact]
    public void ProductivityScalesOutputsOnlyThroughAPerNodeRecipe() {
        var (snapshot, recipe) = Capture(1, ("sloop", 2));
        var request = Assert.Single(snapshot.Lines).Request!;
        var variant = Assert.Single(request.Graph.Recipes, candidate => candidate.Id != "plate");

        Assert.Equal($"plate@{recipe.Id:N}", variant.Id);
        Assert.Equal(2, Assert.Single(variant.Outputs).Amount);
        Assert.Equal(2, Assert.Single(variant.Inputs).Amount);
        Assert.Equal(variant.Id, Assert.Single(request.Graph.MachineGroups).RecipeId);
        Assert.Equal(2.5, Machines(snapshot), 6);
    }

    [Fact]
    public void NodesWithoutProductivityUseTheDefinitionRecipe() {
        var request = Assert.Single(Capture().Snapshot.Lines).Request!;

        Assert.Equal("plate", Assert.Single(request.Graph.MachineGroups).RecipeId);
        Assert.Single(request.Graph.Recipes);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0.1)]
    public void ClockOutsideTheMachineRangeIsAnError(double clock) {
        var snapshot = Capture((decimal)clock).Snapshot;

        Assert.Null(Assert.Single(snapshot.Lines).Request);
        Assert.Contains(snapshot.Lines.SelectMany(line => line.Diagnostics).Concat(snapshot.Diagnostics),
            diagnostic => diagnostic.Code == PlanDiagnosticCodes.InvalidMachineSetup);
    }

    [Fact]
    public void TooManyModulesIsAnError() {
        var snapshot = Capture(1, ("speed", 3)).Snapshot;

        Assert.Contains(snapshot.Lines.SelectMany(line => line.Diagnostics).Concat(snapshot.Diagnostics),
            diagnostic => diagnostic.Code == PlanDiagnosticCodes.InvalidMachineSetup);
    }
}
