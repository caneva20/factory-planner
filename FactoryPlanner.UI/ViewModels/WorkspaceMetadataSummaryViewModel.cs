using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public sealed partial class WorkspaceMetadataSummaryViewModel : ViewModelBase {
    private readonly Func<Task> _rename;

    [ObservableProperty]
    public partial string DisplayName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string GameName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string VersionName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string VariantName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowMismatch { get; set; }

    public string RenameLabel { get; }

    public WorkspaceMetadataSummaryViewModel(string renameLabel, Func<Task> rename) {
        RenameLabel = renameLabel;
        _rename = rename;
    }

    [RelayCommand]
    private Task Rename() => _rename();
}
