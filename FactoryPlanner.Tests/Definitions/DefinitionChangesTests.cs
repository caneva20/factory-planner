using FactoryPlanner.Definitions;

namespace FactoryPlanner.Tests.Definitions;

public sealed class DefinitionChangesTests {
    private static GameDefinitionDocument Document(string items, string machines, string recipes) =>
        GameDefinitionParser.Parse($$"""
            {"schemaVersion":1,"revision":1,"game":{"id":"g","version":"1","variant":"v"},"rateUnit":"minute",
            "items":[{{items}}],"machines":[{{machines}}],"recipes":[{{recipes}}]}
            """);

    private const string Ore = """{"id":"ore","name":"Ore"}""";
    private const string Plate = """{"id":"plate","name":"Plate"}""";
    private const string Smelter = """{"id":"smelter","name":"Smelter"}""";

    private static string Recipe(double duration, string output = "plate") =>
        $$"""{"id":"smelt","name":"Smelt","machineIds":["smelter"],"duration":{{duration}},"inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"{{output}}","amount":1}]}""";

    [Fact]
    public void IdenticalDocumentsHaveNoChanges() {
        var current = Document($"{Ore},{Plate}", Smelter, Recipe(2));
        var updated = Document($"{Ore},{Plate}", Smelter, Recipe(2));

        Assert.True(DefinitionChanges.Between(current, updated).IsEmpty);
    }

    [Fact]
    public void CountsAddedRemovedAndChangedEntriesById() {
        var current = Document($"{Ore},{Plate}", Smelter, Recipe(2));
        var updated = Document(
            """{"id":"ore","name":"Iron Ore"},{"id":"gear","name":"Gear"}""",
            $"{Smelter},{{\"id\":\"press\",\"name\":\"Press\"}}",
            Recipe(3, "ore")
        );

        var changes = DefinitionChanges.Between(current, updated);

        Assert.Equal(new ChangeCount(1, 1, 1), changes.Items);
        Assert.Equal(new ChangeCount(1, 0, 0), changes.Machines);
        Assert.Equal(new ChangeCount(0, 0, 1), changes.Recipes);
    }

    [Fact]
    public void DetectsChangedRecipeOutputs() {
        var current = Document($"{Ore},{Plate}", Smelter, Recipe(2));
        var updated = Document($"{Ore},{Plate}", Smelter, Recipe(2, "ore"));

        Assert.Equal(new ChangeCount(0, 0, 1), DefinitionChanges.Between(current, updated).Recipes);
    }

    private static GameDefinitionDocument ModifiedDocument(string machine, string extra) =>
        GameDefinitionParser.Parse($$"""
            {"schemaVersion":1,"revision":1,"game":{"id":"g","version":"1","variant":"v"},"rateUnit":"minute",
            "requiredFeatures":["machineClock","machineModules"],
            "items":[{{Ore}},{{Plate}}],"machines":[{{machine}}],"recipes":[{{Recipe(2)}}]{{extra}}}
            """);

    [Theory]
    [InlineData("""{"id":"smelter","name":"Smelter","clock":{"min":0.5,"max":2}}""")]
    [InlineData("""{"id":"smelter","name":"Smelter","moduleSlots":{"count":2}}""")]
    public void DetectsChangedMachineClockAndSlots(string changed) {
        var current = ModifiedDocument(Smelter, "");
        var updated = ModifiedDocument(changed, "");

        Assert.Equal(new ChangeCount(0, 0, 1), DefinitionChanges.Between(current, updated).Machines);
    }

    [Fact]
    public void DetectsChangedModuleSlotDetails() {
        var current = ModifiedDocument("""{"id":"smelter","name":"Smelter","moduleSlots":{"count":2,"forbiddenEffects":["speed"]}}""", "");
        var updated = ModifiedDocument("""{"id":"smelter","name":"Smelter","moduleSlots":{"count":2}}""", "");

        Assert.Equal(new ChangeCount(0, 0, 1), DefinitionChanges.Between(current, updated).Machines);
    }

    [Fact]
    public void CountsModulesAndEffectLimits() {
        var current = ModifiedDocument(Smelter, ""","modules":[{"id":"a","name":"A","effects":{"speed":0.1}}]""");
        var updated = ModifiedDocument(
            Smelter,
            ""","modules":[{"id":"a","name":"A","effects":{"speed":0.2}},{"id":"b","name":"B","effects":{}}],"effectLimits":{"minSpeed":0.2}"""
        );

        var changes = DefinitionChanges.Between(current, updated);

        Assert.Equal(new ChangeCount(1, 0, 1), changes.Modules);
        Assert.True(changes.EffectLimitsChanged);
        Assert.False(changes.IsEmpty);
    }
}
