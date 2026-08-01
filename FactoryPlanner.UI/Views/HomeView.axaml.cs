using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using System;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Views;

public partial class HomeView : UserControl {
    private WorkspaceApplication? _workspaceApplication;

    public event Action<WorkspaceSession>? WorkspaceOpened;

    public HomeView() {
        InitializeComponent();
    }

    public void Configure(WorkspaceApplication workspaceApplication) {
        _workspaceApplication = workspaceApplication;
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

    private async void OnCreateFactoryClick(object? sender, RoutedEventArgs e) {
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

    private async void OnCreateFactoryRequested(CreateFactoryResult result) {
        try {
            var workspace = WorkspaceApplication.CreateFactory(result.Path, result.Name, result.Game);
            ShowActions();
            WorkspaceOpened?.Invoke(workspace);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await WorkspaceOperationErrors.Show(this, "Unable to Create Factory", exception.Message);
        }
    }

    private async void OnOpenFactoryClick(object? sender, RoutedEventArgs e) {
        var path = await SelectFolder("Open Factory Folder");

        if (path == null) {
            return;
        }

        try {
            var workspace = WorkspaceApplication.OpenFactory(path);
            WorkspaceOpened?.Invoke(workspace);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await WorkspaceOperationErrors.Show(this, "Unable to Open Factory", exception.Message);
        }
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
}
