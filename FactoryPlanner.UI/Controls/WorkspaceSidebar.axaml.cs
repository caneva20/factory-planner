using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using FactoryPlanner.Calculation;
using FactoryPlanner.Diagnostics;
using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Controls;

public partial class WorkspaceSidebar : UserControl {
    private WorkspaceSession? _workspace;
    private readonly WorkspaceSidebarViewModel _viewModel;

    public event Action? WorkspaceChanged;
    internal event Action? SettingsPresentationChanged;
    public event Action? RetargetFactoryRequested;
    public event Action? CheckDefinitionRequested;
    public event Action? UpdateDefinitionRequested;

    public bool IsExpanded => _viewModel.IsActivityPanelVisible;

    internal bool IsSettingsCalculationErrorVisible => _viewModel.IsActivityPanelVisible
        && _viewModel.IsWorkspaceSettingsActive && SettingsCalculationError.IsVisible;

    internal void SetCalculationFeedback(PlanCalculationFeedback? feedback) {
        var diagnostics = feedback?.Diagnostics.Where(diagnostic => diagnostic.Code == PlanDiagnosticCodes.InvalidSettings).ToArray() ?? [];
        SettingsCalculationError.Text = string.Join(Environment.NewLine, diagnostics.Select(diagnostic => diagnostic.Message));
        SettingsCalculationError.IsVisible = diagnostics.Length > 0;
    }

    internal void ShowPlanSettings() {
        _viewModel.ActiveActivity = WorkspaceSidebarActivity.WorkspaceSettings;
        _viewModel.IsActivityPanelVisible = true;
    }

    public IWorkspaceTransferInteraction TransferInteraction { get; set; }

    public WorkspaceSidebar() {
        TransferInteraction = new WorkspaceTransferInteraction();
        _viewModel = new WorkspaceSidebarViewModel(
            RenameFactory,
            RenameSelectedPlan,
            () => RunOperation("Unable to Save Factory", () => Workspace.SaveAll()),
            () => Raise(RetargetFactoryRequested),
            () => Raise(CheckDefinitionRequested),
            () => Raise(UpdateDefinitionRequested)
        );
        InitializeComponent();
        DataContext = _viewModel;
        _viewModel.PropertyChanging += (_, args) => {
            if (args.PropertyName == nameof(WorkspaceSidebarViewModel.IsActivityPanelVisible)
                && IsKeyboardFocusWithin) {
                Dispatcher.UIThread.Post(() => {
                    if (IsExpanded) {
                        CollapseSidebarButton.Focus();
                    } else {
                        ReopenSidebarButton.Focus();
                    }
                }, DispatcherPriority.Loaded);
            }
        };
        _viewModel.PropertyChanged += (_, args) => {
            if (args.PropertyName is nameof(WorkspaceSidebarViewModel.ActiveActivity)
                or nameof(WorkspaceSidebarViewModel.IsActivityPanelVisible)) {
                SettingsPresentationChanged?.Invoke();
            }
        };
    }

    public void SetDefinitionCheck(DefinitionCheck check) {
        _viewModel.SetDefinition(Workspace.Definition.Revision, check);
    }

    public void SetIconPacks(FactoryIconPackViewModel? iconPacks) => _viewModel.IconPacks = iconPacks;

    private static Task Raise(Action? handler) {
        handler?.Invoke();

        return Task.CompletedTask;
    }

    public void LoadWorkspace(WorkspaceSession workspace) {
        _workspace = workspace;
        _viewModel.Reset();
        Refresh();
    }

    public void UnloadWorkspace() {
        _workspace = null;
        _viewModel.Plans = [];
        _viewModel.Trash = [];
    }

    public void Refresh() {
        if (_workspace == null) {
            return;
        }

        _viewModel.Plans = _workspace.PlanEntries.Select(CreatePlanItem).ToArray();
        _viewModel.Trash = _workspace.TrashedPlans.Select(CreateTrashItem).ToArray();

        var factoryMetadata = _workspace.GameMetadata;
        var factorySettings = _viewModel.FactorySettings;

        factorySettings.DisplayName = _workspace.Workspace.Name;
        factorySettings.GameName = factoryMetadata.GameName;
        factorySettings.VersionName = factoryMetadata.VersionName;
        factorySettings.VariantName = factoryMetadata.VariantName;
        _viewModel.FactorySubtitle = $"{factoryMetadata.GameName} · {factoryMetadata.VersionName} · {factoryMetadata.VariantName}";
        _viewModel.UnsavedCount = _workspace.UnsavedPlans.Count();
        _viewModel.CurrentRevision = _workspace.Definition.Revision;

        var selectedPlan = _workspace.SelectedPlan;
        _viewModel.HasSelectedPlan = selectedPlan != null;

        if (selectedPlan == null) {
            return;
        }

        var planMetadata = selectedPlan.Plan.Game == factoryMetadata.Game ? factoryMetadata : null;
        var planSettings = _viewModel.PlanSettings;
        planSettings.DisplayName = selectedPlan.Plan.Name;
        planSettings.GameName = planMetadata?.GameName ?? selectedPlan.Plan.Game.GameId;
        planSettings.VersionName = planMetadata?.VersionName ?? selectedPlan.Plan.Game.VersionId;
        planSettings.VariantName = planMetadata?.VariantName ?? selectedPlan.Plan.Game.VariantId;
        planSettings.ShowMismatch = Workspace.IsPlanMismatched(selectedPlan.Plan);
    }

    private PlanSidebarItemViewModel CreatePlanItem(WorkspacePlanEntry entry) {
        var isSelected = entry.PlanId == Workspace.SelectedPlanId;

        if (entry is AvailablePlanEntry available) {
            var state = available.Session.State;
            var displayName = available.Session.Plan.Name;

            return new PlanSidebarItemViewModel(
                displayName,
                isSelected,
                state,
                Workspace.IsPlanMismatched(entry.PlanId),
                PlanPreview.From(available.Session.Plan),
                () => SelectPlan(entry.PlanId),
                () => RenamePlan(entry.PlanId, displayName),
                () => TrashPlan(entry.PlanId),
                () => ExportPlan(entry.PlanId),
                () => EditPlanSettings(entry.PlanId),
                () => ChangePlanIcon(available.Session.Plan),
                PlanIconPickerViewModel.ResolvePresentationIcon(Workspace.Recipes, Workspace.Workspace.Game.GameId, available.Session.Plan.Icon)
            );
        }

        var unavailable = (UnavailablePlanEntry)entry;

        return new PlanSidebarItemViewModel(
            $"Unavailable {ShortId(entry.PlanId)}",
            unavailable.Reason,
            () => RetryPlan(entry.PlanId),
            () => RemovePlanReference(entry.PlanId)
        );
    }

    private TrashSidebarItemViewModel CreateTrashItem(PlanLoadResult result) {
        return result switch {
            LoadedPlanResult loaded => new TrashSidebarItemViewModel(
                loaded.Plan.Name,
                () => RestorePlan(result.PlanId)
            ),
            UnavailablePlanResult unavailable => new TrashSidebarItemViewModel(
                $"Unavailable {ShortId(result.PlanId)}",
                unavailable.Reason
            ),
            _ => throw new InvalidOperationException("Unknown trash result.")
        };
    }

    private async void OnCreatePlanClick(object? sender, RoutedEventArgs e) {
        await CreatePlan();
    }

    public async Task CreatePlan() {
        var result = await DialogService.Show<PlanSettingsEdit?>(this,
            new PlanSettingsDialog(new PlanSettingsEditorViewModel(true)));

        if (result == null) {
            return;
        }

        Workspace.CreateDraft(result.Name, result.Settings);
        RefreshAndNotify();
    }

    private async Task EditPlanSettings(Guid planId) {
        var session = Workspace.PlanEntries.OfType<AvailablePlanEntry>()
            .Single(entry => entry.PlanId == planId).Session;
        var result = await DialogService.Show<PlanSettingsEdit?>(this,
            new PlanSettingsDialog(new PlanSettingsEditorViewModel(false, session.Plan.Settings, Workspace.Recipes)));
        if (result != null) {
            await RunOperation("Unable to Update Plan Settings", () => Workspace.UpdatePlanSettings(planId, result.Settings));
        }
    }

    private async Task ChangePlanIcon(Plan plan) {
        var result = await DialogService.Show<PlanIcon?>(this,
            new PlanIconPickerDialog(new PlanIconPickerViewModel(Workspace.Recipes, Workspace.Workspace.Game.GameId, plan.Icon)));
        if (result != null) {
            await RunOperation("Unable to Change Plan Icon", () => Workspace.ChangePlanIcon(plan.Id, result));
        }
    }

    private async void OnEditSelectedPlanSettingsClick(object? sender, RoutedEventArgs e) {
        if (Workspace.SelectedPlan is { } selected) {
            await EditPlanSettings(selected.Plan.Id);
        }
    }

    public async Task ImportPlan() {
        try {
            var sourcePath = await TransferInteraction.SelectPlanToImport(this);

            if (sourcePath == null) {
                return;
            }

            var preview = Workspace.InspectPlanImport(sourcePath);
            var allowMismatch = !preview.IsMismatched || await ConfirmMismatch(
                $"'{preview.Name}'",
                preview.GameDisplay
            );

            if (!allowMismatch) {
                return;
            }

            Workspace.ImportPlan(sourcePath, allowMismatch);
            RefreshAndNotify();
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            Refresh();
            await TransferInteraction.ShowError(this, "Unable to Import Plan", exception.Message);
        }
    }

    public async Task ImportFromFactory() {
        try {
            var sourcePath = await TransferInteraction.SelectSourceFactory(this);

            if (sourcePath == null) {
                return;
            }

            var preview = Workspace.InspectFactoryImport(sourcePath);
            var selectedPlanIds = await TransferInteraction.SelectSourcePlans(this, preview);

            if (selectedPlanIds == null) {
                return;
            }

            var selectedIds = selectedPlanIds.ToHashSet();
            var mismatches = preview.Plans
                .Where(plan => selectedIds.Contains(plan.SourcePlanId) && plan.IsMismatched)
                .ToArray();

            var allowMismatches = mismatches.Length == 0 || await ConfirmMismatch(
                mismatches.Length == 1 ? $"'{mismatches[0].Name}'" : $"{mismatches.Length} selected plans",
                string.Join(", ", mismatches.Select(plan => plan.GameDisplay).Distinct())
            );

            if (!allowMismatches) {
                return;
            }

            Workspace.ImportPlansFromFactory(sourcePath, selectedPlanIds, allowMismatches);
            RefreshAndNotify();
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            Refresh();
            await TransferInteraction.ShowError(this, "Unable to Import Plans", exception.Message);
        }
    }

    private Task SelectPlan(Guid planId) =>
        RunOperation("Unable to Select Plan", () => Workspace.SelectPlan(planId));

    private async Task RenameSelectedPlan() {
        if (Workspace.SelectedPlan is not { } selectedPlan) {
            return;
        }

        await RenamePlan(selectedPlan.Plan.Id, selectedPlan.Plan.Name);
    }

    private async Task RenamePlan(Guid planId, string currentName) {
        var name = await DialogService.Prompt(this, "Rename Plan", "Plan name", "Rename", currentName);

        if (name != null && name != currentName) {
            await RunOperation("Unable to Rename Plan", () => Workspace.RenamePlan(planId, name));
        }
    }

    private async Task TrashPlan(Guid planId) {
        var plan = Workspace.PlanEntries
            .OfType<AvailablePlanEntry>()
            .Single(entry => entry.PlanId == planId)
            .Session;

        UnsavedChangesChoice? choice = null;

        if (plan.State is PlanSessionState.Dirty or PlanSessionState.Draft) {
            var isDraft = plan.IsDraft;

            var dialog = new UnsavedChangesDialog(
                isDraft
                    ? $"Save '{plan.Plan.Name}' before moving it to Trash?"
                    : $"Save changes to '{plan.Plan.Name}' before moving it to Trash?",
                [],
                isDraft ? "Save Draft" : "Save",
                isDraft ? "Discard Draft" : "Discard",
                isDraft
                    ? "Discard removes this unsaved draft instead of adding it to Trash."
                    : "Discard restores the saved content before moving the plan to Trash."
            );

            choice = await DialogService.Show<UnsavedChangesChoice?>(this, dialog);

            if (choice == null || choice == UnsavedChangesChoice.Cancel) {
                Refresh();

                return;
            }
        } else {
            var confirmed = await DialogService.Confirm(
                this,
                "Move Plan to Trash?",
                $"Move '{plan.Plan.Name}' to Trash?",
                "Move to Trash",
                detail: new ConfirmationDetail { Note = "You can restore it from Trash." }
            );

            if (!confirmed) {
                Refresh();

                return;
            }
        }

        await RunOperation("Unable to Move Plan to Trash", () => Workspace.TrashPlan(planId, choice));
    }

    private Task RetryPlan(Guid planId) =>
        RunOperation("Unable to Retry Plan", () => Workspace.RetryUnavailablePlan(planId));

    private async Task RemovePlanReference(Guid planId) {
        var confirmed = await DialogService.Confirm(
            this,
            "Remove Plan Reference?",
            "Remove this unavailable plan from the factory?",
            "Remove Reference",
            detail: new ConfirmationDetail { Note = "The plan file is not deleted." }
        );

        if (!confirmed) {
            return;
        }

        await RunOperation("Unable to Remove Plan Reference", () => Workspace.RemoveUnavailableReference(planId));
    }

    private Task RestorePlan(Guid planId) {
        return RunOperation("Unable to Restore Plan", () => Workspace.RestoreTrashedPlan(planId));
    }

    private async Task ExportPlan(Guid planId) {
        var plan = Workspace.PlanEntries
            .OfType<AvailablePlanEntry>()
            .Single(entry => entry.PlanId == planId)
            .Session;

        try {
            var destinationPath = await TransferInteraction.SelectPlanExportDestination(
                this,
                $"{plan.Plan.Name}.json"
            );

            if (destinationPath == null) {
                return;
            }

            if (plan.State != PlanSessionState.Saved) {
                var save = await TransferInteraction.Confirm(
                    this,
                    "Save Plan Before Export?",
                    $"Save '{plan.Plan.Name}' before exporting it?",
                    "Save and Export"
                );

                if (!save) {
                    return;
                }

                Workspace.SavePlan(planId);
            }

            Workspace.ExportPlan(planId, destinationPath);
            RefreshAndNotify();
            await TransferInteraction.ShowInformation(
                this,
                "Plan Exported",
                $"'{plan.Plan.Name}' was exported.",
                detail: new ConfirmationDetail { Facts = [new ConfirmationFact("Location", destinationPath)] }
            );
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            RefreshAndNotify();
            await TransferInteraction.ShowInformation(
                this,
                "Unable to Export Plan",
                $"'{plan.Plan.Name}' could not be exported.",
                InformationKind.Error,
                ConfirmationDetail.Reason(exception.Message)
            );
        }
    }

    private async Task RenameFactory() {
        var currentName = Workspace.Workspace.Name;
        var name = await DialogService.Prompt(this, "Rename Factory", "Factory name", "Rename", currentName);

        if (name != null && name != currentName) {
            await RunOperation("Unable to Rename Factory", () => Workspace.RenameFactory(name));
        }
    }

    private async Task RunOperation(string errorTitle, Action operation) {
        using var operationPhase = LoadPerf.Begin("Sidebar.RunOperation", errorTitle);
        try {
            operation();
            RefreshAndNotify();
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            Refresh();
            await WorkspaceOperationErrors.Show(this, errorTitle, exception.Message);
        }
    }

    private void RefreshAndNotify() {
        Refresh();
        WorkspaceChanged?.Invoke();
    }

    private static string ShortId(Guid id) => id.ToString("N")[..8];

    private Task<bool> ConfirmMismatch(string subject, string sourceContext) {
        return TransferInteraction.Confirm(
            this,
            "Import Mismatched Plan?",
            $"Import {subject} anyway?",
            "Import",
            detail: new ConfirmationDetail {
                Note = $"The source uses {sourceContext}. The factory uses {Workspace.Workspace.Game.ToDisplayString()}.\n"
                       + "The imported plan keeps its source context."
            }
        );
    }

    private WorkspaceSession Workspace => _workspace ?? throw new InvalidOperationException("Workspace sidebar has not been loaded.");
}
