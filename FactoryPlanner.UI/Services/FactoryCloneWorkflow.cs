using Avalonia.Controls;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using System;
using System.Collections.Generic;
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
            await TransferInteraction.ShowError(_owner, "Unable to Save Factory As", exception.Message);

            return;
        }

        await CompleteClone(workspace, destinationPath, "Factory Copied", "The copy is ready. Open it now?");
    }

    public async Task RetargetFactory() {
        var workspace = _workspaceApplication.ActiveWorkspace;

        if (workspace == null) {
            return;
        }

        string destinationPath;
        ConfirmationFact gameFact;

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
            gameFact = new ConfirmationFact(
                "Game",
                $"{DescribeContext(workspace.GameMetadata)} → {DescribeContext(target.Metadata)}"
            );
            workspace.RetargetFactory(
                destinationPath,
                await _workspaceApplication.DownloadDefinitionAsync(target)
            );
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await TransferInteraction.ShowError(_owner, "Unable to Retarget Factory", exception.Message);

            return;
        }

        await CompleteClone(
            workspace,
            destinationPath,
            "Factory Retargeted",
            "The retargeted copy is ready. Open it now?",
            gameFact
        );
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

    private static string DescribeContext(SupportedGameMetadata metadata) {
        return $"{metadata.VersionName} / {metadata.VariantName}";
    }

    private async Task CompleteClone(
        WorkspaceSession workspace,
        string destinationPath,
        string title,
        string message,
        ConfirmationFact? gameFact = null
    ) {
        var factoryName = workspace.Workspace.Name;
        _settingsService.RecordRecentFactory(destinationPath, factoryName);

        var facts = new List<ConfirmationFact> {
            new("Name", factoryName),
            new("Location", destinationPath)
        };

        if (gameFact != null) {
            facts.Add(gameFact);
        }

        facts.Add(new ConfirmationFact("Plans", workspace.PlanEntries.Count.ToString()));

        var switchFactory = await TransferInteraction.Confirm(
            _owner,
            title,
            message,
            "Switch Factory",
            "Stay Here",
            new ConfirmationDetail {
                Facts = facts,
                Note = "You stay in the current factory if you choose Stay Here."
            }
        );

        if (!switchFactory) {
            return;
        }

        try {
            var opened = await _workspaceApplication.SwitchFactoryAsync(destinationPath, UnsavedChangesChoice.Discard);

            if (opened != null) {
                _showWorkspace(opened);
            }
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await TransferInteraction.ShowInformation(
                _owner,
                "Unable to Switch Factory",
                "The new factory was created but could not be opened.",
                InformationKind.Error,
                ConfirmationDetail.Reason(exception.Message)
            );
        }
    }
}
