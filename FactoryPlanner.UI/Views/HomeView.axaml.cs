using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Views;

public partial class HomeView : UserControl {
    private WorkspaceApplication? _workspaceApplication;
    private SettingsService? _settingsService;

    public event Action<WorkspaceSession>? WorkspaceOpened;

    public HomeView() {
        InitializeComponent();
    }

    public void Configure(
        WorkspaceApplication workspaceApplication,
        SettingsService settingsService
    ) {
        _workspaceApplication = workspaceApplication;
        _settingsService = settingsService;
        RefreshRecents();
    }

    public void Activate() {
        ShowActions();
        RefreshRecents();
    }

    private void ShowCreateFactory(string path) {
        var panel = new CreateFactoryPanel(path, GameCatalog.Default.SupportedGames);
        panel.CreateRequested += OnCreateFactoryRequested;
        panel.CancelRequested += ShowActions;

        CreateFactoryHost.Content = panel;
        CreateFactoryHost.IsVisible = true;
        HomeActions.IsVisible = false;
    }

    private void ShowActions() {
        CreateFactoryHost.Content = null;
        CreateFactoryHost.IsVisible = false;
        HomeActions.IsVisible = true;
    }

    public async Task BeginCreateFactory() {
        var path = await SelectFolder("Create Factory in Folder");

        if (path == null) {
            return;
        }

        try {
            WorkspaceApplication.ValidateFactoryLocation(path);
            ShowCreateFactory(path);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await WorkspaceOperationErrors.Show(this, "Unable to Create Factory", exception.Message);
        }
    }

    public async Task BeginOpenFactory() {
        var path = await SelectFolder("Open Factory Folder");

        if (path == null) {
            return;
        }

        await OpenFactoryWithErrorHandling(path);
    }

    private async void OnCreateFactoryClick(object? sender, RoutedEventArgs e) {
        await BeginCreateFactory();
    }

    private async void OnCreateFactoryRequested(CreateFactoryResult result) {
        try {
            var workspace = WorkspaceApplication.CreateFactory(result.Path, result.Name, result.Game);
            SettingsService.RecordRecentFactory(result.Path, workspace.Workspace.Name);
            ShowActions();
            WorkspaceOpened?.Invoke(workspace);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await WorkspaceOperationErrors.Show(this, "Unable to Create Factory", exception.Message);
        }
    }

    private async void OnOpenFactoryClick(object? sender, RoutedEventArgs e) {
        await BeginOpenFactory();
    }

    private async Task OpenRecentFactory(string path) {
        try {
            OpenFactory(path);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            RefreshRecents();
            await WorkspaceOperationErrors.Show(this, "Unable to Open Factory", exception.Message);
        }
    }

    private void ForgetRecentFactory(string path) {
        SettingsService.ForgetRecentFactory(path);
        RefreshRecents();
    }

    private void OpenFactory(string path) {
        var workspace = WorkspaceApplication.OpenFactory(path);
        SettingsService.RecordRecentFactory(path, workspace.Workspace.Name);
        WorkspaceOpened?.Invoke(workspace);
    }

    private async Task OpenFactoryWithErrorHandling(string path) {
        try {
            OpenFactory(path);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await WorkspaceOperationErrors.Show(this, "Unable to Open Factory", exception.Message);
        }
    }

    private void OnDragOver(object? sender, DragEventArgs e) {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private async void OnDrop(object? sender, DragEventArgs e) {
        var items = e.DataTransfer.TryGetFiles();
        var folder = items?.OfType<IStorageFolder>().FirstOrDefault();
        var path = folder?.TryGetLocalPath();

        if (path != null) {
            await OpenFactoryWithErrorHandling(path);
        }
    }

    private void RefreshRecents() {
        var now = DateTimeOffset.UtcNow;

        RecentFactoriesList.ItemsSource = SettingsService.RecentFactories.Select(recent => {
            var inspection = WorkspaceApplication.InspectFactory(recent.Path);

            return inspection switch {
                AvailableFactoryLocation available => new RecentFactoryItemViewModel(
                    recent.Path,
                    available.Name,
                    FormatElapsed(now - recent.OpenedAtUtc),
                    null,
                    OpenRecentFactory,
                    ForgetRecentFactory
                ),
                UnavailableFactoryLocation unavailable => new RecentFactoryItemViewModel(
                    recent.Path,
                    recent.Name,
                    FormatElapsed(now - recent.OpenedAtUtc),
                    unavailable.Reason,
                    OpenRecentFactory,
                    ForgetRecentFactory
                ),
                _ => throw new InvalidOperationException("Unknown factory location inspection.")
            };
        }).ToArray();

        EmptyRecentsText.IsVisible = SettingsService.RecentFactories.Count == 0;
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

    private async Task<string?> SelectFolder(string title) {
        var storageProvider = TopLevel.GetTopLevel(this)?.StorageProvider
                              ?? throw new InvalidOperationException("Home has no storage provider.");

        var folders = await storageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {
            Title = title,
            AllowMultiple = false
        });

        return folders.Count == 0 ? null : folders[0].TryGetLocalPath();
    }

    private WorkspaceApplication WorkspaceApplication => _workspaceApplication
                                                         ?? throw new InvalidOperationException("Home has not been configured.");

    private SettingsService SettingsService => _settingsService
                                               ?? throw new InvalidOperationException("Home has not been configured.");
}
