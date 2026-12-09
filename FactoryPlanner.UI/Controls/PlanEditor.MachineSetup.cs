using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Commands;
using FactoryPlanner.UI.Views;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor {
    /// <summary>The editor in the open machine setup flyout, which lives in a popup outside the editor's tree.</summary>
    internal MachineSetupEditor? OpenMachineSetupEditor { get; private set; }

    private void UpdateMachineSetup(Node node, NodeView view) {
        view.SetMachineSetup(node is RecipeNode recipe && _recipes.SetupOptions(recipe) is { } options
            ? MachineEffectText.Describe(options.EffectsOf(recipe.Modules), options.Clock is null ? null : recipe.Clock).ToList()
            : null);
    }

    private void ShowMachineSetup(RecipeNode node) {
        if (_disposed || !_nodeViews.TryGetValue(node, out var view) || _recipes.SetupOptions(node) is not { } options) return;

        var committed = (node.Clock, Modules: new Dictionary<string, int>(node.Modules));
        var editor = new MachineSetupEditor(options, node.Clock, node.Modules, $"Apply to all {options.CategoryName} nodes");
        var flyout = new Flyout { Content = editor, Placement = PlacementMode.RightEdgeAlignedTop };

        // The node follows each edit so the plan recalculates while the flyout is open. The edits become one undo step when it closes.
        void CommitEdit() {
            var (clock, modules) = (node.Clock, node.Modules);
            if (MachineSetupResolver.SameSetup(clock, modules, committed.Clock, committed.Modules)) return;

            (node.Clock, node.Modules) = (committed.Clock, new Dictionary<string, int>(committed.Modules));
            SetSetup([(node, clock, modules)]);
            committed = (clock, new Dictionary<string, int>(modules));
        }

        editor.SetupChanged += (clock, modules) => {
            (node.Clock, node.Modules) = (clock, new Dictionary<string, int>(modules));
            UpdateMachineSetup(node, view);
            MarkDirty();
            editor.CanApplyToAll = SetupTargets(node).Count > 0;
        };
        editor.ApplyToAllRequested += () => {
            CommitEdit();
            SetSetup(SetupTargets(node));
            flyout.Hide();
        };
        flyout.Closed += (_, _) => {
            CommitEdit();
            OpenMachineSetupEditor = null;
        };
        OpenMachineSetupEditor = editor;
        editor.CanApplyToAll = SetupTargets(node).Count > 0;
        flyout.ShowAt(view.SetupAnchor);
    }

    /// <summary>The other nodes in the node's machine category that do not yet have its setup, with the setup their machine accepts.</summary>
    private List<(RecipeNode Node, decimal Clock, Dictionary<string, int> Modules)> SetupTargets(RecipeNode source) {
        var targets = new List<(RecipeNode, decimal, Dictionary<string, int>)>();
        foreach (var other in _nodeService.Nodes.OfType<RecipeNode>()) {
            if (other == source || !_recipes.SameCategory(source, other)) continue;
            if (_recipes.ConformSetup(other, source.Clock, source.Modules) is not { } setup) continue;
            if (!MachineSetupResolver.SameSetup(setup.Clock, setup.Modules, other.Clock, other.Modules)) targets.Add((other, setup.Clock, setup.Modules));
        }
        return targets;
    }

    /// <summary>Gives the nodes their setups as one undo step.</summary>
    private void SetSetup(IReadOnlyList<(RecipeNode Node, decimal Clock, Dictionary<string, int> Modules)> setups) {
        if (setups.Count == 0) return;

        using (History.BeginBatch()) {
            foreach (var (node, clock, modules) in setups) {
                NodeDefinitionCommand.Record(History, _nodeService, _nodeConnectionService, _recipes, node,
                    () => (node.Clock, node.Modules) = (clock, new Dictionary<string, int>(modules)));
            }
        }

        foreach (var (node, _, _) in setups) RefreshNodeView(node);
        MarkDirty();
    }
}
