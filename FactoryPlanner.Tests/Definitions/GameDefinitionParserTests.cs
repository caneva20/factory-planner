using FactoryPlanner.Definitions;

namespace FactoryPlanner.Tests.Definitions;

public sealed class GameDefinitionParserTests {
    private static string Fixture(string path) {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "docs", "schemas"))) {
            directory = directory.Parent;
        }

        return File.ReadAllText(Path.Combine(directory!.FullName, "docs", "schemas", "fixtures", path));
    }

    private static string Definition(
        string items = """[{"id":"ore","name":"Ore"},{"id":"ingot","name":"Ingot"}]""",
        string machines = """[{"id":"smelter","name":"Smelter"}]""",
        string recipes = """[{"id":"r","name":"R","machineIds":["smelter"],"duration":2,"inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"ingot","amount":1}]}]""",
        string extra = ""
    ) {
        return $$"""
            {"schemaVersion":1,"revision":1,"game":{"id":"g","version":"1","variant":"v"},"rateUnit":"minute",
            "items":{{items}},"machines":{{machines}},"recipes":{{recipes}}{{extra}}}
            """;
    }

    [Fact]
    public void ParsesValidFixture() {
        var definition = GameDefinitionParser.Parse(Fixture("valid/definition.json"));

        Assert.Equal(RateUnit.Minute, definition.RateUnit);
        Assert.Equal(2, definition.Items.Count);
        Assert.Equal(1, definition.Machines[0].Speed);
        Assert.Equal("icons/iron-ore.svg", definition.Items[0].Icon);
    }

    [Fact]
    public void IgnoresUnknownOptionalFields() {
        var definition = GameDefinitionParser.Parse(Definition(extra: ""","future":{"x":1}"""));

        Assert.Single(definition.Recipes);
    }

    [Fact]
    public void RejectsRecipeWithoutOutputs() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Fixture("invalid/definition-no-outputs.json")));
    }

    [Fact]
    public void RejectsMissingRequiredField() {
        Assert.ThrowsAny<Exception>(() => GameDefinitionParser.Parse("""{"schemaVersion":1}"""));
    }

    [Fact]
    public void RejectsUnsupportedSchemaVersion() {
        Assert.Throws<NotSupportedException>(() =>
            GameDefinitionParser.Parse(Definition().Replace("\"schemaVersion\":1", "\"schemaVersion\":2")));
    }

    [Fact]
    public void RejectsUnsupportedRequiredFeature() {
        Assert.Throws<NotSupportedException>(() =>
            GameDefinitionParser.Parse(Definition(extra: ""","requiredFeatures":["overclocking"]""")));
    }

    private const string ChanceFeature = ""","requiredFeatures":["outputChance"]""";

    private static string Recipe(string input, string output) =>
        $$"""[{"id":"r","name":"R","machineIds":["smelter"],"duration":2,"inputs":[{{input}}],"outputs":[{{output}}]}]""";

    [Fact]
    public void ParsesOutputChanceWhenFeatureIsRequired() {
        var definition = GameDefinitionParser.Parse(Definition(
            recipes: Recipe("""{"itemId":"ore","amount":1}""", """{"itemId":"ingot","amount":2,"chance":0.25}"""),
            extra: ChanceFeature));

        Assert.Equal(0.25, definition.Recipes[0].Outputs[0].Chance);
    }

    [Fact]
    public void OutputChanceDefaultsToOne() {
        Assert.Equal(1, GameDefinitionParser.Parse(Definition()).Recipes[0].Outputs[0].Chance);
    }

    [Fact]
    public void RejectsOutputChanceWithoutRequiredFeature() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(
            recipes: Recipe("""{"itemId":"ore","amount":1}""", """{"itemId":"ingot","amount":1,"chance":0.5}"""))));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1.5")]
    [InlineData("-0.1")]
    public void RejectsOutOfRangeChance(string chance) {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(
            recipes: Recipe("""{"itemId":"ore","amount":1}""", $$"""{"itemId":"ingot","amount":1,"chance":{{chance}}}"""),
            extra: ChanceFeature)));
    }

    [Fact]
    public void RejectsInputChance() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(
            recipes: Recipe("""{"itemId":"ore","amount":1,"chance":0.5}""", """{"itemId":"ingot","amount":1}"""),
            extra: ChanceFeature)));
    }

    [Fact]
    public void RejectsDuplicateItemIds() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(
            Definition(items: """[{"id":"ore","name":"A"},{"id":"ore","name":"B"}]""")));
    }

    [Fact]
    public void RejectsUnknownItemReference() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(
            Definition(items: """[{"id":"ingot","name":"Ingot"}]""")));
    }

    [Fact]
    public void RejectsUnknownMachineReference() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(
            Definition(machines: """[{"id":"other","name":"Other"}]""")));
    }

    [Fact]
    public void RejectsInvalidSlug() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(
            Definition(items: """[{"id":"Ore","name":"Ore"},{"id":"ingot","name":"Ingot"}]""")));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void RejectsNonPositiveDuration(string duration) {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(
            Definition(recipes: $$"""[{"id":"r","name":"R","machineIds":["smelter"],"duration":{{duration}},"inputs":[],"outputs":[{"itemId":"ingot","amount":1}]}]""")));
    }

    [Fact]
    public void RejectsNonPositiveMachineSpeed() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(
            Definition(machines: """[{"id":"smelter","name":"S","speed":0}]""")));
    }

    [Fact]
    public void RejectsNonPositiveAmount() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(
            Definition(recipes: """[{"id":"r","name":"R","machineIds":["smelter"],"duration":1,"inputs":[{"itemId":"ore","amount":0}],"outputs":[{"itemId":"ingot","amount":1}]}]""")));
    }
}
