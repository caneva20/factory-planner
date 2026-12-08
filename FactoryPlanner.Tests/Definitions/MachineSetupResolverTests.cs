using FactoryPlanner.Definitions;

namespace FactoryPlanner.Tests.Definitions;

public sealed class MachineSetupResolverTests {
    private static readonly GameDefinitionDocument Definition = GameDefinitionParser.Parse("""
        {"schemaVersion":1,"revision":1,"game":{"id":"g","version":"1","variant":"v"},"rateUnit":"minute",
        "requiredFeatures":["machineClock","machineModules"],
        "items":[{"id":"ore","name":"Ore"},{"id":"plate","name":"Plate"}],
        "modules":[
          {"id":"speed","name":"Speed","effects":{"speed":0.5}},
          {"id":"prod","name":"Prod","effects":{"speed":-0.2,"productivity":0.5}},
          {"id":"slow","name":"Slow","effects":{"speed":-5}}],
        "effectLimits":{"minSpeed":0.2,"maxProductivity":0.6},
        "machines":[
          {"id":"smelter","name":"Smelter","speed":2,"clock":{"min":0.5,"max":2},"moduleSlots":{"count":3,"effectScale":0.5}},
          {"id":"plain","name":"Plain"}],
        "recipes":[
          {"id":"smelt","name":"Smelt","machineIds":["smelter","plain"],"duration":2,"inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"plate","amount":1}]},
          {"id":"press","name":"Press","forbiddenEffects":["productivity"],"machineIds":["smelter"],"duration":2,"inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"plate","amount":1}]}]}
        """);

    private static readonly MachineSetupResolver Resolver = new(Definition);
    private static readonly DefinitionMachineDocument Smelter = Definition.Machines[0];
    private static readonly DefinitionMachineDocument Plain = Definition.Machines[1];
    private static readonly DefinitionRecipeDocument Smelt = Definition.Recipes[0];
    private static readonly DefinitionRecipeDocument Press = Definition.Recipes[1];

    private static MachineSetup Resolve(DefinitionMachineDocument machine, DefinitionRecipeDocument recipe, decimal clock, params (string Id, int Count)[] modules) {
        var resolved = Resolver.TryResolve(machine, recipe, clock, modules.ToDictionary(module => module.Id, module => module.Count), out var problem, out var setup);

        Assert.True(resolved, problem);

        return setup;
    }

    private static string Problem(DefinitionMachineDocument machine, DefinitionRecipeDocument recipe, decimal clock, params (string Id, int Count)[] modules) {
        var resolved = Resolver.TryResolve(machine, recipe, clock, modules.ToDictionary(module => module.Id, module => module.Count), out var problem, out _);

        Assert.False(resolved);

        return problem!;
    }

    [Fact]
    public void WithoutModificationsUsesMachineSpeedOverDuration() {
        Assert.Equal(new MachineSetup(1, 1), Resolve(Smelter, Smelt, 1));
    }

    [Fact]
    public void ClockMultipliesSpeed() {
        Assert.Equal(0.5, Resolve(Smelter, Smelt, 0.5m).ActivityRate);
        Assert.Equal(2, Resolve(Smelter, Smelt, 2).ActivityRate);
    }

    [Fact]
    public void ModuleEffectsAddUpScaledBySlotEffectScale() {
        // Two speed modules: 2 x 0.5 x 0.5 = +50%.
        Assert.Equal(1.5, Resolve(Smelter, Smelt, 1, ("speed", 2)).ActivityRate);
    }

    [Fact]
    public void ProductivityRaisesOutputsAndModuleSlowsSpeed() {
        var setup = Resolve(Smelter, Smelt, 1, ("prod", 2));

        Assert.Equal(1.5, setup.OutputMultiplier, 9);
        Assert.Equal(0.8, setup.ActivityRate, 9);
    }

    [Fact]
    public void ProductivityIsCappedByTheEffectLimit() {
        Assert.Equal(1.6, Resolve(Smelter, Smelt, 1, ("prod", 3)).OutputMultiplier, 9);
    }

    [Fact]
    public void SpeedIsFlooredByTheEffectLimit() {
        Assert.Equal(0.2, Resolve(Smelter, Smelt, 1, ("slow", 1)).ActivityRate, 9);
    }

    [Fact]
    public void RejectsClockOutsideTheRange() {
        Assert.Contains("range", Problem(Smelter, Smelt, 2.5m));
        Assert.Contains("no clock", Problem(Plain, Smelt, 1.5m));
    }

    [Fact]
    public void RejectsModulesThatDoNotFit() {
        Assert.Contains("slots", Problem(Smelter, Smelt, 1, ("speed", 4)));
        Assert.Contains("no module slots", Problem(Plain, Smelt, 1, ("speed", 1)));
        Assert.Contains("Unknown module", Problem(Smelter, Smelt, 1, ("missing", 1)));
    }

    [Fact]
    public void RejectsModulesWithEffectsTheRecipeForbids() {
        Resolve(Smelter, Press, 1, ("speed", 1));

        Assert.Contains("does not work", Problem(Smelter, Press, 1, ("prod", 1)));
    }

    [Fact]
    public void ConformClampsTheClockAndDropsWhatNoLongerFits() {
        var (clock, modules) = Resolver.Conform(Smelter, Press, 5, new Dictionary<string, int> { ["prod"] = 1, ["speed"] = 5, ["missing"] = 1 });

        Assert.Equal(2, clock);
        Assert.Equal(new Dictionary<string, int> { ["speed"] = 3 }, modules);
    }

    [Fact]
    public void ConformResetsAMachineWithoutClockOrSlots() {
        var (clock, modules) = Resolver.Conform(Plain, Smelt, 1.5m, new Dictionary<string, int> { ["speed"] = 1 });

        Assert.Equal(1, clock);
        Assert.Empty(modules);
    }
}
