using Avalonia.Controls;
using FactoryPlanner.Definitions;
using FactoryPlanner.Sessions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Services;

internal sealed class DefinitionUpdateWorkflow(WorkspaceApplication workspaceApplication, Control owner) {
    public IWorkspaceTransferInteraction Interaction { get; set; } = new WorkspaceTransferInteraction();

    public async Task<DefinitionCheck> Check() {
        var workspace = workspaceApplication.ActiveWorkspace;

        if (workspace == null) {
            return new DefinitionCheck(DefinitionCheckState.Unchecked);
        }

        try {
            var update = await workspaceApplication.CheckDefinitionUpdateAsync(workspace);

            return update == null
                ? new DefinitionCheck(DefinitionCheckState.Current)
                : new DefinitionCheck(DefinitionCheckState.Available, update.Target.Source.Revision);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            return new DefinitionCheck(DefinitionCheckState.Offline);
        }
    }

    public async Task Run() {
        var workspace = workspaceApplication.ActiveWorkspace;

        if (workspace == null) {
            return;
        }

        try {
            var update = await workspaceApplication.CheckDefinitionUpdateAsync(workspace);

            if (update == null) {
                await Interaction.ShowInformation(
                    owner,
                    "Game Definition Up to Date",
                    "This factory has the latest definition.",
                    detail: new ConfirmationDetail {
                        Facts = [
                            new ConfirmationFact("Revision", workspace.Definition.Revision.ToString()),
                            new ConfirmationFact("Source", workspace.Definition.RepositoryId)
                        ]
                    }
                );

                return;
            }

            var confirmed = await Interaction.Confirm(
                owner,
                "Update Game Definition",
                $"Update to revision {update.Target.Source.Revision}?",
                "Update",
                detail: Describe(update)
            );

            if (!confirmed) {
                return;
            }

            workspace.ApplyDefinitionUpdate(update);
            await Interaction.ShowInformation(
                owner,
                "Game Definition Updated",
                "Definition updated.",
                detail: new ConfirmationDetail {
                    Facts = [new ConfirmationFact("Revision", $"{update.CurrentRevision} → {update.Target.Source.Revision}")]
                }
            );
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await Interaction.ShowError(owner, "Unable to Update Game Definition", exception.Message);
        }
    }

    private static ConfirmationDetail Describe(DefinitionUpdate update) {
        var changes = update.Changes;
        var removesPlanContent = changes.Machines.Removed > 0 || changes.Recipes.Removed > 0 || changes.Modules.Removed > 0;

        var facts = new List<ConfirmationFact> {
            new("Revision", $"{update.CurrentRevision} → {update.Target.Source.Revision}"),
            CountFact("Items", changes.Items),
            CountFact("Machines", changes.Machines),
            CountFact("Recipes", changes.Recipes)
        };
        if (!changes.Modules.IsEmpty) facts.Add(CountFact("Modules", changes.Modules));
        if (changes.EffectLimitsChanged) facts.Add(new ConfirmationFact("Effect limits", "Changed"));

        return new ConfirmationDetail {
            Facts = facts,
            Note = (changes.IsEmpty, removesPlanContent) switch {
                (true, _) => "Only metadata or icons changed.",
                (_, true) => "Check your plans after updating. Plans that use removed machines, recipes, or modules need attention.",
                _ => "The factory's definition and icons are replaced."
            },
            IsCaution = removesPlanContent
        };
    }

    private static ConfirmationFact CountFact(string label, ChangeCount count) {
        if (count.IsEmpty) {
            return new ConfirmationFact(label, "No changes", IsMuted: true);
        }

        var value = string.Join(" · ", new[] {
            count.Added > 0 ? $"{count.Added} added" : null,
            count.Changed > 0 ? $"{count.Changed} changed" : null
        }.OfType<string>());

        return new ConfirmationFact(label, value, count.Removed > 0 ? $"{count.Removed} removed" : "");
    }
}
