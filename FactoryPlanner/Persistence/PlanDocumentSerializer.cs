using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Serialization;

namespace FactoryPlanner.Persistence;

public static class PlanDocumentSerializer {
    public static string Serialize(Plan plan) {
        return JsonSerialization.Serialize(ToDocument(plan));
    }

    public static Plan Deserialize(string json) {
        return FromDocument(JsonSerialization.Deserialize<PlanDocument>(json));
    }

    public static PlanDocument ToDocument(Plan plan) {
        var editorIds = new HashSet<Guid>();
        var nodes = new HashSet<Node>(ReferenceEqualityComparer.Instance);
        var inputPorts = new HashSet<InputPort>(ReferenceEqualityComparer.Instance);
        var outputPorts = new HashSet<OutputPort>(ReferenceEqualityComparer.Instance);

        var nodeDocuments = plan.Nodes.Select(node => {
            RegisterId(editorIds, node.Id, "node");
            RequireText(node.Label, "A node label is required.");
            RequireFinitePosition(node.Position);
            RequireMachineSettings(node.MachineCount, node.Orientation);

            if (!nodes.Add(node)) {
                throw new InvalidDataException($"Node '{node.Id}' appears more than once.");
            }

            var inputDocuments = node.InputPorts.Select(port => {
                if (port is not InputPort inputPort) {
                    throw new InvalidDataException("Only persisted input port types can be saved.");
                }

                RegisterId(editorIds, inputPort.Id, "port");
                RequireText(inputPort.Name, "An input port name is required.");
                inputPorts.Add(inputPort);

                return ToDocument(inputPort);
            }).ToArray();

            var outputDocuments = node.OutputPorts.Select(port => {
                if (port is not OutputPort outputPort) {
                    throw new InvalidDataException("Only persisted output port types can be saved.");
                }

                RegisterId(editorIds, outputPort.Id, "port");
                RequireText(outputPort.Name, "An output port name is required.");
                outputPorts.Add(outputPort);

                return ToDocument(outputPort);
            }).ToArray();

            return new NodeDocument {
                Id = node.Id,
                Label = node.Label,
                IconId = node.IconId,
                Detail = node.Detail,
                Position = new PositionDocument {
                    X = node.Position.X,
                    Y = node.Position.Y
                },
                Machine = node.Machine is { } machine
                    ? new MachineDocument {
                        Id = RequireText(machine.Id, "A machine identity is required."),
                        Name = RequireText(machine.Name, "A machine name is required."),
                        IconId = machine.IconId
                    }
                    : null,
                MachineCount = node.MachineCount,
                Orientation = node.Orientation,
                InputPorts = inputDocuments,
                OutputPorts = outputDocuments
            };
        }).ToArray();

        var connectionDocuments = plan.Connections.Select(connection => {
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
                OutputNodeId = connection.OutputNode.Id,
                OutputPortId = outputPort.Id,
                InputNodeId = connection.InputNode.Id,
                InputPortId = inputPort.Id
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
        if (document.SchemaVersion != PlanDocument.CurrentSchemaVersion) {
            throw new NotSupportedException($"Plan schema version '{document.SchemaVersion}' is not supported.");
        }

        if (document.Id == Guid.Empty) {
            throw new InvalidDataException("A plan identity is required.");
        }

        var planName = RequireText(document.Name, "A plan name is required.");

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
            RequireMachineSettings(nodeDocument.MachineCount, nodeDocument.Orientation);

            var node = new Node(
                nodeDocument.Id,
                RequireText(nodeDocument.Label, "A node label is required."),
                new Position(position.X, position.Y)
            ) {
                IconId = nodeDocument.IconId,
                Detail = nodeDocument.Detail,
                Machine = nodeDocument.Machine is { } machine
                    ? new NodeMachine(
                        RequireText(machine.Id, "A machine identity is required."),
                        RequireText(machine.Name, "A machine name is required.")
                    ) { IconId = machine.IconId }
                    : null,
                MachineCount = nodeDocument.MachineCount,
                Orientation = nodeDocument.Orientation,
                InputPorts = nodeDocument.InputPorts.Select(portDocument => {
                    RegisterId(editorIds, portDocument.Id, "port");

                    var port = new InputPort(
                        portDocument.Id,
                        RequireText(portDocument.Name, "An input port name is required.")
                    ) {
                        IconId = portDocument.IconId,
                        ValueLabel = portDocument.ValueLabel
                    };

                    return port;
                }).Cast<IInputPort>().ToList(),
                OutputPorts = nodeDocument.OutputPorts.Select(portDocument => {
                    RegisterId(editorIds, portDocument.Id, "port");

                    var port = new OutputPort(
                        portDocument.Id,
                        RequireText(portDocument.Name, "An output port name is required.")
                    ) {
                        IconId = portDocument.IconId,
                        ValueLabel = portDocument.ValueLabel
                    };

                    return port;
                }).Cast<IOutputPort>().ToList()
            };

            nodesById.Add(node.Id, node);
            nodes.Add(node);

            foreach (var inputPort in node.InputPorts.Cast<InputPort>()) {
                inputPortsById[inputPort.Id] = (node, inputPort);
            }

            foreach (var outputPort in node.OutputPorts.Cast<OutputPort>()) {
                outputPortsById[outputPort.Id] = (node, outputPort);
            }
        }

        var plan = new Plan(document.Id, planName, gameReference);
        plan.Nodes.AddRange(nodes);

        foreach (var connectionDocument in document.Connections) {
            if (
                !outputPortsById.TryGetValue(connectionDocument.OutputPortId, out var output)
                || output.Node.Id != connectionDocument.OutputNodeId
                || !inputPortsById.TryGetValue(connectionDocument.InputPortId, out var input)
                || input.Node.Id != connectionDocument.InputNodeId
            ) {
                throw new InvalidDataException("A connection contains a dangling endpoint.");
            }

            plan.Connections.Add(new NodeConnection(output.Node, output.Port, input.Node, input.Port));
        }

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
            Id = port.Id,
            Name = port.Name,
            IconId = port.IconId,
            ValueLabel = port.ValueLabel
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

    private static string RequireText(string value, string message) {
        return value.AsSpan().Trim().Length > 0
            ? value
            : throw new InvalidDataException(message);
    }

    private static void RequireMachineSettings(decimal machineCount, NodeOrientation orientation) {
        if (machineCount <= 0) {
            throw new InvalidDataException("A machine count must be greater than zero.");
        }

        if (!Enum.IsDefined(orientation)) {
            throw new InvalidDataException("A node has an invalid orientation.");
        }
    }

    private static void RequireFinitePosition(Position position) {
        if (!double.IsFinite(position.X) || !double.IsFinite(position.Y)) {
            throw new InvalidDataException("Node positions must contain finite values.");
        }
    }
}
