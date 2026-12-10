using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Persistence;

namespace FactoryPlanner.Tests.Definitions;

public sealed class RecipeCatalogTests {
    private const string DefinitionJson = """
        {"schemaVersion":1,"revision":1,"game":{"id":"g","version":"1","variant":"v"},"rateUnit":"minute",
        "items":[{"id":"ore","name":"Ore","icon":"ore"},{"id":"ingot","name":"Ingot"}],
        "machines":[{"id":"smelter","name":"Smelter","icon":"smelter"},{"id":"foundry","name":"Foundry"}],
        "recipes":[
          {"id":"smelt","name":"Smelt","icon":"smelt","machineIds":["smelter","foundry"],"duration":2,
           "inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"ingot","amount":1}]},
          {"id":"alloy","name":"Alloy","machineIds":["foundry"],"duration":4,
           "inputs":[{"itemId":"ingot","amount":2}],"outputs":[{"itemId":"ore","amount":1}]}
        ]}
        """;

    private static readonly RecipeCatalog Catalog = new(GameDefinitionParser.Parse(DefinitionJson));

    [Fact]
    public void PreviewUsesBaseSecondsAndPerCraftAmounts() {
        var preview = Catalog.GetPreview(Catalog.Choices.Single(choice => choice.RecipeId == "alloy"));

        Assert.Equal(4, preview.DurationSeconds);
        Assert.Equal(new RecipeIngredient("Ingot", null, 2), Assert.Single(preview.Inputs));
        Assert.Equal(new RecipeIngredient("Ore", "ore", 1), Assert.Single(preview.Outputs));
    }

    [Fact]
    public void ChoicesListEachMachineOfARecipe() {
        Assert.Equal(
            [("smelter", "smelt"), ("foundry", "smelt"), ("foundry", "alloy")],
            Catalog.Choices.Select(choice => (choice.MachineId, choice.RecipeId))
        );
    }

    [Fact]
    public void CreatedNodeGetsPortsAndNamesFromTheRecipe() {
        var node = Catalog.CreateNode(Catalog.Choices[1], new Position(4, 8));

        Assert.Equal("foundry", node.MachineId);
        Assert.Equal("smelt", node.RecipeId);
        Assert.Equal("Smelt", node.Label);
        Assert.Equal("Foundry", node.Machine?.Name);
        Assert.Null(node.Error);
        Assert.Equal("Ore", Assert.Single(node.InputPorts).Name);
        Assert.Equal("ingot", Assert.IsType<OutputPort>(Assert.Single(node.OutputPorts)).ItemId);
    }

    [Fact]
    public void ResolvingARestoredNodeKeepsPortIdentities() {
        var original = Catalog.CreateNode(Catalog.Choices[0], default);
        var plan = new Plan(Guid.NewGuid(), "Plan", new GameReference("g", "1", "v"));
        plan.Nodes.Add(original);

        var restored = PlanDocumentSerializer.Deserialize(PlanDocumentSerializer.Serialize(plan));
        Catalog.Resolve(restored);

        var node = Assert.Single(restored.Nodes);
        Assert.Equal("Ore", node.InputPorts[0].Name);
        Assert.Equal(((InputPort)original.InputPorts[0]).Id, ((InputPort)node.InputPorts[0]).Id);
        Assert.Null(node.Error);
    }

    [Theory]
    [InlineData("missing", "smelt", "Unknown machine 'missing'.")]
    [InlineData("smelter", "missing", "Unknown recipe 'missing'.")]
    public void UnknownIdsProduceAnErrorState(string machineId, string recipeId, string error) {
        var node = new RecipeNode(machineId, recipeId, default);

        Catalog.Resolve(node);

        Assert.Equal(error, node.Error);
    }

    [Fact]
    public void MachineThatCannotRunTheRecipeProducesAnErrorState() {
        var definition = GameDefinitionParser.Parse(DefinitionJson.Replace(
            "\"machineIds\":[\"smelter\",\"foundry\"]",
            "\"machineIds\":[\"smelter\"]"
        ));
        var node = new RecipeNode("foundry", "smelt", default);

        new RecipeCatalog(definition).Resolve(node);

        Assert.Equal("Foundry cannot run Smelt.", node.Error);
    }

    [Fact]
    public void PortCountMismatchProducesAnErrorState() {
        var node = new RecipeNode("smelter", "smelt", default);

        Catalog.Resolve(node);

        Assert.Equal("Smelt no longer matches this node's ports.", node.Error);
    }

    [Fact]
    public void ChangingTheRecipeKeepsPortsForSharedItemsAndReportsTheRest() {
        var node = Catalog.CreateNode(Catalog.Choices[0], default);
        var oldInput = node.InputPorts[0];
        var oldOutput = node.OutputPorts[0];

        var removed = Catalog.ChangeRecipe(node, Catalog.Choices[2]);

        Assert.Equal("alloy", node.RecipeId);
        Assert.Equal("foundry", node.MachineId);
        Assert.Equal("Alloy", node.Label);
        Assert.Equal("Ingot", node.InputPorts[0].Name);
        Assert.Equal("Ore", node.OutputPorts[0].Name);
        Assert.DoesNotContain(oldInput, node.InputPorts);
        Assert.DoesNotContain(oldOutput, node.OutputPorts);
        Assert.Equal([oldInput, oldOutput], removed);
    }

    [Fact]
    public void ChangingTheMachineConformsClockAndModulesToIt() {
        var catalog = new RecipeCatalog(GameDefinitionParser.Parse("""
            {"schemaVersion":1,"revision":1,"game":{"id":"g","version":"1","variant":"v"},"rateUnit":"minute",
            "requiredFeatures":["machineClock","machineModules"],
            "items":[{"id":"ore","name":"Ore"},{"id":"ingot","name":"Ingot"}],
            "modules":[{"id":"speed","name":"Speed","effects":{"speed":0.5}}],
            "machines":[
              {"id":"smelter","name":"Smelter","clock":{"min":0.5,"max":2.5},"moduleSlots":{"count":2}},
              {"id":"foundry","name":"Foundry","clock":{"min":0.5,"max":1.5},"moduleSlots":{"count":1}},
              {"id":"basic","name":"Basic"}],
            "recipes":[{"id":"smelt","name":"Smelt","machineIds":["smelter","foundry","basic"],"duration":2,
              "inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"ingot","amount":1}]}]}
            """));
        var node = catalog.CreateNode(catalog.Choices[0], default);
        node.Clock = 2.5m;
        node.Modules = new Dictionary<string, int> { ["speed"] = 2 };

        catalog.ChangeRecipe(node, catalog.Choices[1]);

        Assert.Equal(1.5m, node.Clock);
        Assert.Equal(new Dictionary<string, int> { ["speed"] = 1 }, node.Modules);

        catalog.ChangeRecipe(node, catalog.Choices[2]);

        Assert.Equal(1m, node.Clock);
        Assert.Empty(node.Modules);
    }

    [Fact]
    public void ChangingToTheSameItemsKeepsEveryPort() {
        var node = Catalog.CreateNode(Catalog.Choices[0], default);
        var input = node.InputPorts[0];

        var removed = Catalog.ChangeRecipe(node, Catalog.Choices[1]);

        Assert.Empty(removed);
        Assert.Same(input, node.InputPorts[0]);
        Assert.Equal("foundry", node.MachineId);
    }

    [Fact]
    public void ResolvingClearsAnEarlierError() {
        var node = Catalog.CreateNode(Catalog.Choices[0], default);
        node.RecipeId = "missing";
        Catalog.Resolve(node);
        Assert.NotNull(node.Error);

        node.RecipeId = "smelt";
        Catalog.Resolve(node);

        Assert.Null(node.Error);
    }

    [Fact]
    public void PlansWithTheFirstSchemaAreNotSupported() {
        var document = new PlanDocument {
            SchemaVersion = 1,
            Id = Guid.NewGuid(),
            Name = "Old",
            Settings = new PlanSettings(),
            Game = new GameReferenceDocument { GameId = "g", VersionId = "1", VariantId = "v" }
        };

        Assert.Throws<NotSupportedException>(() => PlanDocumentSerializer.FromDocument(document));
    }

    private static readonly RecipeCatalog PowerCatalog = new(GameDefinitionParser.Parse("""
        {"schemaVersion":1,"revision":1,"game":{"id":"g","version":"1","variant":"v"},"rateUnit":"minute","requiredFeatures":["power"],
        "items":[{"id":"ore","name":"Ore"},{"id":"ingot","name":"Ingot"},{"id":"watts","name":"Watts","kind":"power","unit":"W"}],
        "machines":[{"id":"electric","name":"Electric","power":{"itemId":"watts","rate":5}},{"id":"plain","name":"Plain"}],
        "recipes":[{"id":"smelt","name":"Smelt","machineIds":["electric","plain"],"duration":2,
           "inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"ingot","amount":1}]}]}
        """));

    [Fact]
    public void ANodeOfAPoweredMachineHasAPowerInputAfterTheRecipeInputs() {
        var node = PowerCatalog.CreateNode(PowerCatalog.Choices.Single(choice => choice.MachineId == "electric"), default);

        Assert.Equal(["ore", "watts"], node.InputPorts.Cast<NodePort>().Select(port => port.ItemId));
        Assert.Null(node.Error);
    }

    [Fact]
    public void ChangingToAMachineWithoutPowerRemovesThePowerPort() {
        var node = PowerCatalog.CreateNode(PowerCatalog.Choices.Single(choice => choice.MachineId == "electric"), default);
        var power = node.InputPorts[1];

        var removed = PowerCatalog.ChangeMachine(node, "plain");

        Assert.Same(power, Assert.Single(removed));
        Assert.Single(node.InputPorts);
        Assert.Null(node.Error);
    }
}
