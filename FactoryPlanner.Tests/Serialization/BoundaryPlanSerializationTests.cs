using System.Text.Json;
using System.Text.Json.Nodes;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Persistence;

namespace FactoryPlanner.Tests.Serialization;

public sealed class BoundaryPlanSerializationTests {
    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(12.5)]
    public void MixedNodesAndSettingsRoundTrip(double? maximumRate) {
        var plan = CreatePlan();
        var supply = Assert.IsType<SupplyNode>(plan.Nodes[0]);
        supply.MaximumRate = maximumRate;
        plan.Settings = new PlanSettings {
            Mode = PlanningMode.CapacityDriven,
            Objective = PlanningObjective.MaximizeTargetOutput
        };

        var restored = PlanDocumentSerializer.Deserialize(PlanDocumentSerializer.Serialize(plan));

        Assert.Equal(plan.Settings, restored.Settings);
        var restoredSupply = Assert.IsType<SupplyNode>(restored.Nodes[0]);
        var restoredRecipe = Assert.IsType<RecipeNode>(restored.Nodes[1]);
        var restoredTarget = Assert.IsType<TargetNode>(restored.Nodes[2]);
        Assert.Equal("ore", restoredSupply.ItemId);
        Assert.Equal(maximumRate, restoredSupply.MaximumRate);
        Assert.Equal(1.25m, restoredRecipe.MachineCount);
        Assert.Equal("plate", restoredTarget.ItemId);
        Assert.Equal(2.5, restoredTarget.Rate);
        Assert.Equal(plan.Nodes.Select(node => node.Id), restored.Nodes.Select(node => node.Id));
        Assert.Equal(plan.Connections.Select(connection => connection.Id), restored.Connections.Select(connection => connection.Id));
        Assert.Same(restoredSupply.OutputPorts[0], restored.Connections[0].OutputPort);
        Assert.Same(restoredRecipe.InputPorts[0], restored.Connections[0].InputPort);
        Assert.Same(restoredTarget.InputPorts[0], restored.Connections[1].InputPort);
        Assert.NotSame(supply.OutputPorts[0], restoredSupply.OutputPorts[0]);
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidBoundaryRatesAreRejected(double rate) {
        var plan = CreatePlan();
        Assert.IsType<SupplyNode>(plan.Nodes[0]).MaximumRate = rate;
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.Serialize(plan));
        Assert.IsType<SupplyNode>(plan.Nodes[0]).MaximumRate = null;
        Assert.IsType<TargetNode>(plan.Nodes[2]).Rate = rate;
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.Serialize(plan));

        var document = PlanDocumentSerializer.ToDocument(CreatePlan());
        var supply = Assert.IsType<SupplyNodeDocument>(document.Nodes[0]);
        var target = Assert.IsType<TargetNodeDocument>(document.Nodes[2]);
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.FromDocument(document with {
            Nodes = [supply with { MaximumRate = rate }, document.Nodes[1], target]
        }));
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.FromDocument(document with {
            Nodes = [supply, document.Nodes[1], target with { Rate = rate }]
        }));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoundaryConnectionsCannotBeShared(bool supplyBoundary) {
        var plan = CreatePlan();
        var connection = plan.Connections[supplyBoundary ? 0 : 1];
        plan.Connections.Add(new NodeConnection(connection.OutputNode, connection.OutputPort,
            connection.InputNode, connection.InputPort));
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.Serialize(plan));

        var document = PlanDocumentSerializer.ToDocument(CreatePlan());
        var duplicate = document.Connections[supplyBoundary ? 0 : 1] with { Id = Guid.NewGuid() };
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.FromDocument(document with {
            Connections = [.. document.Connections, duplicate]
        }));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoundariesRequireTheirSinglePort(bool supplyBoundary) {
        var plan = CreatePlan();
        plan.Connections.Clear();
        var node = plan.Nodes[supplyBoundary ? 0 : 2];
        node.InputPorts.Clear();
        node.OutputPorts.Clear();
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.Serialize(plan));

        var document = PlanDocumentSerializer.ToDocument(CreatePlan());
        var nodes = document.Nodes.ToArray();
        var index = supplyBoundary ? 0 : 2;
        nodes[index] = nodes[index] with { InputPorts = [], OutputPorts = [] };
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.FromDocument(document with { Nodes = nodes }));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConnectionIdsMustBeNonemptyAndUnique(bool emptyId) {
        var document = PlanDocumentSerializer.ToDocument(CreatePlan());
        var invalidId = emptyId ? Guid.Empty : document.Nodes[0].Id;
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.FromDocument(document with {
            Connections = [document.Connections[0] with { Id = invalidId }, document.Connections[1]]
        }));
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.FromDocument(document with {
            Connections = [document.Connections[0], document.Connections[1] with { Id = document.Connections[0].Id }]
        }));
    }

    [Theory]
    [InlineData(PlanningMode.TargetDriven, PlanningObjective.MaximizeTargetOutput)]
    [InlineData(PlanningMode.CapacityDriven, PlanningObjective.MinimizeExternalSupply)]
    [InlineData((PlanningMode)99, PlanningObjective.MinimizeSurplus)]
    [InlineData(PlanningMode.TargetDriven, (PlanningObjective)99)]
    public void InvalidSettingsAreRejected(PlanningMode mode, PlanningObjective objective) {
        var plan = CreatePlan();
        plan.Settings = new PlanSettings { Mode = mode, Objective = objective };
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.Serialize(plan));
        var document = PlanDocumentSerializer.ToDocument(CreatePlan()) with { Settings = plan.Settings };
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.FromDocument(document));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void OtherSchemasAreRejectedBeforeReadingNodes(int version) {
        Assert.Throws<NotSupportedException>(() => PlanDocumentSerializer.Deserialize($"{{\"schemaVersion\":{version}}}"));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("{}")]
    [InlineData("{\"schemaVersion\":null}")]
    [InlineData("{\"schemaVersion\":\"3\"}")]
    [InlineData("{\"schemaVersion\":3.5}")]
    public void MalformedHeadersProduceJsonErrors(string json) {
        Assert.Throws<JsonException>(() => PlanDocumentSerializer.Deserialize(json));
    }

    [Fact]
    public void UnknownNodeKindsAreRejected() {
        var json = JsonNode.Parse(PlanDocumentSerializer.Serialize(CreatePlan()))!;
        json["nodes"]![0]!["kind"] = "unknown";
        Assert.Throws<JsonException>(() => PlanDocumentSerializer.Deserialize(json.ToJsonString()));
    }

    private static Plan CreatePlan() {
        var plan = new Plan(Guid.NewGuid(), "Production", new GameReference("sample-game", "1", "standard"));
        var supply = new SupplyNode("ore", new Position(10, 20));
        var recipe = new RecipeNode("smelter", "plate", new Position(100, 20)) {
            MachineCount = 1.25m,
            InputPorts = [new InputPort("Ore")],
            OutputPorts = [new OutputPort("Plate")]
        };
        var target = new TargetNode("plate", 2.5, new Position(200, 20));
        plan.Nodes.AddRange([supply, recipe, target]);
        plan.Connections.Add(new NodeConnection(supply, supply.OutputPorts[0], recipe, recipe.InputPorts[0]));
        plan.Connections.Add(new NodeConnection(recipe, recipe.OutputPorts[0], target, target.InputPorts[0]));
        return plan;
    }
}
