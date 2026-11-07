using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public enum WorkspaceSidebarActivity {
    Plans,
    Trash,
    FactorySettings,
    PlanSettings
}

public sealed partial class WorkspaceSidebarViewModel : ViewModelBase {
    public WorkspaceSidebarViewModel(Func<Task> renameFactory, Func<Task> renameSelectedPlan) {
        FactorySettings = new WorkspaceMetadataSummaryViewModel("Rename Factory", renameFactory);
        PlanSettings = new WorkspaceMetadataSummaryViewModel("Rename Plan", renameSelectedPlan);
    }

    public WorkspaceMetadataSummaryViewModel FactorySettings { get; }
    public WorkspaceMetadataSummaryViewModel PlanSettings { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoPlans))]
    public partial IReadOnlyList<PlanSidebarItemViewModel> Plans { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoTrash))]
    public partial IReadOnlyList<TrashSidebarItemViewModel> Trash { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoSelectedPlan))]
    public partial bool HasSelectedPlan { get; set; }

    public bool HasNoPlans => Plans.Count == 0;
    public bool HasNoTrash => Trash.Count == 0;
    public bool HasNoSelectedPlan => !HasSelectedPlan;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlansActive))]
    [NotifyPropertyChangedFor(nameof(IsTrashActive))]
    [NotifyPropertyChangedFor(nameof(IsFactorySettingsActive))]
    [NotifyPropertyChangedFor(nameof(IsPlanSettingsActive))]
    public partial WorkspaceSidebarActivity ActiveActivity { get; set; } = WorkspaceSidebarActivity.Plans;

    [ObservableProperty]
    public partial bool IsActivityPanelVisible { get; set; } = true;

    public bool IsPlansActive => ActiveActivity == WorkspaceSidebarActivity.Plans;
    public bool IsTrashActive => ActiveActivity == WorkspaceSidebarActivity.Trash;
    public bool IsFactorySettingsActive => ActiveActivity == WorkspaceSidebarActivity.FactorySettings;
    public bool IsPlanSettingsActive => ActiveActivity == WorkspaceSidebarActivity.PlanSettings;

    public void Reset() {
        ActiveActivity = WorkspaceSidebarActivity.Plans;
        IsActivityPanelVisible = true;
    }

    [RelayCommand]
    private void ShowPlans() => ShowActivity(WorkspaceSidebarActivity.Plans);

    [RelayCommand]
    private void ShowTrash() => ShowActivity(WorkspaceSidebarActivity.Trash);

    [RelayCommand]
    private void ShowFactorySettings() => ShowActivity(WorkspaceSidebarActivity.FactorySettings);

    [RelayCommand]
    private void ShowPlanSettings() => ShowActivity(WorkspaceSidebarActivity.PlanSettings);

    private void ShowActivity(WorkspaceSidebarActivity activity) {
        if (ActiveActivity == activity) {
            IsActivityPanelVisible = !IsActivityPanelVisible;

            return;
        }

        ActiveActivity = activity;
        IsActivityPanelVisible = true;
    }
}
