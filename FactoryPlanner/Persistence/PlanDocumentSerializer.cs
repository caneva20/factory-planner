using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Serialization;
using System.Text.Json;

namespace FactoryPlanner.Persistence;

public static class PlanDocumentSerializer {
    public static string Serialize(Plan plan) {
        return JsonSerialization.Serialize(ToDocument(plan));
    }

    public static Plan Deserialize(string json) {
        using var header = JsonDocument.Parse(json);
        if (header.RootElement.ValueKind != JsonValueKind.Object) {
            throw new JsonException("A plan must be a JSON object.");
        }
        if (!header.RootElement.TryGetProperty("schemaVersion", out var version)
            || version.ValueKind != JsonValueKind.Number
            || !version.TryGetInt32(out var schemaVersion)) {
            throw new JsonException("A plan schema version must be an integer.");
        }
        RequireSupportedVersion(schemaVersion);

        return FromDocument(JsonSerialization.Deserialize<PlanDocument>(json));
    }

    public static PlanDocument ToDocument(Plan plan) {
        plan.Settings.Validate();
        BoundaryConnections.Validate(plan.Connections);
        var editorIds = new HashSet<Guid>();
        var nodes = new HashSet<Node>(ReferenceEqualityComparer.Instance);
        var inputPorts = new HashSet<InputPort>(ReferenceEqualityComparer.Instance);
        var outputPorts = new HashSet<OutputPort>(ReferenceEqualityComparer.Instance);

        var nodeDocuments = plan.Nodes.Select(node => {
            RegisterId(editorIds, node.Id, "node");
            RequireFinitePosition(node.Position);
            RequireOrientation(node.Orientation);

            if (!nodes.Add(node)) {
                throw new InvalidDataException($"Node '{node.Id}' appears more than once.");
            }

            var inputDocuments = node.InputPorts.Select(port => {
                if (port is not InputPort inputPort) {
                    throw new InvalidDataException("Only persisted input port types can be saved.");
                }

                RegisterId(editorIds, inputPort.Id, "port");
                inputPorts.Add(inputPort);

                return ToDocument(inputPort);
            }).ToArray();

            var outputDocuments = node.OutputPorts.Select(port => {
                if (port is not OutputPort outputPort) {
                    throw new InvalidDataException("Only persisted output port types can be saved.");
                }

                RegisterId(editorIds, outputPort.Id, "port");
                outputPorts.Add(outputPort);

                return ToDocument(outputPort);
            }).ToArray();

            var document = CreateNodeDocument(node);
            return document with {
                Orientation = node.Orientation,
                Mirrored = node.Mirrored,
                InputPorts = inputDocuments,
                OutputPorts = outputDocuments
            };
        }).ToArray();

        var connectionDocuments = plan.Connections.Select(connection => {
            RegisterId(editorIds, connection.Id, "connection");
            if (
                !nodes.Contains(connection.OutputNode)
                || !nodes.Contains(connection.InputNode)
                || connection.OutputPort is not OutputPort outputPort
                || connection.InputPort is not InputPort inputPort
                || !outputPorts.Contains(outputPort)
                || !inputPorts.Contains(inputPort)
                || !connection.OutputNode.OutputPorts.Contains(outputPort)
                || !connection.InputNode.InputPorts.Contains(inputPort)
            ) {
                throw new InvalidDataException("A connection contains a dangling endpoint.");
            }

            return new ConnectionDocument {
                Id = connection.Id,
                OutputNodeId = connection.OutputNode.Id,
                OutputPortId = outputPort.Id,
                InputNodeId = connection.InputNode.Id,
                InputPortId = inputPort.Id,
                Waypoints = connection.Waypoints.Select(position => {
                    RequireFinitePosition(position);
                    return new PositionDocument { X = position.X, Y = position.Y };
                }).ToArray()
            };
        }).ToArray();

        var groupedNodes = new HashSet<Node>(ReferenceEqualityComparer.Instance);

        var groupDocuments = plan.Groups.Select(group => {
            RegisterId(editorIds, group.Id, "group");
            RequireText(group.Name, "A group name is required.");

            if (!Enum.IsDefined(group.Color)) {
                throw new InvalidDataException($"Group '{group.Id}' has an invalid color.");
            }

            if (group.Nodes.Count == 0) {
                throw new InvalidDataException($"Group '{group.Id}' must contain at least one node.");
            }

            var nodeIds = group.Nodes.Select(node => {
                if (!nodes.Contains(node)) {
                    throw new InvalidDataException($"Group '{group.Id}' contains a dangling node reference.");
                }

                if (!groupedNodes.Add(node)) {
                    throw new InvalidDataException($"Node '{node.Id}' belongs to more than one group.");
                }

                return node.Id;
            }).ToArray();

            if (nodeIds.Distinct().Count() != nodeIds.Length) {
                throw new InvalidDataException($"Group '{group.Id}' contains a duplicate node reference.");
            }

            return new NodeGroupDocument {
                Id = group.Id,
                Name = group.Name,
                Color = group.Color,
                NodeIds = nodeIds
            };
        }).ToArray();

        return new PlanDocument {
            SchemaVersion = PlanDocument.CurrentSchemaVersion,
            Id = plan.Id,
            Name = plan.Name,
            Icon = plan.Icon,
            Settings = plan.Settings,
            Game = new GameReferenceDocument {
                GameId = plan.Game.GameId,
                VersionId = plan.Game.VersionId,
                VariantId = plan.Game.VariantId
            },
            Nodes = nodeDocuments,
            Connections = connectionDocuments,
            Groups = groupDocuments
        };
    }

    public static Plan FromDocument(PlanDocument document) {
        RequireSupportedVersion(document.SchemaVersion);

        if (document.Id == Guid.Empty) {
            throw new InvalidDataException("A plan identity is required.");
        }

        var planName = RequireText(document.Name, "A plan name is required.");
        document.Settings.Validate();

        var gameReference = new GameReference(
            RequireText(document.Game.GameId, "A game identity is required."),
            RequireText(document.Game.VersionId, "A game version identity is required."),
            RequireText(document.Game.VariantId, "A game variant identity is required.")
        );

        var editorIds = new HashSet<Guid>();
        var nodesById = new Dictionary<Guid, Node>();
        var nodes = new List<Node>();
        var inputPortsById = new Dictionary<Guid, (Node Node, InputPort Port)>();
        var outputPortsById = new Dictionary<Guid, (Node Node, OutputPort Port)>();

        foreach (var nodeDocument in document.Nodes) {
            RegisterId(editorIds, nodeDocument.Id, "node");
            var position = nodeDocument.Position;
            RequireFinitePosition(new Position(position.X, position.Y));
            RequireOrientation(nodeDocument.Orientation);

            var node = CreateNode(nodeDocument);
            node.Orientation = nodeDocument.Orientation;
            node.Mirrored = nodeDocument.Mirrored;
            node.InputPorts.AddRange(nodeDocument.InputPorts.Select(portDocument => {
                    RegisterId(editorIds, portDocument.Id, "port");

                    return new InputPort(portDocument.Id, "");
                }));
            node.OutputPorts.AddRange(nodeDocument.OutputPorts.Select(portDocument => {
                    RegisterId(editorIds, portDocument.Id, "port");

                    return new OutputPort(portDocument.Id, "");
                }));
            RequireBoundaryPorts(node);

            nodesById.Add(node.Id, node);
            nodes.Add(node);

            foreach (var inputPort in node.InputPorts.Cast<InputPort>()) {
                inputPortsById[inputPort.Id] = (node, inputPort);
            }

            foreach (var outputPort in node.OutputPorts.Cast<OutputPort>()) {
                outputPortsById[outputPort.Id] = (node, outputPort);
            }
        }

        var plan = new Plan(document.Id, planName, gameReference) { Settings = document.Settings };
        plan.ChangeIcon(document.Icon);
        plan.Nodes.AddRange(nodes);

        foreach (var connectionDocument in document.Connections) {
            RegisterId(editorIds, connectionDocument.Id, "connection");
            if (
                !outputPortsById.TryGetValue(connectionDocument.OutputPortId, out var output)
                || output.Node.Id != connectionDocument.OutputNodeId
                || !inputPortsById.TryGetValue(connectionDocument.InputPortId, out var input)
                || input.Node.Id != connectionDocument.InputNodeId
            ) {
                throw new InvalidDataException("A connection contains a dangling endpoint.");
            }

            var connection = new NodeConnection(connectionDocument.Id, output.Node, output.Port, input.Node, input.Port);
            foreach (var waypoint in connectionDocument.Waypoints) {
                var position = new Position(waypoint.X, waypoint.Y);
                RequireFinitePosition(position);
                connection.Waypoints.Add(position);
            }
            plan.Connections.Add(connection);
        }
        BoundaryConnections.Validate(plan.Connections);

        var groupedNodeIds = new HashSet<Guid>();

        foreach (var groupDocument in document.Groups) {
            RegisterId(editorIds, groupDocument.Id, "group");

            if (!Enum.IsDefined(groupDocument.Color)) {
                throw new InvalidDataException($"Group '{groupDocument.Id}' has an invalid color.");
            }

            if (groupDocument.NodeIds.Count == 0) {
                throw new InvalidDataException($"Group '{groupDocument.Id}' must contain at least one node.");
            }

            var members = groupDocument.NodeIds.Select(nodeId => {
                if (!nodesById.TryGetValue(nodeId, out var node)) {
                    throw new InvalidDataException($"Group '{groupDocument.Id}' contains a dangling node reference.");
                }

                if (!groupedNodeIds.Add(nodeId)) {
                    throw new InvalidDataException($"Node '{nodeId}' belongs to more than one group.");
                }

                return node;
            }).ToArray();

            plan.Groups.Add(new NodeGroup(
                groupDocument.Id,
                members,
                RequireText(groupDocument.Name, "A group name is required."),
                groupDocument.Color
            ));
        }

        return plan;
    }

    private static PortDocument ToDocument(NodePort port) {
        return new PortDocument {
            Id = port.Id
        };
    }

    private static void RegisterId(HashSet<Guid> ids, Guid id, string kind) {
        if (id == Guid.Empty) {
            throw new InvalidDataException($"A {kind} identity is required.");
        }

        if (!ids.Add(id)) {
            throw new InvalidDataException($"Editor identity '{id}' appears more than once.");
        }
    }

    private static void RequireSupportedVersion(int schemaVersion) {
        if (schemaVersion is < PlanDocument.MinimumSchemaVersion or > PlanDocument.CurrentSchemaVersion) {
            throw new NotSupportedException($"Plan schema version '{schemaVersion}' is not supported.");
        }
    }

    private static string RequireText(string value, string message) {
        return value.AsSpan().Trim().Length > 0
            ? value
            : throw new InvalidDataException(message);
    }

    private static void RequireOrientation(NodeOrientation orientation) {
        if (!Enum.IsDefined(orientation)) {
            throw new InvalidDataException("A node has an invalid orientation.");
        }
    }

    private static NodeDocument CreateNodeDocument(Node node) {
        RequireBoundaryPorts(node);
        var position = new PositionDocument { X = node.Position.X, Y = node.Position.Y };
        switch (node) {
            case RecipeNode recipe:
                RequireText(recipe.MachineId, "A machine identity is required.");
                RequireText(recipe.RecipeId, "A recipe identity is required.");
                RequireMachineCount(recipe.MachineCount);
                RequireClock(recipe.Clock);
                RequireModules(recipe.Modules);
                return new RecipeNodeDocument {
                    Id = node.Id, Position = position,
                    MachineId = recipe.MachineId, RecipeId = recipe.RecipeId, MachineCount = recipe.MachineCount,
                    Clock = recipe.Clock, Modules = new Dictionary<string, int>(recipe.Modules)
                };
            case SupplyNode supply:
                RequireRate(supply.MaximumRate);
                return new SupplyNodeDocument {
                    Id = node.Id, Position = position, ItemId = supply.ItemId, MaximumRate = supply.MaximumRate
                };
            case TargetNode target:
                RequireRate(target.Rate);
                return new TargetNodeDocument {
                    Id = node.Id, Position = position, ItemId = target.ItemId, Rate = target.Rate
                };
            default:
                throw new InvalidDataException("Unsupported node type.");
        }
    }

    private static Node CreateNode(NodeDocument document) {
        var position = new Position(document.Position.X, document.Position.Y);
        switch (document) {
            case RecipeNodeDocument recipe:
                RequireMachineCount(recipe.MachineCount);
                RequireClock(recipe.Clock);
                RequireModules(recipe.Modules);
                return new RecipeNode(recipe.Id,
                    RequireText(recipe.MachineId, "A machine identity is required."),
                    RequireText(recipe.RecipeId, "A recipe identity is required."), position) {
                    MachineCount = recipe.MachineCount,
                    Clock = recipe.Clock,
                    Modules = new Dictionary<string, int>(recipe.Modules)
                };
            case SupplyNodeDocument supply:
                RequireRate(supply.MaximumRate);
                return new SupplyNode(supply.Id, RequireText(supply.ItemId, "An item identity is required."), position) {
                    MaximumRate = supply.MaximumRate
                };
            case TargetNodeDocument target:
                RequireRate(target.Rate);
                return new TargetNode(target.Id, RequireText(target.ItemId, "An item identity is required."), target.Rate, position);
            default:
                throw new InvalidDataException("Unsupported node kind.");
        }
    }

    private static void RequireBoundaryPorts(Node node) {
        if (node is SupplyNode && (node.InputPorts.Count != 0 || node.OutputPorts.Count != 1)
            || node is TargetNode && (node.InputPorts.Count != 1 || node.OutputPorts.Count != 0)) {
            throw new InvalidDataException("A supply needs one output port and a target needs one input port.");
        }
    }

    private static void RequireRate(double? rate) {
        if (rate.HasValue && (!double.IsFinite(rate.Value) || rate.Value < 0)) {
            throw new InvalidDataException("A rate must be finite and nonnegative.");
        }
    }

    private static void RequireMachineCount(decimal machineCount) {
        if (machineCount <= 0) {
            throw new InvalidDataException("A machine count must be greater than zero.");
        }
    }

    private static void RequireClock(decimal clock) {
        if (clock <= 0) {
            throw new InvalidDataException("A clock must be greater than zero.");
        }
    }

    private static void RequireModules(IReadOnlyDictionary<string, int> modules) {
        foreach (var (moduleId, count) in modules) {
            RequireText(moduleId, "A module identity is required.");

            if (count <= 0) {
                throw new InvalidDataException("A module count must be greater than zero.");
            }
        }
    }

    private static void RequireFinitePosition(Position position) {
        if (!double.IsFinite(position.X) || !double.IsFinite(position.Y)) {
            throw new InvalidDataException("Node positions must contain finite values.");
        }
    }
}
