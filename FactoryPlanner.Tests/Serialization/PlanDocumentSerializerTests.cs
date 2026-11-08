using System.Text.Json;
using System.Text.Json.Nodes;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Persistence;

namespace FactoryPlanner.Tests.Serialization;

public sealed class PlanDocumentSerializerTests {
    private static readonly GameReference PlanGame = new("sample-game", "2.0", "experimental");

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

        var restoredSource = restored.Nodes[0];
        Assert.Equal("Source", restoredSource.Label);
        Assert.Equal("source-icon", restoredSource.IconId);
        Assert.Equal("Produces items", restoredSource.Detail);
        Assert.Equal(new NodeMachine("smelter", "Smelter") { IconId = "smelter-icon" }, restoredSource.Machine);
        Assert.Equal(1.5m, restoredSource.MachineCount);
        Assert.Equal(NodeOrientation.Vertical, restoredSource.Orientation);
        Assert.Equal(10.5, restoredSource.Position.X);
        Assert.Equal(-20.25, restoredSource.Position.Y);
        Assert.Equal(["Primary", "Byproduct"], restoredSource.OutputPorts.Select(port => port.Name));

        Assert.Equal(
            original.Nodes[0].OutputPorts.Cast<OutputPort>().Select(port => port.Id),
            restoredSource.OutputPorts.Cast<OutputPort>().Select(port => port.Id)
        );

        var restoredTarget = restored.Nodes[1];
        var restoredInput = Assert.IsType<InputPort>(restoredTarget.InputPorts[0]);
        Assert.Equal("item-icon", restoredInput.IconId);
        Assert.Equal("3 / cycle", restoredInput.ValueLabel);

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
            Game = new GameReferenceDocument {
                GameId = "sample-game",
                VersionId = "1.0",
                VariantId = "standard"
            }
        };

        var node = new NodeDocument {
            Id = Guid.NewGuid(),
            Label = "Node",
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
        plan.Nodes.Add(new Node(Guid.NewGuid(), "Legacy", new Position(0, 0)));

        var json = PlanDocumentSerializer.Serialize(plan);
        var node = JsonNode.Parse(json)!["nodes"]![0]!.AsObject();
        node.Remove("machine");
        node.Remove("machineCount");
        node.Remove("orientation");

        var restored = PlanDocumentSerializer.Deserialize(node.Root.ToJsonString()).Nodes[0];

        Assert.Null(restored.Machine);
        Assert.Equal(1m, restored.MachineCount);
        Assert.Equal(NodeOrientation.Horizontal, restored.Orientation);
    }

    [Fact]
    public void NonPositiveMachineCountIsRejected() {
        var plan = new Plan(Guid.NewGuid(), "Plan", PlanGame);
        plan.Nodes.Add(new Node(Guid.NewGuid(), "Node", new Position(0, 0)) { MachineCount = 0 });

        Assert.Throws<InvalidDataException>(() => PlanDocumentSerializer.Serialize(plan));
    }

    [Theory]
    [InlineData("name")]
    [InlineData("game")]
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
    public void UnsupportedSchemaVersionsAreRejected() {
        var document = PlanDocumentSerializer.ToDocument(CreatePlan()) with {
            SchemaVersion = PlanDocument.CurrentSchemaVersion + 1
        };

        Assert.Throws<NotSupportedException>(() => PlanDocumentSerializer.FromDocument(document));
    }

    [Fact]
    public void RuntimeGraphsWithDanglingConnectionsCannotBeSerialized() {
        var plan = CreatePlan();

        var detachedNode = new Node("Detached", default) {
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
        var source = new Node(Guid.NewGuid(), "Source", new Position(10.5, -20.25)) {
            IconId = "source-icon",
            Detail = "Produces items",
            Machine = new NodeMachine("smelter", "Smelter") { IconId = "smelter-icon" },
            MachineCount = 1.5m,
            Orientation = NodeOrientation.Vertical,
            OutputPorts = [
                new OutputPort(Guid.NewGuid(), "Primary") {
                    IconId = "item-icon",
                    ValueLabel = "5 / cycle"
                },
                new OutputPort(Guid.NewGuid(), "Byproduct") {
                    ValueLabel = "3 / cycle"
                }
            ]
        };

        var target = new Node(Guid.NewGuid(), "Target", new Position(300, 125)) {
            InputPorts = [
                new InputPort(Guid.NewGuid(), "Input") {
                    IconId = "item-icon",
                    ValueLabel = "3 / cycle"
                }
            ],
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
