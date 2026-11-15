using FactoryPlanner.Definitions;

namespace FactoryPlanner.Tests.Definitions;

public sealed class MachineCategoryTests {
    private const string DefinitionJson = """
        {"schemaVersion":1,"revision":1,"game":{"id":"g","version":"1","variant":"v"},"rateUnit":"minute",
        "items":[{"id":"ore","name":"Ore"},{"id":"ingot","name":"Ingot"}],
        "machines":[
          {"id":"t3","name":"Stone furnace","speed":4},{"id":"t1","name":"Steel furnace","speed":1},
          {"id":"t2","name":"Electric furnace","speed":2},{"id":"mixer","name":"Mixer"}],
        "recipes":[
          {"id":"a","name":"A","machineIds":["t1","t2"],"duration":2,
           "inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"ingot","amount":1}]},
          {"id":"b","name":"B","machineIds":["t1","t2"],"duration":2,
           "inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"ingot","amount":1}]},
          {"id":"c","name":"C","machineIds":["t1","t2","t3"],"duration":2,
           "inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"ingot","amount":1}]},
          {"id":"d","name":"D","machineIds":["mixer"],"duration":2,
           "inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"ingot","amount":1}]}
        ]}
        """;

    private static readonly RecipeCatalog Catalog = new(GameDefinitionParser.Parse(DefinitionJson));
    private static readonly IReadOnlyDictionary<string, string> NoDefaults = new Dictionary<string, string>();

    [Fact]
    public void RecipesThatOverlapJoinTheirMachinesIntoOneCategoryOrderedBySpeed() {
        var category = Catalog.CategoryOf("t1");

        Assert.Equal(["t1", "t2", "t3"], category.Machines.Select(machine => machine.Id));
        Assert.Same(category, Catalog.CategoryOf("t3"));
        Assert.Equal("t1", category.Id);
        Assert.Equal("Furnace", category.Name);
        Assert.Equal(2, Catalog.MachineCategories.Count);
        Assert.Equal("Mixer", Catalog.CategoryOf("mixer").Name);
    }

    [Fact]
    public void WithoutADefaultARecipeStartsOnItsSlowestMachine() {
        Assert.Equal("t1", Catalog.DefaultMachineId("a", NoDefaults));
        Assert.Equal("t1", Catalog.DefaultMachineId("c", NoDefaults));
    }

    [Fact]
    public void ADefaultAppliesWhereTheRecipeListsItAndFallsBackToTheNearestSpeedElsewhere() {
        var defaults = new Dictionary<string, string> { ["t1"] = "t3" };

        Assert.Equal("t3", Catalog.DefaultMachineId("c", defaults));
        Assert.Equal("t2", Catalog.DefaultMachineId("a", defaults));
    }
}
