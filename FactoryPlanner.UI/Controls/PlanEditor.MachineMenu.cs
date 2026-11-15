using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Commands;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor {
    private void ShowMachineMenu(RecipeNode node) {
        if (_disposed || !_nodeViews.TryGetValue(node, out var view) || !_recipes.CanChangeMachine(node)) return;

        var choices = _recipes.Choices
            .Where(choice => choice.RecipeId == node.RecipeId)
            .OrderBy(choice => choice.MachineSpeed)
            .ToArray();
        var menu = new MachineMenu(choices, node.MachineId, $"Apply to all {_recipes.CategoryOf(node.MachineId).Name} nodes");
        var flyout = new Flyout { Content = menu, Placement = PlacementMode.BottomEdgeAlignedLeft };

        void UpdateApplyToAll() => menu.CanApplyToAll = MachineSwitchTargets(node).Count > 0;

        menu.MachineChosen += choice => {
            SetMachine([node], choice.MachineId);
            UpdateApplyToAll();
        };
        menu.ApplyToAllRequested += () => {
            SetMachine(MachineSwitchTargets(node), node.MachineId);
            flyout.Hide();
        };
        UpdateApplyToAll();
        flyout.ShowAt(view.MachineChip);
    }

    /// <summary>The other nodes in the node's machine category that can run its machine but do not yet.</summary>
    private List<RecipeNode> MachineSwitchTargets(RecipeNode source) => _nodeService.Nodes.OfType<RecipeNode>()
        .Where(other => other != source && other.MachineId != source.MachineId
            && _recipes.CanSwitchMachine(other.RecipeId, other.MachineId, source.MachineId))
        .ToList();

    /// <summary>Moves the nodes to the machine as one undo step.</summary>
    private void SetMachine(IReadOnlyList<RecipeNode> nodes, string machineId) {
        var changed = nodes.Where(node => node.MachineId != machineId).ToList();
        if (changed.Count == 0) return;

        using (History.BeginBatch()) {
            foreach (var node in changed) {
                NodeDefinitionCommand.Record(History, _nodeService, _nodeConnectionService, _recipes, node, () => {
                    node.MachineId = machineId;
                    _recipes.Resolve(node);
                });
            }
        }

        foreach (var node in changed) RefreshNodeView(node);
        MarkDirty();
    }
}
