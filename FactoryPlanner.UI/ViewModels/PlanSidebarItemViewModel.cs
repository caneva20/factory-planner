using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.Sessions;
using System;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public sealed partial class PlanSidebarItemViewModel : ViewModelBase {
    private readonly Func<Task>? _select;
    private readonly Func<Task>? _rename;
    private readonly Func<Task>? _trash;
    private readonly Func<Task>? _export;
    private readonly Func<Task>? _retry;
    private readonly Func<Task>? _removeReference;

    public PlanSidebarItemViewModel(
        string displayName,
        bool isSelected,
        PlanSessionState state,
        bool isMismatch,
        Func<Task> select,
        Func<Task> rename,
        Func<Task> trash,
        Func<Task> export
    ) {
        DisplayName = displayName;
        IsSelected = isSelected;
        State = state;
        IsMismatch = isMismatch;
        _select = select;
        _rename = rename;
        _trash = trash;
        _export = export;
    }

    public PlanSidebarItemViewModel(
        string displayName,
        string unavailableReason,
        Func<Task> retry,
        Func<Task> removeReference
    ) {
        DisplayName = displayName;
        UnavailableReason = unavailableReason;
        _retry = retry;
        _removeReference = removeReference;
    }

    public string DisplayName { get; }
    public bool IsSelected { get; }
    public PlanSessionState? State { get; }
    public bool IsMismatch { get; }
    public string? UnavailableReason { get; }
    public bool IsAvailable => State.HasValue;
    public bool IsUnavailable => !IsAvailable;

    private bool CanUseAvailablePlan() => IsAvailable;
    private bool CanUseUnavailablePlan() => IsUnavailable;

    [RelayCommand(CanExecute = nameof(CanUseAvailablePlan))]
    private Task Select() => Run(_select);

    [RelayCommand(CanExecute = nameof(CanUseAvailablePlan))]
    private Task Rename() => Run(_rename);

    [RelayCommand(CanExecute = nameof(CanUseAvailablePlan))]
    private Task Trash() => Run(_trash);

    [RelayCommand(CanExecute = nameof(CanUseAvailablePlan))]
    private Task Export() => Run(_export);

    [RelayCommand(CanExecute = nameof(CanUseUnavailablePlan))]
    private Task Retry() => Run(_retry);

    [RelayCommand(CanExecute = nameof(CanUseUnavailablePlan))]
    private Task RemoveReference() => Run(_removeReference);

    private static Task Run(Func<Task>? operation) => operation is not null
        ? operation()
        : throw new InvalidOperationException("The plan action is not available in this state.");
}
