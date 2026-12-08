using System.Text.Json;
using System.Text.Json.Nodes;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Persistence;

namespace FactoryPlanner.Tests.Serialization;

public sealed class PlanDocumentSerializerTests {
    private static readonly GameReference PlanGame = new("sample-game", "2.0", "experimental");

    [Theory]
    [InlineData(PlanIconEntityKind.Item)]
    [InlineData(PlanIconEntityKind.Recipe)]
    [InlineData(PlanIconEntityKind.Machine)]
    public void PlanIconsRoundTripWithoutResolvingEntities(PlanIconEntityKind kind) {
        var plan = CreatePlan();
        plan.ChangeIcon(new GameEntityPlanIcon {
            GameId = PlanGame.GameId, EntityKind = kind, EntityId = "unresolved-entity"
        });

        var restored = PlanDocumentSerializer.Deserialize(PlanDocumentSerializer.Serialize(plan));

        Assert.Equal(plan.Icon, restored.Icon);
    }

    [Fact]
    public void ExistingDocumentsWithoutAnIconUseTheDefault() {
        var json = JsonNode.Parse(PlanDocumentSerializer.Serialize(CreatePlan()))!;
        json.AsObject().Remove("icon");

        Assert.Equal(PlanIcon.Default, PlanDocumentSerializer.Deserialize(json.ToJsonString()).Icon);
    }

    [Theory]
    [InlineData("gameId", "")]
    [InlineData("entityId", " ")]
    [InlineData("entityKind", "unknown")]
    public void InvalidIconReferencesAreRejected(string property, string value) {
        var plan = CreatePlan();
        plan.ChangeIcon(new GameEntityPlanIcon {
            GameId = PlanGame.GameId, EntityKind = PlanIconEntityKind.Item, EntityId = "ore"
        });
        var json = JsonNode.Parse(PlanDocumentSerializer.Serialize(plan))!;
        json["icon"]![property] = value;

        Assert.ThrowsAny<Exception>(() => PlanDocumentSerializer.Deserialize(json.ToJsonString()));
    }

    [Fact]
    public void OrderedWaypointsRoundTripWithoutSharingMutableState() {
        var plan = CreatePlan();
        Position[] points = [new(-125.5, 20), new(0, -50), new(700, 200.25)];
        plan.Connections[0].Waypoints.AddRange(points);

        var restored = PlanDocumentSerializer.Deserialize(PlanDocumentSerializer.Serialize(plan));

        Assert.Equal(points, restored.Connections[0].Waypoints);
        restored.Connections[0].Waypoints.Clear();
        Assert.Equal(points, plan.Connections[0].Waypoints);
    }

    [Fact]
    public void LegacyConnectionsDefaultToNoWaypoints() {
        var json = JsonNode.Parse(PlanDocumentSerializer.Serialize(CreatePlan()))!;
        json["connections"]![0]!.AsObject().Remove("waypoints");
        Assert.Empty(PlanDocumentSerializer.Deserialize(json.ToJsonString()).Connections[0].Waypoints);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void NonFiniteWaypointCoordinatesAreRejected(double value) {
        var plan = CreatePlan();
        plan.Connections[0].Waypoints.Add(new Position(value, 0));
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.Serialize(plan));
        var document = PlanDocumentSerializer.ToDocument(CreatePlan());
        var invalid = document with {
            Connections = [document.Connections[0] with { Waypoints = [new PositionDocument { X = 0, Y = value }] }]
        };
        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.FromDocument(invalid));
    }

    [Theory]
    [InlineData(NodeOrientation.Horizontal, "horizontal")]
    [InlineData(NodeOrientation.Vertical, "vertical")]
    [InlineData(NodeOrientation.Left, "left")]
    [InlineData(NodeOrientation.Up, "up")]
    public void OrientationsRoundTripWithoutMovingNodes(NodeOrientation orientation, string serializedName) {
        var plan = CreatePlan();
        var node = plan.Nodes[0];
        node.Orientation = orientation;
        var json = PlanDocumentSerializer.Serialize(plan);
        var stored = JsonNode.Parse(json)!["nodes"]![0]!["orientation"]!.GetValue<string>();
        Assert.Equal(serializedName, stored, ignoreCase: true);
        var restored = PlanDocumentSerializer.Deserialize(json).Nodes[0];
        Assert.Equal(orientation, restored.Orientation);
        Assert.Equal(node.Position, restored.Position);
    }

    [Fact]
    public void MirroringRoundTripsWithoutMovingNodes() {
        var plan = CreatePlan();
        var node = plan.Nodes[0];
        node.Mirrored = true;
        var json = PlanDocumentSerializer.Serialize(plan);
        Assert.True(JsonNode.Parse(json)!["nodes"]![0]!["mirrored"]!.GetValue<bool>());
        var restored = PlanDocumentSerializer.Deserialize(json).Nodes[0];
        Assert.True(restored.Mirrored);
        Assert.Equal(node.Position, restored.Position);
    }
    [Fact]
    public void ExistingDocumentsWithoutMirroringUseTheDefault() {
        var json = JsonNode.Parse(PlanDocumentSerializer.Serialize(CreatePlan()))!;
        json["nodes"]![0]!.AsObject().Remove("mirrored");
        Assert.False(PlanDocumentSerializer.Deserialize(json.ToJsonString()).Nodes[0].Mirrored);
    }
    [Fact]
    public void CompleteEditorGraphRoundTrips() {
        var original = CreatePlan();

        var json = PlanDocumentSerializer.Serialize(original);
        var restored = PlanDocumentSerializer.Deserialize(json);

        using var jsonDocument = JsonDocument.Parse(json);

        Assert.Equal(
            PlanDocument.CurrentSchemaVersion,
            jsonDocument.RootElement.GetProperty("schemaVersion").GetInt32()
        );

        Assert.Equal(original.Id, restored.Id);
        Assert.Equal(original.Name, restored.Name);
        Assert.Equal(original.Game, restored.Game);
        Assert.Equal(original.Nodes.Select(node => node.Id), restored.Nodes.Select(node => node.Id));

        var restoredSource = Assert.IsType<RecipeNode>(restored.Nodes[0]);
        Assert.Equal("smelter", restoredSource.MachineId);
        Assert.Equal("ingot", restoredSource.RecipeId);
        Assert.Equal("", restoredSource.Label);
        Assert.Null(restoredSource.Machine);
        Assert.Equal(1.5m, restoredSource.MachineCount);
        Assert.Equal(NodeOrientation.Vertical, restoredSource.Orientation);
        Assert.Equal(10.5, restoredSource.Position.X);
        Assert.Equal(-20.25, restoredSource.Position.Y);

        Assert.Equal(
            original.Nodes[0].OutputPorts.Cast<OutputPort>().Select(port => port.Id),
            restoredSource.OutputPorts.Cast<OutputPort>().Select(port => port.Id)
        );

        var restoredTarget = restored.Nodes[1];
        var restoredInput = Assert.IsType<InputPort>(restoredTarget.InputPorts[0]);
        Assert.Equal(original.Nodes[1].InputPorts.Cast<InputPort>().Single().Id, restoredInput.Id);
        Assert.Equal("", restoredInput.Name);

        var connection = Assert.Single(restored.Connections);
        Assert.Same(restoredSource, connection.OutputNode);
        Assert.Same(restoredSource.OutputPorts[1], connection.OutputPort);
        Assert.Same(restoredTarget, connection.InputNode);
        Assert.Same(restoredTarget.InputPorts[0], connection.InputPort);
        Assert.Equal(1, connection.OutputIndex);
        Assert.Equal(0, connection.InputIndex);

        var group = Assert.Single(restored.Groups);
        Assert.Equal(original.Groups[0].Id, group.Id);
        Assert.Equal("Production", group.Name);
        Assert.Equal(NodeGroupColor.Teal, group.Color);
        Assert.Equal(restored.Nodes, group.Nodes);
    }

    [Fact]
    public void DocumentCollectionsDefaultToEmpty() {
        var document = new PlanDocument {
            SchemaVersion = PlanDocument.CurrentSchemaVersion,
            Id = Guid.NewGuid(),
            Name = "Empty plan",
            Settings = new PlanSettings(),
            Game = new GameReferenceDocument {
                GameId = "sample-game",
                VersionId = "1.0",
                VariantId = "standard"
            }
        };

        var node = new RecipeNodeDocument {
            Id = Guid.NewGuid(),
            MachineId = "machine",
            RecipeId = "recipe",
            Position = new PositionDocument { X = 0, Y = 0 }
        };

        var group = new NodeGroupDocument {
            Id = Guid.NewGuid(),
            Name = "Group",
            Color = NodeGroupColor.Blue
        };

        Assert.Empty(document.Nodes);
        Assert.Empty(document.Connections);
        Assert.Empty(document.Groups);
        Assert.Empty(node.InputPorts);
        Assert.Empty(node.OutputPorts);
        Assert.Empty(group.NodeIds);
    }

    [Fact]
    public void NodesWithoutMachineSettingsUseDefaults() {
        var plan = new Plan(Guid.NewGuid(), "Legacy plan", PlanGame);
        plan.Nodes.Add(new RecipeNode(Guid.NewGuid(), "test-machine", "test-recipe", new Position(0, 0)) { Label = "Legacy" });

        var json = PlanDocumentSerializer.Serialize(plan);
        var node = JsonNode.Parse(json)!["nodes"]![0]!.AsObject();
        node.Remove("machineCount");
        node.Remove("orientation");

        var restored = Assert.IsType<RecipeNode>(PlanDocumentSerializer.Deserialize(node.Root.ToJsonString()).Nodes[0]);

        Assert.Equal(1m, restored.MachineCount);
        Assert.Equal(NodeOrientation.Horizontal, restored.Orientation);
    }

    [Fact]
    public void NonPositiveMachineCountIsRejected() {
        var plan = new Plan(Guid.NewGuid(), "Plan", PlanGame);
        plan.Nodes.Add(new RecipeNode(Guid.NewGuid(), "test-machine", "test-recipe", new Position(0, 0)) {
            Label = "Node", MachineCount = 0 });

        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.Serialize(plan));
    }

    [Theory]
    [InlineData("name")]
    [InlineData("game")]
    [InlineData("settings")]
    public void MissingRequiredReferencesAreRejected(string propertyName) {
        var json = PlanDocumentSerializer.Serialize(CreatePlan());
        using var document = JsonDocument.Parse(json);

        var properties = document.RootElement
            .EnumerateObject()
            .Where(property => property.Name != propertyName)
            .Select(property => $"\"{property.Name}\":{property.Value.GetRawText()}");

        var malformed = $"{{{string.Join(',', properties)}}}";

        Assert.Throws<JsonException>(() => PlanDocumentSerializer.Deserialize(malformed));
    }

    [Theory]
    [InlineData("name")]
    [InlineData("game")]
    [InlineData("nodes")]
    [InlineData("settings")]
    public void NullNonNullableReferencesAreRejected(string propertyName) {
        var json = PlanDocumentSerializer.Serialize(CreatePlan());
        using var document = JsonDocument.Parse(json);

        var properties = document.RootElement
            .EnumerateObject()
            .Select(property => property.Name == propertyName
                ? $"\"{property.Name}\":null"
                : $"\"{property.Name}\":{property.Value.GetRawText()}");

        var malformed = $"{{{string.Join(',', properties)}}}";

        Assert.Throws<JsonException>(() => PlanDocumentSerializer.Deserialize(malformed));
    }

    [Fact]
    public void DuplicateEditorIdentitiesAreRejected() {
        var document = PlanDocumentSerializer.ToDocument(CreatePlan());
        var nodes = Assert.IsAssignableFrom<IReadOnlyList<NodeDocument>>(document.Nodes);
        var firstOutputs = Assert.IsAssignableFrom<IReadOnlyList<PortDocument>>(nodes[0].OutputPorts);
        var secondInputs = Assert.IsAssignableFrom<IReadOnlyList<PortDocument>>(nodes[1].InputPorts);
        var duplicatePort = secondInputs[0] with { Id = firstOutputs[0].Id };
        var duplicateNode = nodes[1] with { InputPorts = [duplicatePort] };
        var malformed = document with { Nodes = [nodes[0], duplicateNode] };

        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.FromDocument(malformed));
    }

    [Fact]
    public void DanglingConnectionEndpointsAreRejected() {
        var document = PlanDocumentSerializer.ToDocument(CreatePlan());
        var connections = Assert.IsAssignableFrom<IReadOnlyList<ConnectionDocument>>(document.Connections);

        var malformed = document with {
            Connections = [connections[0] with { OutputPortId = Guid.NewGuid() }]
        };

        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.FromDocument(malformed));
    }

    [Fact]
    public void DanglingGroupMembersAreRejected() {
        var document = PlanDocumentSerializer.ToDocument(CreatePlan());
        var groups = Assert.IsAssignableFrom<IReadOnlyList<NodeGroupDocument>>(document.Groups);

        var malformed = document with {
            Groups = [groups[0] with { NodeIds = [Guid.NewGuid()] }]
        };

        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.FromDocument(malformed));
    }

    [Fact]
    public void MalformedValuesAreRejected() {
        var document = PlanDocumentSerializer.ToDocument(CreatePlan());
        var nodes = Assert.IsAssignableFrom<IReadOnlyList<NodeDocument>>(document.Nodes);

        var malformed = document with {
            Nodes = [nodes[0] with { Position = new PositionDocument { X = double.NaN, Y = 0 } }, nodes[1]]
        };

        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.FromDocument(malformed));
    }

    [Fact]
    public void ClockAndModulesRoundTrip() {
        var plan = CreatePlan();
        var recipe = plan.Nodes.OfType<RecipeNode>().First();
        recipe.Clock = 1.25m;
        recipe.Modules = new Dictionary<string, int> { ["speed-module"] = 2, ["sloop"] = 1 };

        var restored = PlanDocumentSerializer.Deserialize(PlanDocumentSerializer.Serialize(plan));
        var restoredRecipe = restored.Nodes.OfType<RecipeNode>().First();

        Assert.Equal(1.25m, restoredRecipe.Clock);
        Assert.Equal(recipe.Modules, restoredRecipe.Modules);
        Assert.NotSame(recipe.Modules, restoredRecipe.Modules);
    }

    [Fact]
    public void Version3DocumentsLoadWithDefaultClockAndNoModules() {
        var json = JsonNode.Parse(PlanDocumentSerializer.Serialize(CreatePlan()))!;
        json["schemaVersion"] = 3;
        foreach (var node in json["nodes"]!.AsArray().Select(node => node!.AsObject())) {
            node.Remove("clock");
            node.Remove("modules");
        }

        var restored = PlanDocumentSerializer.Deserialize(json.ToJsonString());

        Assert.All(restored.Nodes.OfType<RecipeNode>(), node => {
            Assert.Equal(1m, node.Clock);
            Assert.Empty(node.Modules);
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositiveClocksAreRejected(int clock) {
        var plan = CreatePlan();
        plan.Nodes.OfType<RecipeNode>().First().Clock = clock;

        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.ToDocument(plan));
    }

    [Fact]
    public void NonPositiveModuleCountsAreRejected() {
        var plan = CreatePlan();
        plan.Nodes.OfType<RecipeNode>().First().Modules = new Dictionary<string, int> { ["speed-module"] = 0 };

        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.ToDocument(plan));
    }

    [Fact]
    public void SchemaVersionsBelowTheMinimumAreRejected() {
        var document = PlanDocumentSerializer.ToDocument(CreatePlan()) with {
            SchemaVersion = PlanDocument.MinimumSchemaVersion - 1
        };

        Assert.Throws<NotSupportedException>(() => PlanDocumentSerializer.FromDocument(document));
    }

    [Fact]
    public void UnsupportedSchemaVersionsAreRejected() {
        var document = PlanDocumentSerializer.ToDocument(CreatePlan()) with {
            SchemaVersion = PlanDocument.CurrentSchemaVersion + 1
        };

        Assert.Throws<NotSupportedException>(() => PlanDocumentSerializer.FromDocument(document));
    }

    [Fact]
    public void RuntimeGraphsWithDanglingConnectionsCannotBeSerialized() {
        var plan = CreatePlan();

        var detachedNode = new RecipeNode("test-machine", "test-recipe", default) {
            Label = "Detached",
            OutputPorts = [new OutputPort("Detached output")]
        };

        plan.Connections.Add(new NodeConnection(
            detachedNode,
            detachedNode.OutputPorts[0],
            plan.Nodes[1],
            plan.Nodes[1].InputPorts[0]
        ));

        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.Serialize(plan));
    }

    private static Plan CreatePlan() {
        var source = new RecipeNode(Guid.NewGuid(), "smelter", "ingot", new Position(10.5, -20.25)) {
            MachineCount = 1.5m,
            Orientation = NodeOrientation.Vertical,
            OutputPorts = [new OutputPort("Primary"), new OutputPort("Byproduct")]
        };

        var target = new RecipeNode(Guid.NewGuid(), "assembler", "plate", new Position(300, 125)) {
            InputPorts = [new InputPort("Input")],
            OutputPorts = [new OutputPort(Guid.NewGuid(), "Result")]
        };

        var plan = new Plan(Guid.NewGuid(), "Complete plan", PlanGame);
        plan.Nodes.AddRange([source, target]);
        plan.Connections.Add(new NodeConnection(source, source.OutputPorts[1], target, target.InputPorts[0]));

        plan.Groups.Add(new NodeGroup(
            Guid.NewGuid(),
            [source, target],
            "Production",
            NodeGroupColor.Teal
        ));

        return plan;
    }
}
