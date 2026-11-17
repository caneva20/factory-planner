using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public enum WorkspaceSidebarActivity {
    Plans,
    Trash,
    WorkspaceSettings
}

public enum PlanSortMode {
    Manual,
    Name,
    UnsavedFirst
}

public sealed partial class WorkspaceSidebarViewModel : ViewModelBase {
    private const int PlanToolsThreshold = 8;

    private readonly Func<Task> _saveAll;
    private readonly Func<Task> _retargetFactory;
    private readonly Func<Task> _checkDefinition;
    private readonly Func<Task> _updateDefinition;

    public WorkspaceSidebarViewModel(
        Func<Task> renameFactory,
        Func<Task> renameSelectedPlan,
        Func<Task> saveAll,
        Func<Task> retargetFactory,
        Func<Task> checkDefinition,
        Func<Task> updateDefinition
    ) {
        FactorySettings = new WorkspaceMetadataSummaryViewModel("Rename Factory", renameFactory);
        PlanSettings = new WorkspaceMetadataSummaryViewModel("Rename Plan", renameSelectedPlan);
        _saveAll = saveAll;
        _retargetFactory = retargetFactory;
        _checkDefinition = checkDefinition;
        _updateDefinition = updateDefinition;
    }

    public WorkspaceMetadataSummaryViewModel FactorySettings { get; }
    public WorkspaceMetadataSummaryViewModel PlanSettings { get; }

    [ObservableProperty]
    public partial FactoryIconPackViewModel? IconPacks { get; set; }

    [ObservableProperty]
    public partial string FactorySubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoPlans))]
    [NotifyPropertyChangedFor(nameof(ShowPlanTools))]
    [NotifyPropertyChangedFor(nameof(VisiblePlans))]
    [NotifyPropertyChangedFor(nameof(HasNoMatches))]
    public partial IReadOnlyList<PlanSidebarItemViewModel> Plans { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoTrash))]
    [NotifyPropertyChangedFor(nameof(HasTrash))]
    public partial IReadOnlyList<TrashSidebarItemViewModel> Trash { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoSelectedPlan))]
    public partial bool HasSelectedPlan { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisiblePlans))]
    [NotifyPropertyChangedFor(nameof(HasNoMatches))]
    public partial string FilterText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisiblePlans))]
    public partial int SortIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnsaved))]
    [NotifyPropertyChangedFor(nameof(UnsavedText))]
    [NotifyPropertyChangedFor(nameof(ReopenAutomationName))]
    public partial int UnsavedCount { get; set; }

    public bool HasNoPlans => Plans.Count == 0;
    public bool HasNoTrash => Trash.Count == 0;
    public bool HasTrash => Trash.Count > 0;
    public bool HasNoSelectedPlan => !HasSelectedPlan;
    public bool HasUnsaved => UnsavedCount > 0;
    public string UnsavedText => $"{UnsavedCount} unsaved";
    public bool ShowPlanTools => Plans.Count >= PlanToolsThreshold;
    public bool HasNoMatches => ShowPlanTools && FilterText.Trim().Length > 0 && VisiblePlans.Count == 0;

    public IReadOnlyList<PlanSidebarItemViewModel> VisiblePlans {
        get {
            var term = FilterText.Trim();
            IEnumerable<PlanSidebarItemViewModel> plans = Plans;

            if (term.Length > 0) {
                plans = plans.Where(plan => plan.IsAvailable
                    && plan.DisplayName.Contains(term, StringComparison.CurrentCultureIgnoreCase));
            }

            return (PlanSortMode)SortIndex switch {
                PlanSortMode.Name => plans.OrderBy(plan => plan.IsUnavailable)
                    .ThenBy(plan => plan.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToArray(),
                PlanSortMode.UnsavedFirst => plans.OrderBy(plan => !plan.HasStateLabel).ToArray(),
                _ => plans.ToArray()
            };
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RevisionText))]
    public partial int CurrentRevision { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RevisionText))]
    public partial int? LatestRevision { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUpdateAvailable))]
    [NotifyPropertyChangedFor(nameof(IsDefinitionOffline))]
    [NotifyPropertyChangedFor(nameof(DefinitionStatusText))]
    [NotifyPropertyChangedFor(nameof(DefinitionActionText))]
    [NotifyPropertyChangedFor(nameof(RevisionText))]
    [NotifyPropertyChangedFor(nameof(ReopenAutomationName))]
    [NotifyCanExecuteChangedFor(nameof(RunDefinitionActionCommand))]
    public partial DefinitionCheckState DefinitionState { get; set; }

    public bool IsUpdateAvailable => DefinitionState == DefinitionCheckState.Available;
    public bool IsDefinitionOffline => DefinitionState == DefinitionCheckState.Offline;
    public string RevisionText => IsUpdateAvailable && LatestRevision is { } latest
        ? $"{CurrentRevision} → {latest}"
        : CurrentRevision.ToString();
    public string DefinitionStatusText => DefinitionState switch {
        DefinitionCheckState.Checking => "Checking",
        DefinitionCheckState.Current => "Latest",
        DefinitionCheckState.Offline => "Offline",
        _ => string.Empty
    };
    public string DefinitionActionText => DefinitionState switch {
        DefinitionCheckState.Available => "Update…",
        DefinitionCheckState.Offline => "Retry",
        _ => "Check"
    };

    public void SetDefinition(int currentRevision, DefinitionCheck check) {
        CurrentRevision = currentRevision;
        LatestRevision = check.LatestRevision;
        DefinitionState = check.State;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlansActive))]
    [NotifyPropertyChangedFor(nameof(IsTrashActive))]
    [NotifyPropertyChangedFor(nameof(IsWorkspaceSettingsActive))]
    [NotifyPropertyChangedFor(nameof(PanelTitle))]
    public partial WorkspaceSidebarActivity ActiveActivity { get; set; } = WorkspaceSidebarActivity.Plans;

    [ObservableProperty]
    public partial bool IsActivityPanelVisible { get; set; } = true;

    public bool IsPlansActive => ActiveActivity == WorkspaceSidebarActivity.Plans;
    public bool IsTrashActive => ActiveActivity == WorkspaceSidebarActivity.Trash;
    public bool IsWorkspaceSettingsActive => ActiveActivity == WorkspaceSidebarActivity.WorkspaceSettings;
    public string PanelTitle => ActiveActivity switch {
        WorkspaceSidebarActivity.Plans => "Plans",
        WorkspaceSidebarActivity.Trash => "Trash",
        _ => "Workspace settings"
    };

    public string ReopenAutomationName {
        get {
            var notes = new List<string>();

            if (HasUnsaved) {
                notes.Add(UnsavedText);
            }

            if (IsUpdateAvailable) {
                notes.Add("definition update available");
            }

            return notes.Count == 0 ? PanelTitle : $"{PanelTitle}, {string.Join(", ", notes)}";
        }
    }

    public void Reset() {
        ActiveActivity = WorkspaceSidebarActivity.Plans;
        IsActivityPanelVisible = true;
        FilterText = string.Empty;
        SortIndex = (int)PlanSortMode.Manual;
        DefinitionState = DefinitionCheckState.Unchecked;
        LatestRevision = null;
    }

    partial void OnActiveActivityChanged(WorkspaceSidebarActivity value) => OnPropertyChanged(nameof(ReopenAutomationName));

    [RelayCommand]
    private void ShowPlans() => ShowActivity(WorkspaceSidebarActivity.Plans);

    [RelayCommand]
    private void ShowTrash() => ShowActivity(WorkspaceSidebarActivity.Trash);

    [RelayCommand]
    private void ShowWorkspaceSettings() => ShowActivity(WorkspaceSidebarActivity.WorkspaceSettings);

    [RelayCommand]
    private void TogglePanel() => IsActivityPanelVisible = !IsActivityPanelVisible;

    [RelayCommand]
    private Task SaveAll() => _saveAll();

    [RelayCommand]
    private Task RetargetFactory() => _retargetFactory();

    [RelayCommand(CanExecute = nameof(CanRunDefinitionAction))]
    private Task RunDefinitionAction() => IsUpdateAvailable ? _updateDefinition() : _checkDefinition();

    private bool CanRunDefinitionAction() => DefinitionState != DefinitionCheckState.Checking;

    private void ShowActivity(WorkspaceSidebarActivity activity) {
        if (ActiveActivity == activity) {
            IsActivityPanelVisible = !IsActivityPanelVisible;

            return;
        }

        ActiveActivity = activity;
        IsActivityPanelVisible = true;
    }
}
