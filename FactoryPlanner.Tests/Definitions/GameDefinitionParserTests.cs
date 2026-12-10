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
    public void ParsesExtractionFixture() {
        var definition = GameDefinitionParser.Parse(Fixture("valid/definition-extraction.json"));
        Assert.All(definition.Recipes, recipe => Assert.Empty(recipe.Inputs));
        Assert.Equal([1, 2, 4], definition.Machines.Select(machine => machine.Speed));
        Assert.Equal([0.5, 1, 2], definition.Recipes.Select(recipe => recipe.Outputs[0].Amount));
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

    private const string FamilyFeature = ""","requiredFeatures":["machineFamilySpeeds"]""";

    private static string FamilyRecipe(string families) =>
        $$"""[{"id":"r","name":"R","families":{{families}},"machineIds":["smelter"],"duration":2,"inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"ingot","amount":1}]}]""";

    private static string FamilyMachine(string familySpeeds) =>
        $$"""[{"id":"smelter","name":"Smelter","speed":2,"familySpeeds":{{familySpeeds}}}]""";

    [Fact]
    public void ResolvesMachineSpeedFromTheRecipeFamily() {
        var definition = GameDefinitionParser.Parse(Definition(
            machines: FamilyMachine("""{"advanced":1.5}"""), recipes: FamilyRecipe("""["advanced"]"""), extra: FamilyFeature));

        Assert.Equal(1.5, definition.Machines[0].SpeedFor(definition.Recipes[0]));
    }

    [Fact]
    public void FallsBackToMachineSpeedWhenNoFamilyMatches() {
        var recipes = """
            [{"id":"r","name":"R","families":["advanced"],"machineIds":["smelter"],"duration":2,"inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"ingot","amount":1}]},
            {"id":"q","name":"Q","machineIds":["smelter"],"duration":2,"inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"ingot","amount":1}]}]
            """;
        var definition = GameDefinitionParser.Parse(Definition(
            machines: FamilyMachine("""{"advanced":1.5}"""), recipes: recipes, extra: FamilyFeature));

        Assert.Equal(2, definition.Machines[0].SpeedFor(definition.Recipes[1]));
    }

    [Fact]
    public void RejectsFamiliesWithoutRequiredFeature() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(
            machines: FamilyMachine("""{"advanced":1.5}"""), recipes: FamilyRecipe("""["advanced"]"""))));
    }

    [Fact]
    public void RejectsSeveralFamiliesAtDifferentSpeedsOnOneMachine() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(
            machines: FamilyMachine("""{"a":1.5,"b":3}"""), recipes: FamilyRecipe("""["a","b"]"""), extra: FamilyFeature)));
    }

    [Fact]
    public void AcceptsSeveralFamiliesAtTheSameSpeedOnOneMachine() {
        var definition = GameDefinitionParser.Parse(Definition(
            machines: FamilyMachine("""{"a":1.5,"b":1.5}"""), recipes: FamilyRecipe("""["a","b"]"""), extra: FamilyFeature));

        Assert.Equal(1.5, definition.Machines[0].SpeedFor(definition.Recipes[0]));
    }

    [Fact]
    public void RejectsMachineFamilyNoRecipeUses() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(
            machines: FamilyMachine("""{"unused":1.5}"""), extra: FamilyFeature)));
    }

    [Fact]
    public void RejectsNonPositiveFamilySpeed() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(
            machines: FamilyMachine("""{"advanced":0}"""), recipes: FamilyRecipe("""["advanced"]"""), extra: FamilyFeature)));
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

    private const string ClockFeature = ""","requiredFeatures":["machineClock"]""";
    private const string ModulesFeature = ""","requiredFeatures":["machineModules"]""";

    private static string ClockMachine(string clock) =>
        $$"""[{"id":"smelter","name":"Smelter","clock":{{clock}}}]""";

    private static string SlotsMachine(string slots) =>
        $$"""[{"id":"smelter","name":"Smelter","moduleSlots":{{slots}}}]""";

    [Fact]
    public void ParsesClockAndSlotsFixture() {
        var definition = GameDefinitionParser.Parse(Fixture("valid/definition-clock-and-slots.json"));

        Assert.Equal(2.5, definition.Machines[0].Clock!.Max);
        Assert.Equal("power-shard", definition.Machines[0].Clock!.UnlockItem!.ItemId);
        Assert.Equal(0.5, definition.Machines[1].ModuleSlots!.EffectScale);
        Assert.Equal(1, definition.Machines[0].ModuleSlots!.EffectScale);
    }

    [Fact]
    public void ParsesModulesFixture() {
        var definition = GameDefinitionParser.Parse(Fixture("valid/definition-modules.json"));

        Assert.Equal(-0.05, definition.Modules[1].Effects.Speed);
        Assert.Equal(0.04, definition.Modules[1].Effects.Productivity);
        Assert.Equal(0.2, definition.EffectLimits.MinSpeed);
        Assert.Equal(3, definition.EffectLimits.MaxProductivity);
        Assert.Equal([ModuleEffect.Productivity], definition.Recipes[1].ForbiddenEffects);
    }

    [Theory]
    [InlineData("""{"min":0.01,"max":2.5}""")]
    [InlineData("""{"min":1,"max":1}""")]
    public void AcceptsClockRangesThatIncludeOne(string clock) {
        var definition = GameDefinitionParser.Parse(Definition(machines: ClockMachine(clock), extra: ClockFeature));

        Assert.NotNull(definition.Machines[0].Clock);
    }

    [Theory]
    [InlineData("""{"min":0,"max":2}""")]
    [InlineData("""{"min":1.5,"max":2}""")]
    [InlineData("""{"min":0.5,"max":0.9}""")]
    [InlineData("""{"min":0.5,"max":2,"unlockItem":{"itemId":"ore","step":0}}""")]
    [InlineData("""{"min":0.5,"max":2,"unlockItem":{"itemId":"missing","step":0.5}}""")]
    public void RejectsInvalidClock(string clock) {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(machines: ClockMachine(clock), extra: ClockFeature)));
    }

    [Fact]
    public void RejectsClockWithoutRequiredFeature() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(machines: ClockMachine("""{"min":0.5,"max":2}"""))));
    }

    [Theory]
    [InlineData("""{"count":0}""")]
    [InlineData("""{"count":1,"effectScale":0}""")]
    [InlineData("""{"count":1,"forbiddenEffects":["speed","speed"]}""")]
    public void RejectsInvalidModuleSlots(string slots) {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(machines: SlotsMachine(slots), extra: ModulesFeature)));
    }

    [Fact]
    public void RejectsModulesWithoutRequiredFeature() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(machines: SlotsMachine("""{"count":1}"""))));
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(
            Definition(extra: ""","modules":[{"id":"m","name":"M","effects":{"speed":0.1}}]""")));
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(
            Definition(extra: ""","effectLimits":{"minSpeed":0.2}""")));
    }

    [Fact]
    public void RejectsDuplicateModuleIds() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(
            extra: ""","requiredFeatures":["machineModules"],"modules":[{"id":"m","name":"M","effects":{}},{"id":"m","name":"N","effects":{}}]""")));
    }

    [Theory]
    [InlineData("""{"minSpeed":-1}""")]
    [InlineData("""{"maxProductivity":-1}""")]
    public void RejectsInvalidEffectLimits(string limits) {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(
            extra: $$""","requiredFeatures":["machineModules"],"effectLimits":{{limits}}""")));
    }

    private const string PowerItems = """[{"id":"ore","name":"Ore"},{"id":"ingot","name":"Ingot"},{"id":"watts","name":"Watts","kind":"power","unit":"W"}]""";
    private const string PowerFeature = ""","requiredFeatures":["power"]""";

    private static string PowerMachine(string power) =>
        $$"""[{"id":"smelter","name":"Smelter","power":{{power}}}]""";

    [Fact]
    public void ParsesPowerFixture() {
        var definition = GameDefinitionParser.Parse(Fixture("valid/definition-power.json"));

        Assert.Equal(ItemKind.Power, definition.Items[0].Kind);
        Assert.Equal("W", definition.Items[0].Unit);
        Assert.Equal(1.321928, definition.Machines[0].Power!.ClockExponent);
        Assert.Equal(2, definition.Machines[0].Power!.ProductivityExponent);
    }

    [Fact]
    public void PowerExponentsDefaultToLinearClockAndNoProductivity() {
        var definition = GameDefinitionParser.Parse(Definition(items: PowerItems,
            machines: PowerMachine("""{"itemId":"watts","rate":5}"""), extra: PowerFeature));

        Assert.Equal(1, definition.Machines[0].Power!.ClockExponent);
        Assert.Equal(0, definition.Machines[0].Power!.ProductivityExponent);
    }

    [Fact]
    public void RejectsMachinePowerOnAnItemThatIsNotPower() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Fixture("invalid/definition-power-unknown-item.json")));
    }

    [Theory]
    [InlineData("""{"itemId":"watts","rate":0}""")]
    [InlineData("""{"itemId":"watts","rate":5,"clockExponent":-1}""")]
    [InlineData("""{"itemId":"watts","rate":5,"productivityExponent":-1}""")]
    [InlineData("""{"itemId":"missing","rate":5}""")]
    public void RejectsInvalidMachinePower(string power) {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(items: PowerItems, machines: PowerMachine(power), extra: PowerFeature)));
    }

    [Fact]
    public void RejectsPowerWithoutRequiredFeature() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(items: PowerItems)));
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(machines: PowerMachine("""{"itemId":"ore","rate":5}"""))));
    }

    [Fact]
    public void RejectsAPowerItemWithoutAUnit() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(
            items: """[{"id":"ore","name":"Ore"},{"id":"ingot","name":"Ingot"},{"id":"watts","name":"Watts","kind":"power"}]""", extra: PowerFeature)));
    }

    [Fact]
    public void RejectsARecipePowerRateOnAMachineWithoutPower() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(items: PowerItems, extra: PowerFeature,
            recipes: """[{"id":"r","name":"R","machineIds":["smelter"],"duration":2,"power":{"rate":3},"inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"ingot","amount":1}]}]""")));
    }

    [Fact]
    public void RejectsARecipeThatTakesTheMachinePowerItemAsInput() {
        Assert.Throws<InvalidDataException>(() => GameDefinitionParser.Parse(Definition(items: PowerItems,
            machines: PowerMachine("""{"itemId":"watts","rate":5}"""), extra: PowerFeature,
            recipes: """[{"id":"r","name":"R","machineIds":["smelter"],"duration":2,"inputs":[{"itemId":"watts","amount":1}],"outputs":[{"itemId":"ingot","amount":1}]}]""")));
    }
}
