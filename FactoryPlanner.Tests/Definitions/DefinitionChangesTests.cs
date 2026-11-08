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
}
