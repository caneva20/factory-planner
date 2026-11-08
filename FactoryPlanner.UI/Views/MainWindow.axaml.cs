using Avalonia.Input;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using System;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Views;

//TODO: Split this into dedicated services, make this coordinate only
public partial class MainWindow : Window {
    private readonly AppearanceService _appearanceService;
    private readonly SettingsService _settingsService;
    private readonly WorkspaceApplication _workspaceApplication;
    private readonly FactoryCloneWorkflow _cloneWorkflow;
    private readonly DefinitionUpdateWorkflow _definitionUpdateWorkflow;

    private bool _closeApproved;
    private bool _closePromptOpen;

    public IWorkspaceTransferInteraction TransferInteraction {
        get => _cloneWorkflow.TransferInteraction;
        set {
            _cloneWorkflow.TransferInteraction = value ?? throw new ArgumentNullException(nameof(value));
            _definitionUpdateWorkflow.Interaction = value;
        }
    }

    public MainWindow(
        WorkspaceApplication workspaceApplication,
        AppearanceService appearanceService,
        SettingsService settingsService
    ) {
        _workspaceApplication = workspaceApplication;
        _appearanceService = appearanceService;
        _settingsService = settingsService;

        InitializeComponent();
        _cloneWorkflow = new FactoryCloneWorkflow(workspaceApplication, settingsService, this, ShowActiveWorkspace);
        _definitionUpdateWorkflow = new DefinitionUpdateWorkflow(workspaceApplication, this);
        ConfigureScreens();
        ConfigureMenu();

        TitleBar.HomeRequested += OnHomeRequested;
        Closing += OnWindowClosing;
        KeyDown += OnKeyDown;
    }

    private ApplicationMenu MainMenu => TitleBar.ApplicationMenu;

    private void ConfigureScreens() {
        HomeScreen.Configure(_workspaceApplication, _settingsService);
        HomeScreen.WorkspaceOpened += ShowActiveWorkspace;
        WorkspaceScreen.Configure(_settingsService);
        WorkspaceScreen.SaveStateChanged += MainMenu.SetSaveState;
        WorkspaceScreen.HeaderStateChanged += state => TitleBar.Header = state;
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
        MainMenu.GridSettingsRequested += OnGridSettingsRequested;
        WorkspaceScreen.GridVisibilityChanged += MainMenu.SetShowGrid;
        MainMenu.SnapToGridChanged += WorkspaceScreen.SetSnapToGrid;
        MainMenu.ShowPositionChanged += WorkspaceScreen.ShowPosition;
        MainMenu.ShowCellsChanged += WorkspaceScreen.ShowCells;
        MainMenu.SaveRequested += WorkspaceScreen.SaveSelectedPlan;
        MainMenu.SaveAllRequested += WorkspaceScreen.SaveAll;
        MainMenu.SaveFactoryAsRequested += OnSaveFactoryAsRequested;
        MainMenu.RetargetFactoryRequested += OnRetargetFactoryRequested;
        MainMenu.UpdateDefinitionRequested += OnUpdateDefinitionRequested;
        MainMenu.RepositoriesRequested += OnRepositoriesRequested;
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
    }

    private void ShowHome() {
        WorkspaceScreen.UnloadWorkspace();
        WorkspaceScreen.IsVisible = false;
        HomeScreen.Activate();
        HomeScreen.IsVisible = true;
        MainMenu.SetWorkspaceOpen(false);
        TitleBar.Header = null;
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

    private async void OnSaveFactoryAsRequested() {
        await SaveFactoryAs();
    }

    private async void OnRetargetFactoryRequested() {
        await RetargetFactory();
    }

    private async void OnUpdateDefinitionRequested() {
        await UpdateDefinition();
    }

    private async void OnGridSettingsRequested() {
        var dialog = new GridSettingsDialog(_settingsService.GridStrength, _settingsService.ShowMajorGridLines);
        var result = await DialogService.Show<(double Strength, bool ShowMajorLines)?>(this, dialog);
        if (result is not { } appearance) return;

        _settingsService.GridStrength = appearance.Strength;
        _settingsService.ShowMajorGridLines = appearance.ShowMajorLines;
        WorkspaceScreen.SetGridAppearance(appearance.Strength, appearance.ShowMajorLines);
    }

    private async void OnRepositoriesRequested() {
        await DialogService.Show<object?>(
            this,
            new RepositorySettingsDialog(new RepositorySettingsViewModel(_workspaceApplication, _settingsService))
        );
    }

    public Task UpdateDefinition() => _definitionUpdateWorkflow.Run();

    public Task SaveFactoryAs() => _cloneWorkflow.SaveFactoryAs();

    public Task RetargetFactory() => _cloneWorkflow.RetargetFactory();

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

    private void OnHomeRequested() {
        if (!HomeScreen.IsVisible) {
            OnCloseFactoryRequested();
        }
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
