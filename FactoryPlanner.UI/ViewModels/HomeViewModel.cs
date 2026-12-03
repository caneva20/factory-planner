using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using FactoryPlanner.Installation;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.Definitions;
using FactoryPlanner.Diagnostics;
using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public sealed partial class HomeViewModel : ViewModelBase {
    private readonly WorkspaceApplication _workspaceApplication;
    private readonly SettingsService _settingsService;
    private readonly Func<string, Task<string?>> _selectFolder;
    private readonly Func<string, string, Task> _showError;
    private readonly Func<string, Task> _showInFolder;
    private IReadOnlyList<RecentFactoryItemViewModel> _otherRecents = [];
    private string? _pendingFactoryFolder;

    public event Action<WorkspaceSession>? WorkspaceOpened;

    public HomeViewModel(
        WorkspaceApplication workspaceApplication,
        SettingsService settingsService,
        Func<string, Task<string?>> selectFolder,
        Func<string, string, Task> showError,
        Func<string, Task> showInFolder,
        Func<string, Task> openLink,
        InstallReview reviewInstall
    ) {
        _workspaceApplication = workspaceApplication;
        _settingsService = settingsService;
        _selectFolder = selectFolder;
        _showError = showError;
        _showInFolder = showInFolder;
        Games = new GamesViewModel(settingsService, openLink, selectFolder, reviewInstall, ShowAppUpdateAsync);
        AppUpdateActionCommand = new AsyncRelayCommand(
            () => AppUpdates.PerformActionAsync(openLink),
            () => AppUpdates.CanPerformAction);
        AppUpdates.PropertyChanged += (_, _) => AppUpdateActionCommand.NotifyCanExecuteChanged();
        Games.PropertyChanged += (_, args) => {
            if (args.PropertyName == nameof(GamesViewModel.OffersGames)) {
                OnPropertyChanged(nameof(NeedsGame));
                OnPropertyChanged(nameof(IsShowingFirstFactory));
            }
        };
        RefreshRecents();
    }

    public GamesViewModel Games { get; }

    public AppUpdateViewModel AppUpdates => _settingsService.AppUpdates;

    public IAsyncRelayCommand AppUpdateActionCommand { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShowingActions))]
    public partial bool IsShowingGames { get; private set; }

    [ObservableProperty]
    public partial RecentFactoryItemViewModel? Continue { get; private set; }

    [ObservableProperty]
    public partial bool IsOpening { get; private set; }

    [ObservableProperty]
    public partial string? OpeningFactoryName { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<RecentFactoryItemViewModel> Recents { get; private set; } = [];

    [ObservableProperty]
    public partial string FilterText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCreatingFactory))]
    [NotifyPropertyChangedFor(nameof(IsShowingActions))]
    public partial CreateFactoryViewModel? CreateFactoryForm { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRepositoryProblem))]
    [NotifyPropertyChangedFor(nameof(IsShowingActions))]
    public partial string RepositoryProblem { get; private set; } = string.Empty;

    public bool HasNoRecents => Continue == null && _otherRecents.Count == 0;
    /// <summary>No source offers a game definition, so Home leads with the catalog.</summary>
    public bool NeedsGame => !Games.OffersGames;
    public bool IsShowingFirstFactory => HasNoRecents && !NeedsGame;
    public bool HasRecentList => _otherRecents.Count > 0;
    public bool HasNoMatches => HasRecentList && Recents.Count == 0;
    public bool IsCreatingFactory => CreateFactoryForm != null;
    public bool HasRepositoryProblem => RepositoryProblem.Length > 0;
    public bool IsShowingActions => !IsCreatingFactory && !HasRepositoryProblem && !IsShowingGames;

    public void Activate() {
        ShowActions();
        RefreshRecents();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    public async Task BeginCreateFactory() {
        var path = await _selectFolder("Create Factory in Folder");

        if (path == null) {
            return;
        }

        try {
            _workspaceApplication.ValidateFactoryLocation(path);
            await ShowCreateFactoryForm(path);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await _showError("Unable to Create Factory", exception.Message);
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task RetryRepositories() {
        if (_pendingFactoryFolder is not { } path) {
            return;
        }

        try {
            await ShowCreateFactoryForm(path);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await _showError("Unable to Create Factory", exception.Message);
        }
    }

    [RelayCommand]
    private void DismissRepositoryProblem() => ShowActions();

    [RelayCommand]
    private void ShowGames() {
        ShowActions();
        Games.Refresh();
        IsShowingGames = true;
    }

    private async Task ShowAppUpdateAsync() {
        ShowActions();
        if (AppUpdates.Phase == AppUpdatePhase.Idle) await AppUpdates.CheckAsync();
    }

    [RelayCommand]
    private void CloseGames() => ShowActions();

    private async Task ShowCreateFactoryForm(string path) {
        var listing = await _workspaceApplication.ListGamesAsync();

        if (listing.Offerings.Count == 0 && listing.Failures.Count == 0) {
            ShowGames();

            return;
        }

        if (listing.Offerings.Count == 0) {
            _pendingFactoryFolder = path;
            RepositoryProblem = DescribeEmptyListing(listing);

            return;
        }

        RepositoryProblem = string.Empty;
        CreateFactoryForm = new CreateFactoryViewModel(
            path,
            listing.Offerings,
            listing.Failures.Count == 0
                ? string.Empty
                : $"Some repositories could not be read:{Environment.NewLine}{DescribeFailures(listing)}",
            CreateFactory,
            ShowActions,
            ShowGames
        );
    }

    private static string DescribeEmptyListing(GameListing listing) {
        if (listing.Repositories.Count == 0) {
            return "No definition repositories are configured. Add one under Options > Definition Repositories.";
        }

        return listing.Failures.Count == 0
            ? "The configured repositories offer no games this version of Factory Planner supports."
            : DescribeFailures(listing);
    }

    private static string DescribeFailures(GameListing listing) {
        return string.Join(
            Environment.NewLine,
            listing.Failures.Select(failure => $"{failure.Location}: {failure.Error}")
        );
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    public async Task BeginOpenFactory() {
        var path = await _selectFolder("Open Factory Folder");

        if (path != null) {
            await OpenFactory(path);
        }
    }

    public async Task OpenFactory(string path) {
        if (IsOpening) {
            return;
        }

        try {
            IsOpening = true;
            OpeningFactoryName = ResolveFactoryName(path);
            using var total = LoadPerf.Begin("HomeViewModel.OpenFactory total (open + show)", path);

            WorkspaceSession workspace;

            using (LoadPerf.Begin("WorkspaceApplication.OpenFactoryAsync")) {
                workspace = await _workspaceApplication.OpenFactoryAsync(path);
            }

            _settingsService.RecordRecentFactory(path, workspace.Workspace.Name);
            WorkspaceOpened?.Invoke(workspace);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            RefreshRecents();
            await _showError("Unable to Open Factory", exception.Message);
        } finally {
            IsOpening = false;
            OpeningFactoryName = null;
        }
    }

    private string ResolveFactoryName(string path) {
        return Continue?.Path == path ? Continue.Name
            : _otherRecents.FirstOrDefault(item => item.Path == path)?.Name
            ?? Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar));
    }

    private async Task CreateFactory(CreateFactoryResult result) {
        try {
            var workspace = await _workspaceApplication.CreateFactoryAsync(result.Path, result.Name, result.Offering);
            _settingsService.RecordRecentFactory(result.Path, workspace.Workspace.Name);
            ShowActions();
            WorkspaceOpened?.Invoke(workspace);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await _showError("Unable to Create Factory", exception.Message);
        }
    }

    private void ShowActions() {
        IsShowingGames = false;
        CreateFactoryForm = null;
        RepositoryProblem = string.Empty;
        _pendingFactoryFolder = null;
    }

    private void ForgetRecentFactory(string path) {
        _settingsService.ForgetRecentFactory(path);
        RefreshRecents();
    }

    partial void OnFilterTextChanged(string value) => ApplyFilter();

    private void RefreshRecents() {
        var now = DateTimeOffset.UtcNow;
        var items = _settingsService.RecentFactories
            .Select(recent => CreateItem(recent, now))
            .ToArray();

        Continue = items.FirstOrDefault(item => item.IsAvailable);
        Continue?.ShowPreview(_workspaceApplication.LoadFactoryPreview(Continue.Path));
        _otherRecents = items.Where(item => item != Continue).ToArray();
        OnPropertyChanged(nameof(HasNoRecents));
        OnPropertyChanged(nameof(IsShowingFirstFactory));
        OnPropertyChanged(nameof(HasRecentList));
        ApplyFilter();
    }

    private void ApplyFilter() {
        var filter = FilterText.Trim();

        Recents = filter.Length == 0
            ? _otherRecents
            : _otherRecents.Where(item => item.Matches(filter)).ToArray();
        OnPropertyChanged(nameof(HasNoMatches));
    }

    private RecentFactoryItemViewModel CreateItem(RecentFactory recent, DateTimeOffset now) {
        var lastOpened = FormatElapsed(now - recent.OpenedAtUtc);

        return _workspaceApplication.InspectFactory(recent.Path) switch {
            AvailableFactoryLocation available => new RecentFactoryItemViewModel(
                recent.Path,
                available.Name,
                lastOpened,
                FormatGame(available.Metadata),
                available.PlanCount,
                GameAccent.For(available.Metadata.Game.GameId),
                null,
                OpenFactory,
                ForgetRecentFactory,
                _showInFolder
            ),
            UnavailableFactoryLocation unavailable => new RecentFactoryItemViewModel(
                recent.Path,
                recent.Name,
                lastOpened,
                string.Empty,
                null,
                UnavailableBrush,
                unavailable.Reason,
                OpenFactory,
                ForgetRecentFactory,
                _showInFolder
            ),
            _ => throw new InvalidOperationException("Unknown factory location inspection.")
        };
    }

    private static string FormatGame(SupportedGameMetadata metadata) {
        return $"{metadata.GameName} {metadata.VersionName} {metadata.VariantName}";
    }

    private static readonly IBrush UnavailableBrush = new SolidColorBrush(Color.FromRgb(0x8A, 0x91, 0x9C));

    private static string FormatElapsed(TimeSpan elapsed) {
        if (elapsed < TimeSpan.FromMinutes(1)) {
            return "Just now";
        }

        if (elapsed < TimeSpan.FromHours(1)) {
            return $"{Math.Max(1, (int)elapsed.TotalMinutes)} min ago";
        }

        if (elapsed < TimeSpan.FromDays(1)) {
            return $"{Math.Max(1, (int)elapsed.TotalHours)} hr ago";
        }

        if (elapsed < TimeSpan.FromDays(2)) {
            return "Yesterday";
        }

        if (elapsed < TimeSpan.FromDays(7)) {
            return $"{Math.Max(2, (int)elapsed.TotalDays)} days ago";
        }

        var weeks = Math.Max(1, (int)(elapsed.TotalDays / 7));

        return weeks == 1 ? "Last week" : $"{weeks} weeks ago";
    }
}
