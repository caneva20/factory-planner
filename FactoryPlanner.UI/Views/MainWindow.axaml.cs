using Avalonia.Input;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using FactoryPlanner.Diagnostics;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Views;

//TODO: Split this into dedicated services, make this coordinate only
public partial class MainWindow : Window {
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

    public MainWindow(WorkspaceApplication workspaceApplication, SettingsService settingsService) {
        _workspaceApplication = workspaceApplication;
        _settingsService = settingsService;

        InitializeComponent();
        _cloneWorkflow = new FactoryCloneWorkflow(workspaceApplication, settingsService, this, ShowActiveWorkspace);
        _definitionUpdateWorkflow = new DefinitionUpdateWorkflow(workspaceApplication, this);
        ConfigureScreens();
        ConfigureMenu();
        MainMenu.ShowKeybindings(settingsService.Keybindings);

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
        WorkspaceScreen.RetargetFactoryRequested += OnRetargetFactoryRequested;
        WorkspaceScreen.CheckDefinitionRequested += OnCheckDefinitionRequested;
        WorkspaceScreen.UpdateDefinitionRequested += OnUpdateDefinitionRequested;
        WorkspaceScreen.ManageIconPacksRequested += OnManageIconPacksRequested;
    }

    private void ConfigureMenu() {
        MainMenu.SetSaveState(false, false);
        MainMenu.SetWorkspaceOpen(false);

        MainMenu.SaveRequested += WorkspaceScreen.SaveSelectedPlan;
        MainMenu.SaveAllRequested += WorkspaceScreen.SaveAll;
        MainMenu.SaveFactoryAsRequested += OnSaveFactoryAsRequested;
        MainMenu.SettingsRequested += OnSettingsRequested;
        MainMenu.ImportPlanRequested += OnImportPlanRequested;
        MainMenu.ImportFromFactoryRequested += OnImportFromFactoryRequested;
        MainMenu.OpenFactoryRequested += OnOpenFactoryRequested;
        MainMenu.CloseFactoryRequested += OnCloseFactoryRequested;
    }

    private void ShowActiveWorkspace(WorkspaceSession workspace) {
        using (LoadPerf.Begin("MainWindow.ShowActiveWorkspace")) {
            HomeScreen.IsVisible = false;
            WorkspaceScreen.IsVisible = true;
            // The editor build is the slow step; show the workspace screen first and bind after.
            WorkspaceScreen.LoadWorkspace(workspace, deferEditorBinding: true);
            MainMenu.SetWorkspaceOpen(true);
        }

        if (_settingsService.CheckDefinitionUpdatesOnOpen) {
            OnCheckDefinitionRequested();
        }

        var shown = Stopwatch.GetTimestamp();
        Dispatcher.UIThread.Post(
            () => LoadPerf.Note($"{Stopwatch.GetElapsedTime(shown).TotalMilliseconds,9:F1} ms  layout+render until UI idle"),
            DispatcherPriority.Background
        );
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

        var choice = await GetTransitionChoice("opening another factory");

        if (choice == null || choice == UnsavedChangesChoice.Cancel) {
            return;
        }

        try {
            var workspace = await _workspaceApplication.SwitchFactoryAsync(path, choice.Value);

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
        if (_workspaceApplication.ActiveWorkspace is not { } active) {
            ShowHome();

            return;
        }

        var choice = await GetTransitionChoice($"closing {active.Workspace.Name}");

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

    private async void OnCheckDefinitionRequested() {
        await CheckDefinition();
    }

    private async void OnUpdateDefinitionRequested() {
        await UpdateDefinition();
        await CheckDefinition();
    }

    private async Task CheckDefinition() {
        var workspace = _workspaceApplication.ActiveWorkspace;

        if (workspace == null) {
            return;
        }

        WorkspaceScreen.SetDefinitionCheck(new DefinitionCheck(DefinitionCheckState.Checking));
        var check = await _definitionUpdateWorkflow.Check();

        if (ReferenceEquals(workspace, _workspaceApplication.ActiveWorkspace)) {
            WorkspaceScreen.SetDefinitionCheck(check);
        }
    }

    private async void OnSettingsRequested() => await ShowSettings();

    private async void OnManageIconPacksRequested() => await ShowSettings(2);

    private async Task ShowSettings(int? page = null) {
        if (OwnedWindows.OfType<SettingsWindow>().FirstOrDefault() is { } existing) {
            if (page is { } selected && existing.DataContext is SettingsViewModel settings) settings.SelectedPage = selected;
            existing.Activate();
            return;
        }

        var viewModel = new SettingsViewModel(_workspaceApplication, _settingsService);
        if (page is { } selectedPage) viewModel.SelectedPage = selectedPage;
        await DialogService.Show<object?>(this, new SettingsWindow(viewModel));
    }

    public Task UpdateDefinition() => _definitionUpdateWorkflow.Run();

    public Task SaveFactoryAs() => _cloneWorkflow.SaveFactoryAs();

    public Task RetargetFactory() => _cloneWorkflow.RetargetFactory();

    private async Task<UnsavedChangesChoice?> GetTransitionChoice(string action) {
        if (_workspaceApplication.ActiveWorkspace is not { HasUnsavedChanges: true } workspace) {
            return UnsavedChangesChoice.Discard;
        }

        return await DialogService.Show<UnsavedChangesChoice?>(this, UnsavedChangesDialog.ForWorkspace(workspace, action));
    }

    private async void OnKeyDown(object? sender, KeyEventArgs e) {
        switch (_settingsService.Keybindings.Resolve(e.Key, e.KeyModifiers)) {
            case KeyAction.OpenSettings:
                e.Handled = true;
                OnSettingsRequested();

                break;
            case KeyAction.CreateNew:
                e.Handled = true;

                if (HomeScreen.IsVisible) {
                    await HomeScreen.BeginCreateFactory();
                } else {
                    await WorkspaceScreen.CreatePlan();
                }

                break;
            case KeyAction.OpenFactory:
                e.Handled = true;
                OnOpenFactoryRequested();

                break;
            case KeyAction.Save:
                e.Handled = true;

                if (_workspaceApplication.ActiveWorkspace?.SelectedPlan is {
                        State: not PlanSessionState.Saved
                    }) {
                    WorkspaceScreen.SaveSelectedPlan();
                }

                break;
            case KeyAction.SaveAll:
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
            var choice = await DialogService.Show<UnsavedChangesChoice?>(
                this,
                UnsavedChangesDialog.ForWorkspace(workspace, "quitting")
            );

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
