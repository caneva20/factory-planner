using CommunityToolkit.Mvvm.Input;
using System;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public sealed partial class RecentFactoryItemViewModel : ViewModelBase {
    private readonly Func<string, Task> _open;
    private readonly Action<string> _forget;

    public RecentFactoryItemViewModel(
        string path,
        string name,
        string lastOpened,
        string? unavailableReason,
        Func<string, Task> open,
        Action<string> forget
    ) {
        Path = path;
        Name = name;
        LastOpened = lastOpened;
        UnavailableReason = unavailableReason;
        _open = open;
        _forget = forget;
    }

    public string Path { get; }
    public string Name { get; }
    public string LastOpened { get; }
    public string? UnavailableReason { get; }
    public bool IsAvailable => UnavailableReason == null;
    public bool IsUnavailable => !IsAvailable;

    [RelayCommand]
    private Task Open() => _open(Path);

    [RelayCommand]
    private void Forget() => _forget(Path);
}
