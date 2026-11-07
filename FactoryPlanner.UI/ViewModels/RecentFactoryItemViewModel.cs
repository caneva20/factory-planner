using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.Sessions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public sealed partial class RecentFactoryItemViewModel : ViewModelBase {
    private readonly Func<string, Task> _open;
    private readonly Action<string> _forget;
    private readonly Func<string, Task> _showInFolder;

    public RecentFactoryItemViewModel(
        string path,
        string name,
        string lastOpened,
        string gameName,
        int? planCount,
        IBrush gameBrush,
        string? unavailableReason,
        Func<string, Task> open,
        Action<string> forget,
        Func<string, Task> showInFolder
    ) {
        Path = path;
        Name = name;
        LastOpened = lastOpened;
        GameName = gameName;
        PlanCount = planCount;
        GameBrush = gameBrush;
        UnavailableReason = unavailableReason;
        _open = open;
        _forget = forget;
        _showInFolder = showInFolder;
    }

    public string Path { get; }
    public string Name { get; }
    public string LastOpened { get; }
    public string GameName { get; }
    public int? PlanCount { get; }
    public IBrush GameBrush { get; }
    public string? UnavailableReason { get; }
    public const int VisiblePlanNameLimit = 3;

    public IReadOnlyList<string> PlanNames { get; private set; } = [];
    public PlanPreview? Preview { get; private set; }
    public IReadOnlyList<string> VisiblePlanNames => PlanNames.Take(VisiblePlanNameLimit).ToArray();
    public bool HasPlanNames => PlanNames.Count > 0;
    public bool HasMorePlans => PlanNames.Count > VisiblePlanNameLimit;
    public string MorePlansText => $"+{PlanNames.Count - VisiblePlanNameLimit} more";
    public bool HasPreview => Preview is { Nodes.Count: > 0 };

    public void ShowPreview(FactoryPreview preview) {
        PlanNames = preview.PlanNames;
        Preview = preview.SelectedPlan;
        OnPropertyChanged(nameof(PlanNames));
        OnPropertyChanged(nameof(Preview));
        OnPropertyChanged(nameof(VisiblePlanNames));
        OnPropertyChanged(nameof(HasPlanNames));
        OnPropertyChanged(nameof(HasMorePlans));
        OnPropertyChanged(nameof(MorePlansText));
        OnPropertyChanged(nameof(HasPreview));
    }

    public bool IsAvailable => UnavailableReason == null;
    public bool IsUnavailable => !IsAvailable;

    public string PlanCountText => PlanCount switch {
        null => string.Empty,
        1 => "1 plan",
        var count => $"{count} plans"
    };

    public string Summary => $"{GameName} · {PlanCountText}";

    public bool Matches(string filter) =>
        Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)
        || GameName.Contains(filter, StringComparison.CurrentCultureIgnoreCase)
        || Path.Contains(filter, StringComparison.CurrentCultureIgnoreCase);

    [RelayCommand]
    private Task Open() => _open(Path);

    [RelayCommand]
    private void Forget() => _forget(Path);

    [RelayCommand]
    private Task ShowInFolder() => _showInFolder(Path);
}
