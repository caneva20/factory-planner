using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public sealed partial class HomeViewModel : ViewModelBase {
    private readonly WorkspaceApplication _workspaceApplication;
    private readonly SettingsService _settingsService;
    private readonly IReadOnlyList<SupportedGameMetadata> _supportedGames;
    private readonly Func<string, Task<string?>> _selectFolder;
    private readonly Func<string, string, Task> _showError;

    public event Action<WorkspaceSession>? WorkspaceOpened;

    public HomeViewModel(
        WorkspaceApplication workspaceApplication,
        SettingsService settingsService,
        IReadOnlyList<SupportedGameMetadata> supportedGames,
        Func<string, Task<string?>> selectFolder,
        Func<string, string, Task> showError
    ) {
        _workspaceApplication = workspaceApplication;
        _settingsService = settingsService;
        _supportedGames = supportedGames;
        _selectFolder = selectFolder;
        _showError = showError;
        RefreshRecents();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoRecents))]
    public partial IReadOnlyList<RecentFactoryItemViewModel> Recents { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCreatingFactory))]
    [NotifyPropertyChangedFor(nameof(IsShowingActions))]
    public partial CreateFactoryViewModel? CreateFactoryForm { get; private set; }

    public bool HasNoRecents => Recents.Count == 0;
    public bool IsCreatingFactory => CreateFactoryForm != null;
    public bool IsShowingActions => !IsCreatingFactory;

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
            CreateFactoryForm = new CreateFactoryViewModel(path, _supportedGames, CreateFactory, ShowActions);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await _showError("Unable to Create Factory", exception.Message);
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    public async Task BeginOpenFactory() {
        var path = await _selectFolder("Open Factory Folder");

        if (path != null) {
            await OpenFactory(path);
        }
    }

    public async Task OpenFactory(string path) {
        try {
            var workspace = _workspaceApplication.OpenFactory(path);
            _settingsService.RecordRecentFactory(path, workspace.Workspace.Name);
            WorkspaceOpened?.Invoke(workspace);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            RefreshRecents();
            await _showError("Unable to Open Factory", exception.Message);
        }
    }

    private async Task CreateFactory(CreateFactoryResult result) {
        try {
            var workspace = _workspaceApplication.CreateFactory(result.Path, result.Name, result.Game);
            _settingsService.RecordRecentFactory(result.Path, workspace.Workspace.Name);
            ShowActions();
            WorkspaceOpened?.Invoke(workspace);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await _showError("Unable to Create Factory", exception.Message);
        }
    }

    private void ShowActions() {
        CreateFactoryForm = null;
    }

    private void ForgetRecentFactory(string path) {
        _settingsService.ForgetRecentFactory(path);
        RefreshRecents();
    }

    private void RefreshRecents() {
        var now = DateTimeOffset.UtcNow;

        Recents = _settingsService.RecentFactories.Select(recent => {
            var lastOpened = FormatElapsed(now - recent.OpenedAtUtc);

            return _workspaceApplication.InspectFactory(recent.Path) switch {
                AvailableFactoryLocation available => new RecentFactoryItemViewModel(
                    recent.Path,
                    available.Name,
                    lastOpened,
                    null,
                    OpenFactory,
                    ForgetRecentFactory
                ),
                UnavailableFactoryLocation unavailable => new RecentFactoryItemViewModel(
                    recent.Path,
                    recent.Name,
                    lastOpened,
                    unavailable.Reason,
                    OpenFactory,
                    ForgetRecentFactory
                ),
                _ => throw new InvalidOperationException("Unknown factory location inspection.")
            };
        }).ToArray();
    }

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
