using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.Definitions;
using System;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

/// <summary>One extractor catalog entry on the Games screen and on Home.</summary>
public sealed partial class GameCardViewModel : ViewModelBase {
    private readonly IndexExtractorDocument _extractor;
    private readonly Func<string, Task> _openLink;

    public GameCardViewModel(IndexExtractorDocument extractor, bool isInstalled, IBrush accent, Func<string, Task> openLink) {
        _extractor = extractor;
        _openLink = openLink;
        IsInstalled = isInstalled;
        Accent = accent;
    }

    public string GameId => _extractor.GameId;
    public string Name => _extractor.Name;
    public string Initial => Name[..1].ToUpperInvariant();
    public bool IsInstalled { get; }
    public string Status => IsInstalled ? "Installed" : "Not installed";
    public IBrush Accent { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasArt))]
    public partial Bitmap? Art { get; set; }

    public bool HasArt => Art != null;

    [RelayCommand]
    private Task Download() => _openLink(_extractor.Download);

    [RelayCommand]
    private Task OpenGuide() => _openLink(_extractor.Guide);
}
