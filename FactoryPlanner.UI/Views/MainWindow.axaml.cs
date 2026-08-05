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
        WorkspaceScreen.HeaderStateChanged += OnWorkspaceHeaderStateChanged;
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
        MainMenu.ImportPlanRequested += OnImportPlanRequested;
        MainMenu.ImportFromFactoryRequested += OnImportFromFactoryRequested;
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
        HomeNavigationButton.IsEnabled = true;
        WorkspaceContextPanel.IsVisible = true;
    }

    private void ShowHome() {
        WorkspaceScreen.UnloadWorkspace();
        WorkspaceScreen.IsVisible = false;
        HomeScreen.Activate();
        HomeScreen.IsVisible = true;
        MainMenu.SetWorkspaceOpen(false);
        HomeNavigationButton.IsEnabled = false;
        WorkspaceContextPanel.IsVisible = false;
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

    private async void OnImportPlanRequested() {
        await WorkspaceScreen.ImportPlan();
    }

    private async void OnImportFromFactoryRequested() {
        await WorkspaceScreen.ImportFromFactory();
    }

    private async Task<UnsavedChangesChoice?> GetTransitionChoice() {
        if (_workspaceApplication.ActiveWorkspace?.HasUnsavedChanges != true) {
            return UnsavedChangesChoice.Discard;
        }

        return await DialogService.Show<UnsavedChangesChoice?>(this, new UnsavedChangesDialog());
    }

    private async void OnKeyDown(object? sender, KeyEventArgs e) {
        //TODO: We should add a better way to handle shortcuts
        switch (e.Key, e.KeyModifiers) {
            case (Key.N, KeyModifiers.Control):
                e.Handled = true;

                if (HomeScreen.IsVisible) {
                    await HomeScreen.BeginCreateFactory();
                } else {
                    await WorkspaceScreen.CreatePlan();
                }

                break;
            case (Key.O, KeyModifiers.Control):
                e.Handled = true;
                OnOpenFactoryRequested();

                break;
            case (Key.S, KeyModifiers.Control):
                e.Handled = true;

                if (_workspaceApplication.ActiveWorkspace?.SelectedPlan is {
                        State: not PlanSessionState.Saved
                    }) {
                    WorkspaceScreen.SaveSelectedPlan();
                }

                break;
            case (Key.S, KeyModifiers.Control | KeyModifiers.Shift):
                e.Handled = true;

                if (_workspaceApplication.ActiveWorkspace?.HasUnsavedChanges == true) {
                    WorkspaceScreen.SaveAll();
                }

                break;
        }
    }

    private void OnHomeNavigationClick(object? sender, RoutedEventArgs e) {
        OnCloseFactoryRequested();
    }

    private void OnWorkspaceHeaderStateChanged(WorkspaceHeaderState state) {
        ContextBreadcrumbText.Text = $"{state.FactoryName} \u00B7 {state.GameName}";

        var hasPlan = state.PlanName != null;
        PlanBreadcrumbSeparator.IsVisible = hasPlan;
        PlanBreadcrumbText.IsVisible = hasPlan;

        if (!hasPlan) {
            return;
        }

        PlanBreadcrumbText.Text = state.PlanName;
    }

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e) {
        if (!IsTitleBarInteractive(e.Source) && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) {
            BeginMoveDrag(e);
        }
    }

    private void OnTitleBarDoubleTapped(object? sender, TappedEventArgs e) {
        if (!IsTitleBarInteractive(e.Source)) {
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

    private static bool IsTitleBarInteractive(object? source) {
        return source is Visual visual
               && (
                   visual is Button or Menu or MenuItem
                   || visual.FindAncestorOfType<Button>() != null
                   || visual.FindAncestorOfType<Menu>() != null
                   || visual.FindAncestorOfType<MenuItem>() != null
               );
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
            var choice = await DialogService.Show<UnsavedChangesChoice?>(this, new UnsavedChangesDialog());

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
