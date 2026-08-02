using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using System;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Views;

public partial class MainWindow : Window {
    private readonly AppearanceService _appearanceService;
    private readonly SettingsService _settingsService;
    private readonly WorkspaceApplication _workspaceApplication;

    private bool _closeApproved;
    private bool _closePromptOpen;

    public MainWindow(
        WorkspaceApplication workspaceApplication,
        AppearanceService appearanceService,
        SettingsService settingsService
    ) {
        _workspaceApplication = workspaceApplication;
        _appearanceService = appearanceService;
        _settingsService = settingsService;

        InitializeComponent();
        ConfigureScreens();
        ConfigureMenu();

        Closing += OnWindowClosing;
        KeyDown += OnKeyDown;
    }

    private void ConfigureScreens() {
        HomeScreen.Configure(_workspaceApplication, _settingsService);
        HomeScreen.WorkspaceOpened += ShowActiveWorkspace;
        WorkspaceScreen.Configure(_settingsService);
        WorkspaceScreen.SaveStateChanged += MainMenu.SetSaveState;
        WorkspaceScreen.HomeRequested += OnCloseFactoryRequested;
    }

    private void ConfigureMenu() {
        MainMenu.SetAppearanceMode(_appearanceService.CurrentMode);
        MainMenu.SetConnectionStyle(_settingsService.ConnectionStyle);
        MainMenu.SetSettingsDirectory(_settingsService.SettingsDirectory);
        MainMenu.SetAutosaveEnabled(_settingsService.AutosaveEnabled);
        MainMenu.SetSaveState(false, false);
        MainMenu.SetWorkspaceOpen(false);

        MainMenu.AppearanceModeChanged += _appearanceService.SetMode;
        MainMenu.ConnectionStyleChanged += style => {
            _settingsService.ConnectionStyle = style;
            WorkspaceScreen.SetConnectionStyle(style);
        };
        MainMenu.ShowGridChanged += WorkspaceScreen.SetGridVisible;
        MainMenu.SnapToGridChanged += WorkspaceScreen.SetSnapToGrid;
        MainMenu.ShowPositionChanged += WorkspaceScreen.ShowPosition;
        MainMenu.ShowCellsChanged += WorkspaceScreen.ShowCells;
        MainMenu.SaveRequested += WorkspaceScreen.SaveSelectedPlan;
        MainMenu.SaveAllRequested += WorkspaceScreen.SaveAll;
        MainMenu.OpenFactoryRequested += OnOpenFactoryRequested;
        MainMenu.CloseFactoryRequested += OnCloseFactoryRequested;
        MainMenu.AutosaveEnabledChanged += WorkspaceScreen.SetAutosaveEnabled;
        MainMenu.AutosaveIntervalRequested += WorkspaceScreen.ChangeAutosaveInterval;
    }

    private void ShowActiveWorkspace(WorkspaceSession workspace) {
        HomeScreen.IsVisible = false;
        WorkspaceScreen.IsVisible = true;
        WorkspaceScreen.LoadWorkspace(workspace);
        MainMenu.SetWorkspaceOpen(true);
    }

    private void ShowHome() {
        WorkspaceScreen.UnloadWorkspace();
        WorkspaceScreen.IsVisible = false;
        HomeScreen.Activate();
        HomeScreen.IsVisible = true;
        MainMenu.SetWorkspaceOpen(false);
    }

    private async void OnOpenFactoryRequested() {
        if (_workspaceApplication.ActiveWorkspace == null) {
            await HomeScreen.BeginOpenFactory();
            return;
        }

        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {
            Title = "Open Factory Folder",
            AllowMultiple = false
        });
        var path = folders.Count == 0 ? null : folders[0].TryGetLocalPath();

        if (path == null) {
            return;
        }

        var choice = await GetTransitionChoice();

        if (choice == null || choice == UnsavedChangesChoice.Cancel) {
            return;
        }

        try {
            var workspace = _workspaceApplication.SwitchFactory(path, choice.Value);

            if (workspace == null) {
                return;
            }

            _settingsService.RecordRecentFactory(path, workspace.Workspace.Name);
            ShowActiveWorkspace(workspace);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await WorkspaceOperationErrors.Show(this, "Unable to Open Factory", exception.Message);
        }
    }

    private async void OnCloseFactoryRequested() {
        if (_workspaceApplication.ActiveWorkspace == null) {
            ShowHome();
            return;
        }

        var choice = await GetTransitionChoice();

        if (choice == null || choice == UnsavedChangesChoice.Cancel) {
            return;
        }

        try {
            _workspaceApplication.CloseFactory(choice.Value);
            ShowHome();
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await WorkspaceOperationErrors.Show(this, "Unable to Close Factory", exception.Message);
        }
    }

    private async Task<UnsavedChangesChoice?> GetTransitionChoice() {
        if (_workspaceApplication.ActiveWorkspace?.HasUnsavedChanges != true) {
            return UnsavedChangesChoice.Discard;
        }

        var dialog = new UnsavedChangesDialog();

        return await dialog.ShowDialog<UnsavedChangesChoice?>(this);
    }

    private async void OnKeyDown(object? sender, KeyEventArgs e) {
        if (!HomeScreen.IsVisible || e.KeyModifiers != KeyModifiers.Control) {
            return;
        }

        switch (e.Key) {
            case Key.N:
                e.Handled = true;
                await HomeScreen.BeginCreateFactory();
                break;
        }
    }

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e) {
        if (!IsWindowButton(e.Source) && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) {
            BeginMoveDrag(e);
        }
    }

    private void OnTitleBarDoubleTapped(object? sender, TappedEventArgs e) {
        if (!IsWindowButton(e.Source)) {
            ToggleMaximized();
        }
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) {
        WindowState = WindowState.Minimized;
    }

    private void OnMaximizeClick(object? sender, RoutedEventArgs e) {
        ToggleMaximized();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) {
        Close();
    }

    private void ToggleMaximized() {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private static bool IsWindowButton(object? source) {
        return source is Visual visual
            && (visual is Button || visual.FindAncestorOfType<Button>() != null);
    }

    private async void OnWindowClosing(object? sender, WindowClosingEventArgs e) {
        var workspace = _workspaceApplication.ActiveWorkspace;

        if (_closeApproved || workspace?.HasUnsavedChanges != true) {
            return;
        }

        e.Cancel = true;

        if (_closePromptOpen) {
            return;
        }

        _closePromptOpen = true;

        try {
            var dialog = new UnsavedChangesDialog();
            var choice = await dialog.ShowDialog<UnsavedChangesChoice?>(this);

            if (choice == null || choice == UnsavedChangesChoice.Cancel) {
                return;
            }

            try {
                _workspaceApplication.CloseFactory(choice.Value);
            } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
                await WorkspaceOperationErrors.Show(this, "Unable to Close Factory", exception.Message);
                return;
            }

            _closeApproved = true;
            Close();
        } finally {
            _closePromptOpen = false;
        }
    }

}
