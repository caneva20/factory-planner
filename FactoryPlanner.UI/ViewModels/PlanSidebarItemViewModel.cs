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
    private readonly Func<Task>? _settings;
    private readonly Func<Task>? _changeIcon;
    private readonly Func<Task>? _retry;
    private readonly Func<Task>? _removeReference;

    public PlanSidebarItemViewModel(
        string displayName,
        bool isSelected,
        PlanSessionState state,
        bool isMismatch,
        PlanPreview preview,
        Func<Task> select,
        Func<Task> rename,
        Func<Task> trash,
        Func<Task> export,
        Func<Task> settings,
        Func<Task> changeIcon,
        string? iconId
    ) {
        DisplayName = displayName;
        IsSelected = isSelected;
        State = state;
        IsMismatch = isMismatch;
        Preview = preview;
        _select = select;
        _rename = rename;
        _trash = trash;
        _export = export;
        _settings = settings;
        _changeIcon = changeIcon;
        IconId = iconId;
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
    public string? IconId { get; }
    public bool HasIcon => IconId is not null;
    public bool IsSelected { get; }
    public PlanSessionState? State { get; }
    public bool IsMismatch { get; }
    public PlanPreview? Preview { get; }
    public string? UnavailableReason { get; }
    public string Detail => IsMismatch ? "Version differs" : Preview?.Nodes.Count switch {
        null or 0 => "No nodes",
        1 => "1 node",
        var count => $"{count} nodes"
    };
    public string? StateLabel => State switch {
        PlanSessionState.Dirty => "Unsaved",
        PlanSessionState.Draft => "Draft",
        _ => null
    };
    public bool HasStateLabel => StateLabel is not null;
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

    [RelayCommand(CanExecute = nameof(CanUseAvailablePlan))]
    private Task Settings() => Run(_settings);

    [RelayCommand(CanExecute = nameof(CanUseAvailablePlan))]
    private Task ChangeIcon() => Run(_changeIcon);

    [RelayCommand(CanExecute = nameof(CanUseUnavailablePlan))]
    private Task Retry() => Run(_retry);

    [RelayCommand(CanExecute = nameof(CanUseUnavailablePlan))]
    private Task RemoveReference() => Run(_removeReference);

    private static Task Run(Func<Task>? operation) => operation is not null
        ? operation()
        : throw new InvalidOperationException("The plan action is not available in this state.");
}
