using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FactoryPlanner.UI.ViewModels;

public enum WorkspaceSidebarActivity {
    Plans,
    Trash,
    FactorySettings,
    PlanSettings
}

public sealed partial class WorkspaceSidebarViewModel : ViewModelBase {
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
