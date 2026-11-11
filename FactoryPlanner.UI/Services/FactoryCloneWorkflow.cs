using Avalonia.Controls;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Services;

internal sealed class FactoryCloneWorkflow {
    private readonly WorkspaceApplication _workspaceApplication;
    private readonly SettingsService _settingsService;
    private readonly Control _owner;
    private readonly Action<WorkspaceSession> _showWorkspace;

    public FactoryCloneWorkflow(
        WorkspaceApplication workspaceApplication,
        SettingsService settingsService,
        Control owner,
        Action<WorkspaceSession> showWorkspace
    ) {
        _workspaceApplication = workspaceApplication;
        _settingsService = settingsService;
        _owner = owner;
        _showWorkspace = showWorkspace;
    }

    public IWorkspaceTransferInteraction TransferInteraction { get; set; } = new WorkspaceTransferInteraction();

    public async Task SaveFactoryAs() {
        var workspace = _workspaceApplication.ActiveWorkspace;

        if (workspace == null) {
            return;
        }

        string destinationPath;

        try {
            var selectedDestination = await TransferInteraction.SelectFactoryDestination(_owner, "Save Factory As");

            if (selectedDestination == null || !await SavePlansBeforeClone(workspace, "copying")) {
                return;
            }

            destinationPath = selectedDestination;
            workspace.SaveFactoryAs(destinationPath);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await TransferInteraction.ShowInformation(_owner, "Unable to Save Factory As", exception.Message);

            return;
        }

        await CompleteClone(destinationPath, workspace.Workspace.Name, "Factory Copied");
    }

    public async Task RetargetFactory() {
        var workspace = _workspaceApplication.ActiveWorkspace;

        if (workspace == null) {
            return;
        }

        string destinationPath;

        try {
            var target = await SelectRetargetOffering(workspace);

            if (target == null) {
                return;
            }

            var selectedDestination = await TransferInteraction.SelectFactoryDestination(_owner, "Retarget Factory");

            if (selectedDestination == null || !await SavePlansBeforeClone(workspace, "retargeting")) {
                return;
            }

            destinationPath = selectedDestination;
            workspace.RetargetFactory(
                destinationPath,
                await _workspaceApplication.DownloadDefinitionAsync(target)
            );
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await TransferInteraction.ShowInformation(_owner, "Unable to Retarget Factory", exception.Message);

            return;
        }

        await CompleteClone(destinationPath, workspace.Workspace.Name, "Factory Retargeted");
    }

    private async Task<GameOffering?> SelectRetargetOffering(WorkspaceSession workspace) {
        var current = workspace.GameMetadata;
        var choices = (await _workspaceApplication.ListGamesAsync()).Offerings
            .Where(offering => offering.Game.GameId == current.Game.GameId && offering.Game != current.Game)
            .OrderByDescending(offering => offering.RepositoryId == workspace.Definition.RepositoryId)
            .DistinctBy(offering => offering.Game)
            .ToArray();

        if (choices.Length == 0) {
            throw new InvalidOperationException("No other supported version or variant is available for this game.");
        }

        var selected = await TransferInteraction.SelectRetargetGame(
            _owner,
            current,
            choices.Select(offering => offering.Metadata).ToArray()
        );

        return choices.FirstOrDefault(offering => offering.Game == selected);
    }

    private async Task<bool> SavePlansBeforeClone(WorkspaceSession workspace, string operation) {
        if (!workspace.HasUnsavedChanges) {
            return true;
        }

        var save = await TransferInteraction.Confirm(
            _owner,
            "Save Plans First?",
            $"Save every active plan before {operation} the factory?",
            "Save All"
        );

        if (!save) {
            return false;
        }

        workspace.SaveAll();

        return true;
    }

    private async Task CompleteClone(string destinationPath, string factoryName, string title) {
        _settingsService.RecordRecentFactory(destinationPath, factoryName);
        var switchFactory = await TransferInteraction.Confirm(
            _owner,
            title,
            $"The new factory was created at:\n{destinationPath}\n\nOpen it now?",
            "Switch Factory",
            "Stay Here"
        );

        if (!switchFactory) {
            return;
        }

        try {
            var workspace = await _workspaceApplication.SwitchFactoryAsync(destinationPath, UnsavedChangesChoice.Discard);

            if (workspace != null) {
                _showWorkspace(workspace);
            }
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await TransferInteraction.ShowInformation(
                _owner,
                "Unable to Switch Factory",
                $"The new factory was created, but could not be opened: {exception.Message}"
            );
        }
    }
}
