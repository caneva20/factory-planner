using Avalonia.Controls;
using FactoryPlanner.Definitions;
using FactoryPlanner.Sessions;
using System;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Services;

internal sealed class DefinitionUpdateWorkflow(WorkspaceApplication workspaceApplication, Control owner) {
    public IWorkspaceTransferInteraction Interaction { get; set; } = new WorkspaceTransferInteraction();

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
                    $"This factory already uses revision {workspace.Definition.Revision} from {workspace.Definition.RepositoryId}."
                );

                return;
            }

            var confirmed = await Interaction.Confirm(owner, "Update Game Definition", Describe(update), "Update");

            if (!confirmed) {
                return;
            }

            workspace.ApplyDefinitionUpdate(update);
            await Interaction.ShowInformation(
                owner,
                "Game Definition Updated",
                $"The factory now uses revision {update.Target.Source.Revision}."
            );
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await Interaction.ShowInformation(owner, "Unable to Update Game Definition", exception.Message);
        }
    }

    private static string Describe(DefinitionUpdate update) {
        var changes = update.Changes;
        var summary = changes.IsEmpty
            ? "Only metadata or icons changed."
            : $"Items: {changes.Items}\nMachines: {changes.Machines}\nRecipes: {changes.Recipes}";

        return $"Update from revision {update.CurrentRevision} to {update.Target.Source.Revision}?\n\n{summary}\n\n"
               + "The factory's definition and icons are replaced. Plans that use removed machines or recipes need attention.";
    }
}
