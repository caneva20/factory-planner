using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using FactoryPlanner.Installation;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Views;

public partial class HomeView : UserControl {
    private HomeViewModel? _viewModel;

    public event Action<WorkspaceSession>? WorkspaceOpened;

    public Func<string, Task<string?>>? FolderPicker { get; set; }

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
            SelectFolder,
            (title, message) => WorkspaceOperationErrors.Show(this, title, message),
            ShowInFolder,
            OpenLink,
            ReviewInstall
        );
        _viewModel.WorkspaceOpened += workspace => WorkspaceOpened?.Invoke(workspace);
        DataContext = _viewModel;
    }

    public void Activate() => ViewModel.Activate();

    public Task BeginCreateFactory() => ViewModel.BeginCreateFactory();

    public Task BeginOpenFactory() => ViewModel.BeginOpenFactory();

    private void OnDragEnter(object? sender, DragEventArgs e) {
        DropOverlay.IsVisible = e.DataTransfer.Contains(DataFormat.File);
    }

    private void OnDragLeave(object? sender, DragEventArgs e) {
        var position = e.GetPosition(this);

        if (!new Rect(Bounds.Size).Contains(position)) {
            DropOverlay.IsVisible = false;
        }
    }

    private void OnDragOver(object? sender, DragEventArgs e) {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private async void OnDrop(object? sender, DragEventArgs e) {
        DropOverlay.IsVisible = false;
        var items = e.DataTransfer.TryGetFiles();
        var folder = items?.OfType<IStorageFolder>().FirstOrDefault();
        var path = folder?.TryGetLocalPath();

        if (path != null) {
            await ViewModel.OpenFactory(path);
        }
    }

    private async Task<string?> SelectFolder(string title) {
        if (FolderPicker != null) {
            return await FolderPicker(title);
        }

        var storageProvider = TopLevel.GetTopLevel(this)?.StorageProvider
                              ?? throw new InvalidOperationException("Home has no storage provider.");

        var folders = await storageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {
            Title = title,
            AllowMultiple = false
        });

        return folders.Count == 0 ? null : folders[0].TryGetLocalPath();
    }

    private Task ShowInFolder(string path) {
        var launcher = TopLevel.GetTopLevel(this)?.Launcher
                       ?? throw new InvalidOperationException("Home has no launcher.");

        return launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));
    }

    private Task<bool> ReviewInstall(InstallPlan plan, InstallStoppedException? stopped) {
        var action = plan.Action.ToString();
        var facts = new List<ConfirmationFact>();
        if (plan.SourceName is { } source) facts.Add(new ConfirmationFact("Source", source));
        facts.Add(new ConfirmationFact("Game folder", plan.GameFolder));
        facts.AddRange(plan.Rows.Select(row => new ConfirmationFact(row.Action, row.What)));
        return DialogService.Confirm(
            this,
            $"{action} {plan.GameName} Extractor",
            $"{action} the {plan.GameName} extractor?",
            stopped?.Reason == StopReason.InUse ? "Try Again" : action,
            detail: new ConfirmationDetail {
                Facts = facts,
                Note = stopped is null ? "" : $"{stopped.Message} Nothing was changed.",
                IsCaution = true
            }
        );
    }

    private Task OpenLink(string url) {
        var launcher = TopLevel.GetTopLevel(this)?.Launcher
                       ?? throw new InvalidOperationException("Home has no launcher.");

        return launcher.LaunchUriAsync(new Uri(url));
    }

    private HomeViewModel ViewModel => _viewModel
                                       ?? throw new InvalidOperationException("Home has not been configured.");
}
