using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using System;

namespace FactoryPlanner.UI.Commands;

/// <summary>Changes one value on a node and notifies listeners so the node's view refreshes.</summary>
public sealed class SetNodeValueCommand<TNode, TValue>(
    NodeService nodes,
    TNode node,
    TValue before,
    TValue after,
    Action<TNode, TValue> set,
    PlanChangeKind change
) : IUndoableCommand where TNode : Node {
    public PlanChangeKind Change => change;

    public void Execute() => Apply(after);

    public void Undo() => Apply(before);

    private void Apply(TValue value) {
        set(node, value);
        nodes.NotifyChanged(node);
    }
}

/// <summary>Builds the value commands for the node properties the canvas edits.</summary>
public static class NodeValueCommands {
    public static IUndoableCommand Move(NodeService nodes, Node node, Position before, Position after) {
        return new SetNodeValueCommand<Node, Position>(
            nodes, node, before, after, (target, value) => target.Position = value, PlanChangeKind.Layout);
    }

    public static IUndoableCommand Rotate(NodeService nodes, Node node, NodeOrientation before, NodeOrientation after) {
        return new SetNodeValueCommand<Node, NodeOrientation>(
            nodes, node, before, after, (target, value) => target.Orientation = value, PlanChangeKind.Layout);
    }

    public static IUndoableCommand Mirror(NodeService nodes, Node node, bool before, bool after) {
        return new SetNodeValueCommand<Node, bool>(
            nodes, node, before, after, (target, value) => target.Mirrored = value, PlanChangeKind.Layout);
    }

    public static IUndoableCommand SetMachineCount(NodeService nodes, RecipeNode node, decimal before, decimal after) {
        return new SetNodeValueCommand<RecipeNode, decimal>(
            nodes, node, before, after, (target, value) => target.MachineCount = value, PlanChangeKind.Content);
    }
}
