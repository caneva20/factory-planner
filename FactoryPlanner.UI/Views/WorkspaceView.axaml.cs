using Avalonia.Controls;
using Avalonia.Threading;
using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using System;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Views;

public sealed record WorkspaceHeaderState(
    string FactoryName,
    string GameName,
    string? PlanName
);

public partial class WorkspaceView : UserControl {
    private readonly DispatcherTimer _autosaveTimer = new();
    private readonly WorkspaceViewModel _viewModel = new();

    private SettingsService? _settingsService;
    private WorkspaceSession? _workspace;
    private PlanEditor? _planEditor;
    private PlanSession? _boundPlanSession;
    private bool _isGridVisible = true;
    private bool _isSnapToGrid = true;
    private bool _showPosition = true;
    private bool _showCells = true;

    public event Action<bool, bool>? SaveStateChanged;
    public event Action<WorkspaceHeaderState>? HeaderStateChanged;
    public event Action<bool>? GridVisibilityChanged;

    public WorkspaceView() {
        InitializeComponent();
        DataContext = _viewModel;
        _autosaveTimer.Tick += OnAutosaveTick;
        Sidebar.WorkspaceChanged += OnSidebarWorkspaceChanged;
    }

    public void Configure(SettingsService settingsService) {
        _settingsService = settingsService;
        RestartAutosave();
    }

    public void LoadWorkspace(WorkspaceSession workspace) {
        ReleasePlanEditor();
        _workspace = workspace;
        _boundPlanSession = null;
        EditorIconLibrary.Current = new EditorIconLibrary(workspace.LoadIcon);
        Sidebar.LoadWorkspace(workspace);

        RestartAutosave();
        Refresh();
    }

    public void UnloadWorkspace() {
        _autosaveTimer.Stop();
        ReleasePlanEditor();
        _workspace = null;
        _boundPlanSession = null;
        EditorIconLibrary.Current = EditorIconLibrary.Empty;
        Sidebar.UnloadWorkspace();
        SaveStateChanged?.Invoke(false, false);
    }

    public async void SaveSelectedPlan() {
        if (_workspace == null) {
            return;
        }

        try {
            _workspace.SaveSelectedPlan();
            Refresh();
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await WorkspaceOperationErrors.Show(this, "Unable to Save Plan", exception.Message);
        }
    }

    public async void SaveAll() {
        if (_workspace == null) {
            return;
        }

        try {
            _workspace.SaveAll();
            Refresh();
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await WorkspaceOperationErrors.Show(this, "Unable to Save Factory", exception.Message);
        }
    }

    public void SetAutosaveEnabled(bool enabled) {
        SettingsService.AutosaveEnabled = enabled;
        RestartAutosave();
    }

    public async void ChangeAutosaveInterval() {
        var dialog = new AutosaveIntervalDialog(SettingsService.AutosaveIntervalMinutes);
        var interval = await DialogService.Show<int?>(this, dialog);

        if (interval == null) {
            return;
        }

        SettingsService.AutosaveIntervalMinutes = interval.Value;
        RestartAutosave();
    }

    private void Refresh() {
        var workspace = _workspace;

        if (workspace == null) {
            return;
        }

        BindSelectedPlan();
        Sidebar.Refresh();

        var selectedPlan = workspace.SelectedPlan;
        _viewModel.IsPlanEmpty = selectedPlan == null;

        var isMismatch = selectedPlan != null && workspace.IsPlanMismatched(selectedPlan.Plan);
        _viewModel.IsMismatch = isMismatch;

        if (isMismatch && selectedPlan != null) {
            _viewModel.MismatchMessage = $"Plan uses {selectedPlan.Plan.Game.ToDisplayString()}. "
                + $"Factory uses {workspace.Workspace.Game.ToDisplayString()}.";
        }

        SaveStateChanged?.Invoke(
            selectedPlan is { State: not PlanSessionState.Saved },
            workspace.HasUnsavedChanges
        );

        HeaderStateChanged?.Invoke(new WorkspaceHeaderState(
            workspace.Workspace.Name,
            workspace.GameMetadata.GameName,
            selectedPlan?.Plan.Name
        ));
    }

    public Task CreatePlan() => Sidebar.CreatePlan();
    public Task ImportPlan() => Sidebar.ImportPlan();
    public Task ImportFromFactory() => Sidebar.ImportFromFactory();

    public void SetGridAppearance(double strength, bool showMajorLines) =>
        _planEditor?.SetGridAppearance(strength, showMajorLines);

    public void SetGridVisible(bool value) {
        _isGridVisible = value;
        _planEditor?.SetGridVisible(value);
    }

    private void OnGridToggleRequested() {
        SetGridVisible(!_isGridVisible);
        GridVisibilityChanged?.Invoke(_isGridVisible);
    }

    public void SetSnapToGrid(bool value) {
        _isSnapToGrid = value;
        _planEditor?.SetSnapToGrid(value);
    }

    public void ShowPosition(bool value) {
        _showPosition = value;
        _planEditor?.ShowPosition(value);
    }

    public void ShowCells(bool value) {
        _showCells = value;
        _planEditor?.ShowCells(value);
    }

    public void SetConnectionStyle(ConnectionStyle style) => _planEditor?.SetConnectionStyle(style);

    public void SetViewport(PlanViewportState viewport) => _planEditor?.SetViewport(viewport);

    private void OnContentChanged() {
        Refresh();
    }

    private void OnSidebarWorkspaceChanged() {
        Refresh();
        _planEditor?.Focus();
    }

    private async void OnViewportChanged(double panX, double panY, double zoom) {
        var selectedPlan = _workspace?.SelectedPlan;

        if (_workspace == null || selectedPlan == null) {
            return;
        }

        try {
            _workspace.UpdateViewport(selectedPlan.Plan.Id, panX, panY, zoom);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            _planEditor?.SetViewport(selectedPlan.Viewport);
            await WorkspaceOperationErrors.Show(this, "Unable to Save View", exception.Message);
        }
    }

    private async void OnAutosaveTick(object? sender, EventArgs e) {
        if (_workspace == null) {
            return;
        }

        try {
            _workspace.Autosave(SettingsService.AutosaveOptions);
            Refresh();
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            _autosaveTimer.Stop();

            await WorkspaceOperationErrors.Show(
                this,
                "Autosave Failed",
                $"{exception.Message}\n\nAutosave has stopped for this session."
            );
        }
    }

    private void RestartAutosave() {
        _autosaveTimer.Stop();
        _autosaveTimer.Interval = TimeSpan.FromMinutes(SettingsService.AutosaveIntervalMinutes);

        if (SettingsService.AutosaveEnabled) {
            _autosaveTimer.Start();
        }
    }

    private void BindSelectedPlan() {
        var selectedPlan = _workspace?.SelectedPlan;

        if (ReferenceEquals(selectedPlan, _boundPlanSession)) {
            return;
        }

        ReleasePlanEditor();
        _boundPlanSession = selectedPlan;

        if (selectedPlan == null) {
            return;
        }

        var editor = new PlanEditor(selectedPlan, _workspace!.Recipes, SettingsService);
        _planEditor = editor;
        editor.ContentChanged += OnContentChanged;
        editor.ViewportChanged += OnViewportChanged;
        editor.GridToggleRequested += OnGridToggleRequested;
        editor.SetGridVisible(_isGridVisible);
        editor.SetSnapToGrid(_isSnapToGrid);
        editor.ShowPosition(_showPosition);
        editor.ShowCells(_showCells);
        EditorHost.Content = editor;
        Dispatcher.UIThread.Post(() => editor.Focus());
    }

    private void ReleasePlanEditor() {
        var editor = _planEditor;

        if (editor == null) {
            return;
        }

        editor.ContentChanged -= OnContentChanged;
        editor.ViewportChanged -= OnViewportChanged;
        editor.GridToggleRequested -= OnGridToggleRequested;
        EditorHost.Content = null;
        editor.Dispose();
        _planEditor = null;
    }

    private SettingsService SettingsService => _settingsService
        ?? throw new InvalidOperationException("Workspace has not been configured.");
}
