using CommunityToolkit.Mvvm.ComponentModel;

namespace FactoryPlanner.UI.ViewModels;

public sealed partial class WorkspaceViewModel : ViewModelBase {
    [ObservableProperty]
    public partial bool IsPlanEmpty { get; set; } = true;

    [ObservableProperty]
    public partial bool IsLoadingPlan { get; set; }

    [ObservableProperty]
    public partial bool IsMismatch { get; set; }

    [ObservableProperty]
    public partial string MismatchMessage { get; set; } = string.Empty;
}
