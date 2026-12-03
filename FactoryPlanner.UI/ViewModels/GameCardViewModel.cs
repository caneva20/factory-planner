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
    private readonly InstallRecipe? _recipe;
    private readonly bool _isExported;
    private readonly Func<string, Task> _openLink;
    private readonly Func<Task> _install;
    private readonly Func<Task> _reinstall;
    private readonly Func<Task> _remove;
    private readonly Func<string, Task> _startGame;
    private readonly Func<Task> _showAppUpdate;

    public GameCardViewModel(
        IndexExtractorDocument extractor,
        InstallRecipe? recipe,
        bool isRecorded,
        bool isExported,
        string? installedVersion,
        IBrush accent,
        Func<string, Task> openLink,
        Func<Task> install,
        Func<Task> reinstall,
        Func<Task> remove,
        Func<string, Task> startGame,
        Func<Task> showAppUpdate
    ) {
        _extractor = extractor;
        _recipe = recipe;
        _openLink = openLink;
        _install = install;
        _reinstall = reinstall;
        _remove = remove;
        _startGame = startGame;
        _showAppUpdate = showAppUpdate;
        IsRecorded = isRecorded;
        _isExported = isExported;
        IsInstalled = isRecorded || (isExported && recipe is null);
        HasUpdate = IsInstalled && installedVersion is not null && ExtractorVersions.IsNewer(extractor.Version, installedVersion);
        Accent = accent;
    }

    public string GameId => _extractor.GameId;
    public string Name => _extractor.Name;
    public string Initial => Name[..1].ToUpperInvariant();
    /// <summary>Whether the user installed the extractor from the catalog, so Remove applies.</summary>
    public bool IsRecorded { get; }

    /// <summary>
    /// Whether the app installed the extractor. For a game the app cannot install, finding its export counts,
    /// since that is the only sign.
    /// </summary>
    public bool IsInstalled { get; }
    /// <summary>Whether the catalog lists a newer version than the export declares.</summary>
    public bool HasUpdate { get; }

    /// <summary>Whether this app version has a recipe that installs the extractor.</summary>
    public bool CanInstall => _recipe is not null;

    /// <summary>Download is a button only where Install is not offered; otherwise it is in the More menu.</summary>
    public bool ShowDownload => !CanInstall && !IsInstalled;

    public bool ShowMenuSeparator => IsRecorded && (ShowInstall || ShowReinstall);
    public bool HasMenu => ShowInstall || ShowReinstall || IsRecorded;

    public bool ShowReinstall => CanInstall && IsRecorded && !HasUpdate;
    public bool ShowInstall => CanInstall && !IsInstalled;
    public bool ShowUpdate => CanInstall && HasUpdate;
    public bool ShowStartGame => IsInstalled && _recipe?.LaunchSteamAppId is not null;

    /// <summary>Shown while the catalog has no recipe this app can run.</summary>
    public bool ShowUnsupported => !CanInstall && !IsInstalled;

    /// <summary>What is running on this card, such as "Installing…". Null when idle.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial string? Progress { get; set; }

    public bool IsIdle => Progress is null;

    public string Status => Progress ?? (HasUpdate ? "Update available" : IsInstalled ? InstalledStatus : "Not installed");

    // An install the app made has nothing to show until the game runs and the extractor exports.
    private string InstalledStatus => IsRecorded && !_isExported ? "Installed · Start the game to export" : "Installed";
    public IBrush Accent { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasArt))]
    public partial Bitmap? Art { get; set; }

    public bool HasArt => Art != null;

    [RelayCommand]
    private Task ShowAppUpdate() => _showAppUpdate();

    [RelayCommand]
    private Task Install() => _install();

    [RelayCommand]
    private Task StartGame() => _startGame($"steam://run/{_recipe!.LaunchSteamAppId}");

    [RelayCommand]
    private Task Reinstall() => _reinstall();

    [RelayCommand]
    private Task Remove() => _remove();

    [RelayCommand]
    private Task Download() => _openLink(_extractor.Download);

    [RelayCommand]
    private Task OpenGuide() => _openLink(_extractor.Guide);
}
