using Avalonia.Controls;
using Avalonia.Interactivity;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Controls;

public sealed record PlanSidebarItem {
    public required Guid PlanId { get; init; }
    public required string DisplayName { get; init; }
    public required bool IsAvailable { get; init; }
    public required bool IsUnavailable { get; init; }
    public required bool IsSelected { get; init; }
    public required bool IsSaved { get; init; }
    public required bool IsDirty { get; init; }
    public required bool IsDraft { get; init; }
    public required bool IsMismatch { get; init; }
    public string? Reason { get; init; }
}

public sealed record TrashSidebarItem {
    public required Guid PlanId { get; init; }
    public required string DisplayName { get; init; }
    public required bool CanRestore { get; init; }
    public required bool IsUnavailable { get; init; }
    public string? Reason { get; init; }
}

public partial class WorkspaceSidebar : UserControl {
    private enum Activity {
        Plans,
        Trash,
        FactorySettings,
        PlanSettings
    }

    private WorkspaceSession? _workspace;
    private Activity _activity = Activity.Plans;

    public event Action? WorkspaceChanged;

    public WorkspaceSidebar() {
        InitializeComponent();
    }

    public void LoadWorkspace(WorkspaceSession workspace) {
        _workspace = workspace;
        _activity = Activity.Plans;
        ActivityPanel.IsVisible = true;
        ShowActivity(Activity.Plans, false);
        Refresh();
    }

    public void UnloadWorkspace() {
        _workspace = null;
        PlansList.ItemsSource = null;
        TrashList.ItemsSource = null;
    }

    public void Refresh() {
        if (_workspace == null) {
            return;
        }

        var plans = _workspace.PlanEntries.Select(CreatePlanItem).ToArray();
        var trash = _workspace.TrashedPlans.Select(CreateTrashItem).ToArray();
        PlansList.ItemsSource = plans;
        TrashList.ItemsSource = trash;
        EmptyPlansText.IsVisible = plans.Length == 0;
        EmptyTrashText.IsVisible = trash.Length == 0;

        var factoryMetadata = GameCatalog.Default.Find(_workspace.Workspace.Game)
                              ?? throw new InvalidOperationException("The active factory game is not supported.");

        FactorySettingsNameText.Text = _workspace.Workspace.Name;
        FactorySettingsGameText.Text = factoryMetadata.GameName;
        FactorySettingsVersionText.Text = factoryMetadata.VersionName;
        FactorySettingsVariantText.Text = factoryMetadata.VariantName;

        var selectedPlan = _workspace.SelectedPlan;
        EmptyPlanSettingsText.IsVisible = selectedPlan == null;
        SelectedPlanSettings.IsVisible = selectedPlan != null;

        if (selectedPlan == null) {
            return;
        }

        var planMetadata = GameCatalog.Default.Find(selectedPlan.Plan.Game);
        PlanSettingsNameText.Text = selectedPlan.Plan.Name;
        PlanSettingsGameText.Text = planMetadata?.GameName ?? selectedPlan.Plan.Game.GameId;
        PlanSettingsVersionText.Text = planMetadata?.VersionName ?? selectedPlan.Plan.Game.VersionId;
        PlanSettingsVariantText.Text = planMetadata?.VariantName ?? selectedPlan.Plan.Game.VariantId;
        PlanMismatchNotice.IsVisible = Workspace.IsPlanMismatched(selectedPlan.Plan);
    }

    private PlanSidebarItem CreatePlanItem(WorkspacePlanEntry entry) {
        var isSelected = entry.PlanId == Workspace.SelectedPlanId;

        if (entry is AvailablePlanEntry available) {
            var state = available.Session.State;

            return new PlanSidebarItem {
                PlanId = entry.PlanId,
                DisplayName = available.Session.Plan.Name,
                IsAvailable = true,
                IsUnavailable = false,
                IsSelected = isSelected,
                IsSaved = state == PlanSessionState.Saved,
                IsDirty = state == PlanSessionState.Dirty,
                IsDraft = state == PlanSessionState.Draft,
                IsMismatch = Workspace.IsPlanMismatched(entry.PlanId)
            };
        }

        var unavailable = (UnavailablePlanEntry)entry;

        return new PlanSidebarItem {
            PlanId = entry.PlanId,
            DisplayName = $"Unavailable {ShortId(entry.PlanId)}",
            IsAvailable = false,
            IsUnavailable = true,
            IsSelected = isSelected,
            IsSaved = false,
            IsDirty = false,
            IsDraft = false,
            IsMismatch = false,
            Reason = unavailable.Reason
        };
    }

    private static TrashSidebarItem CreateTrashItem(PlanLoadResult result) {
        return result switch {
            LoadedPlanResult loaded => new TrashSidebarItem {
                PlanId = result.PlanId,
                DisplayName = loaded.Plan.Name,
                CanRestore = true,
                IsUnavailable = false
            },
            UnavailablePlanResult unavailable => new TrashSidebarItem {
                PlanId = result.PlanId,
                DisplayName = $"Unavailable {ShortId(result.PlanId)}",
                CanRestore = false,
                IsUnavailable = true,
                Reason = unavailable.Reason
            },
            _ => throw new InvalidOperationException("Unknown trash result.")
        };
    }

    private void OnPlansActivityClick(object? sender, RoutedEventArgs e) {
        ShowActivity(Activity.Plans);
    }

    private void OnTrashActivityClick(object? sender, RoutedEventArgs e) {
        ShowActivity(Activity.Trash);
    }

    private void OnFactorySettingsActivityClick(object? sender, RoutedEventArgs e) {
        ShowActivity(Activity.FactorySettings);
    }

    private void OnPlanSettingsActivityClick(object? sender, RoutedEventArgs e) {
        ShowActivity(Activity.PlanSettings);
    }

    private void ShowActivity(Activity activity, bool toggle = true) {
        if (toggle && _activity == activity) {
            ActivityPanel.IsVisible = !ActivityPanel.IsVisible;
            return;
        }

        _activity = activity;
        ActivityPanel.IsVisible = true;
        PlansPanel.IsVisible = activity == Activity.Plans;
        TrashPanel.IsVisible = activity == Activity.Trash;
        FactorySettingsPanel.IsVisible = activity == Activity.FactorySettings;
        PlanSettingsPanel.IsVisible = activity == Activity.PlanSettings;

        SetActive(PlansActivityButton, activity == Activity.Plans);
        SetActive(TrashActivityButton, activity == Activity.Trash);
        SetActive(FactorySettingsActivityButton, activity == Activity.FactorySettings);
        SetActive(PlanSettingsActivityButton, activity == Activity.PlanSettings);
    }

    private async void OnCreatePlanClick(object? sender, RoutedEventArgs e) {
        await CreatePlan();
    }

    public async Task CreatePlan() {
        var dialog = new TextInputDialog("New Plan", "Plan name", "Create");
        var name = await dialog.ShowDialog<string?>(GetOwner());

        if (name == null) {
            return;
        }

        Workspace.CreateDraft(name);
        RefreshAndNotify();
    }

    private async void OnSelectPlanClick(object? sender, RoutedEventArgs e) {
        if ((sender as Control)?.DataContext is not PlanSidebarItem item || !item.IsAvailable) {
            return;
        }

        await RunOperation("Unable to Select Plan", () => Workspace.SelectPlan(item.PlanId));
    }

    private async void OnRenamePlanClick(object? sender, RoutedEventArgs e) {
        if ((sender as Control)?.DataContext is not PlanSidebarItem item) {
            return;
        }

        await RenamePlan(item.PlanId, item.DisplayName);
    }

    private async void OnRenameSelectedPlanClick(object? sender, RoutedEventArgs e) {
        if (Workspace.SelectedPlan is not { } selectedPlan) {
            return;
        }

        await RenamePlan(selectedPlan.Plan.Id, selectedPlan.Plan.Name);
    }

    private async Task RenamePlan(Guid planId, string currentName) {
        var dialog = new TextInputDialog("Rename Plan", "Plan name", "Rename", currentName);
        var name = await dialog.ShowDialog<string?>(GetOwner());

        if (name != null && name != currentName) {
            await RunOperation("Unable to Rename Plan", () => Workspace.RenamePlan(planId, name));
        }
    }

    private async void OnTrashPlanClick(object? sender, RoutedEventArgs e) {
        if ((sender as Control)?.DataContext is not PlanSidebarItem item) {
            return;
        }

        var plan = Workspace.PlanEntries
            .OfType<AvailablePlanEntry>()
            .Single(entry => entry.PlanId == item.PlanId)
            .Session;

        UnsavedChangesChoice? choice = null;

        if (plan.State is PlanSessionState.Dirty or PlanSessionState.Draft) {
            var isDraft = plan.IsDraft;
            var dialog = new UnsavedChangesDialog(
                isDraft ? "Discard Draft?" : "Save Plan Before Trashing?",
                isDraft
                    ? $"Save '{plan.Plan.Name}' before moving it to Trash?"
                    : $"Save changes to '{plan.Plan.Name}' before moving it to Trash?",
                isDraft
                    ? "Discard removes this unsaved draft instead of adding it to Trash."
                    : "Discard restores the saved content before moving the plan to Trash.",
                isDraft ? "Save Draft" : "Save",
                isDraft ? "Discard Draft" : "Discard",
                !isDraft
            );

            choice = await dialog.ShowDialog<UnsavedChangesChoice?>(GetOwner());

            if (choice == null || choice == UnsavedChangesChoice.Cancel) {
                Refresh();
                return;
            }
        } else {
            var dialog = new ConfirmationDialog(
                "Move Plan to Trash?",
                $"Move '{plan.Plan.Name}' to Trash?",
                "Move to Trash"
            );

            if (!await dialog.ShowDialog<bool>(GetOwner())) {
                Refresh();
                return;
            }
        }

        await RunOperation("Unable to Move Plan to Trash", () => Workspace.TrashPlan(item.PlanId, choice));
    }

    private async void OnRetryPlanClick(object? sender, RoutedEventArgs e) {
        if ((sender as Control)?.DataContext is not PlanSidebarItem item) {
            return;
        }

        await RunOperation("Unable to Retry Plan", () => Workspace.RetryUnavailablePlan(item.PlanId));
    }

    private async void OnRemoveReferenceClick(object? sender, RoutedEventArgs e) {
        if ((sender as Control)?.DataContext is not PlanSidebarItem item) {
            return;
        }

        var dialog = new ConfirmationDialog(
            "Remove Plan Reference?",
            "Remove this unavailable plan from the factory manifest? The plan file will not be deleted.",
            "Remove Reference"
        );

        if (!await dialog.ShowDialog<bool>(GetOwner())) {
            return;
        }

        await RunOperation("Unable to Remove Plan Reference", () => Workspace.RemoveUnavailableReference(item.PlanId));
    }

    private async void OnRestorePlanClick(object? sender, RoutedEventArgs e) {
        if ((sender as Control)?.DataContext is not TrashSidebarItem item || !item.CanRestore) {
            return;
        }

        await RunOperation("Unable to Restore Plan", () => Workspace.RestoreTrashedPlan(item.PlanId));
    }

    private async void OnRenameFactoryClick(object? sender, RoutedEventArgs e) {
        var currentName = Workspace.Workspace.Name;
        var dialog = new TextInputDialog("Rename Factory", "Factory name", "Rename", currentName);
        var name = await dialog.ShowDialog<string?>(GetOwner());

        if (name != null && name != currentName) {
            await RunOperation("Unable to Rename Factory", () => Workspace.RenameFactory(name));
        }
    }

    private async Task RunOperation(string errorTitle, Action operation) {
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

    private static void SetActive(Button button, bool active) {
        if (active) {
            if (!button.Classes.Contains("active")) {
                button.Classes.Add("active");
            }
        } else {
            button.Classes.Remove("active");
        }
    }

    private Window GetOwner() {
        return TopLevel.GetTopLevel(this) as Window
               ?? throw new InvalidOperationException("Workspace sidebar has no owner window.");
    }

    private WorkspaceSession Workspace => _workspace
        ?? throw new InvalidOperationException("Workspace sidebar has not been loaded.");
}
