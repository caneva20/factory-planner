using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Views;

public partial class HomeView : UserControl {
    private HomeViewModel? _viewModel;

    public event Action<WorkspaceSession>? WorkspaceOpened;

    public HomeView() {
        InitializeComponent();
    }

    public void Configure(
        WorkspaceApplication workspaceApplication,
        SettingsService settingsService
    ) {
        _viewModel = new HomeViewModel(
            workspaceApplication,
            settingsService,
            GameCatalog.Default.SupportedGames,
            SelectFolder,
            (title, message) => WorkspaceOperationErrors.Show(this, title, message)
        );
        _viewModel.WorkspaceOpened += workspace => WorkspaceOpened?.Invoke(workspace);
        DataContext = _viewModel;
    }

    public void Activate() => ViewModel.Activate();

    public Task BeginCreateFactory() => ViewModel.BeginCreateFactory();

    public Task BeginOpenFactory() => ViewModel.BeginOpenFactory();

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
            await ViewModel.OpenFactory(path);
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

    private HomeViewModel ViewModel => _viewModel
                                       ?? throw new InvalidOperationException("Home has not been configured.");
}
