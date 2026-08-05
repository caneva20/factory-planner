using CommunityToolkit.Mvvm.Input;
using System;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public sealed partial class TrashSidebarItemViewModel : ViewModelBase {
    private readonly Func<Task>? _restore;

    public TrashSidebarItemViewModel(string displayName, Func<Task> restore) {
        DisplayName = displayName;
        _restore = restore;
    }

    public TrashSidebarItemViewModel(string displayName, string unavailableReason) {
        DisplayName = displayName;
        UnavailableReason = unavailableReason;
    }

    public string DisplayName { get; }
    public string? UnavailableReason { get; }
    public string RestoreAutomationName => $"Restore {DisplayName}";
    public bool CanRestore => _restore is not null;
    public bool IsUnavailable => !CanRestore;

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private Task Restore() {
        return _restore is not null
            ? _restore()
            : throw new InvalidOperationException("The plan cannot be restored in this state.");
    }
}
