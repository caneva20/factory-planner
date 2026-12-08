using FactoryPlanner.Abstractions;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Commands;

/// <summary>Swaps what a node is: its recipe or item, rate and ports, plus the connections that the
/// swap dropped. Ports a swap keeps retain their identity, so undo puts the same port instances back.</summary>
public sealed class NodeDefinitionCommand : IUndoableCommand {
    private readonly NodeService _nodes;
    private readonly NodeConnectionService _connections;
    private readonly RecipeCatalog _recipes;
    private readonly Node _node;
    private readonly Definition _before;
    private readonly Definition _after;
    private readonly IReadOnlyList<(NodeConnection Connection, int Index)> _dropped;

    public PlanChangeKind Change => PlanChangeKind.Content;

    private NodeDefinitionCommand(
        NodeService nodes,
        NodeConnectionService connections,
        RecipeCatalog recipes,
        Node node,
        Definition before,
        Definition after,
        IReadOnlyList<(NodeConnection, int)> dropped
    ) {
        _nodes = nodes;
        _connections = connections;
        _recipes = recipes;
        _node = node;
        _before = before;
        _after = after;
        _dropped = dropped;
    }

    /// <summary>Runs an edit that changes the node and removes the connections it invalidates, then
    /// records it as one undo step.</summary>
    public static void Record(
        UndoHistory history,
        NodeService nodes,
        NodeConnectionService connections,
        RecipeCatalog recipes,
        Node node,
        Action edit
    ) {
        var before = Definition.Capture(node);
        var connectionsBefore = connections.Connections.ToList();

        edit();

        var remaining = connections.Connections.ToHashSet();
        var dropped = connectionsBefore
            .Select((connection, index) => (connection, index))
            .Where(entry => !remaining.Contains(entry.connection))
            .ToList();

        history.Record(new NodeDefinitionCommand(nodes, connections, recipes, node, before, Definition.Capture(node), dropped));
    }

    public void Execute() {
        foreach (var (connection, _) in _dropped) {
            _connections.RemoveConnection(connection);
        }

        Apply(_after);
    }

    public void Undo() {
        Apply(_before);

        foreach (var (connection, index) in _dropped) {
            if (!_connections.AddConnection(connection, index)) {
                throw new InvalidOperationException("A removed connection could not be restored.");
            }
        }
    }

    private void Apply(Definition definition) {
        definition.Restore(_node);
        _recipes.Resolve(_node);
        _nodes.NotifyChanged(_node);
    }

    private sealed record PortLabel(NodePort Port, string Name, string? IconId, string? ItemId);

    private sealed class Definition(
        Action restoreIdentity,
        IReadOnlyList<IInputPort> inputs,
        IReadOnlyList<IOutputPort> outputs,
        IReadOnlyList<PortLabel> labels
    ) {
        public static Definition Capture(Node node) {
            Action restoreIdentity = node switch {
                RecipeNode recipe => RestoreRecipe(recipe),
                SupplyNode supply => RestoreSupply(supply),
                TargetNode target => RestoreTarget(target),
                _ => throw new NotSupportedException($"Unsupported node type '{node.GetType().Name}'.")
            };

            return new Definition(
                restoreIdentity,
                [.. node.InputPorts],
                [.. node.OutputPorts],
                [
                    .. node.InputPorts.Cast<IPort>()
                        .Concat(node.OutputPorts)
                        .OfType<NodePort>()
                        .Select(port => new PortLabel(port, port.Name, port.IconId, port.ItemId))
                ]
            );
        }

        private static Action RestoreRecipe(RecipeNode recipe) {
            var (machineId, recipeId, clock) = (recipe.MachineId, recipe.RecipeId, recipe.Clock);
            var modules = new Dictionary<string, int>(recipe.Modules);

            return () => {
                recipe.MachineId = machineId;
                recipe.RecipeId = recipeId;
                recipe.Clock = clock;
                recipe.Modules = new Dictionary<string, int>(modules);
            };
        }

        private static Action RestoreSupply(SupplyNode supply) {
            var (itemId, rate) = (supply.ItemId, supply.MaximumRate);

            return () => {
                supply.ChangeItem(itemId);
                supply.MaximumRate = rate;
            };
        }

        private static Action RestoreTarget(TargetNode target) {
            var (itemId, rate) = (target.ItemId, target.Rate);

            return () => {
                target.ChangeItem(itemId);
                target.Rate = rate;
            };
        }

        public void Restore(Node node) {
            restoreIdentity();

            node.InputPorts.Clear();
            node.InputPorts.AddRange(inputs);
            node.OutputPorts.Clear();
            node.OutputPorts.AddRange(outputs);

            foreach (var label in labels) {
                label.Port.Name = label.Name;
                label.Port.IconId = label.IconId;
                label.Port.ItemId = label.ItemId;
            }
        }
    }
}
