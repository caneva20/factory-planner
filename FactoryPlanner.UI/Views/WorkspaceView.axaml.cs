using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using System;

namespace FactoryPlanner.UI.Views;

public partial class WorkspaceView : UserControl {
    private readonly DispatcherTimer _autosaveTimer = new();

    private SettingsService? _settingsService;
    private WorkspaceSession? _workspace;
    private PlanEditor? _planEditor;

    public event Action<bool, bool>? SaveStateChanged;
    public event Action? HomeRequested;

    public WorkspaceView() {
        InitializeComponent();
        _autosaveTimer.Tick += OnAutosaveTick;
    }

    public void Configure(SettingsService settingsService) {
        _settingsService = settingsService;
        RestartAutosave();
    }

    public void LoadWorkspace(WorkspaceSession workspace) {
        _workspace = workspace;
        FactoryNameText.Text = workspace.Workspace.Name;
        FactoryContextText.Text = FormatGame(workspace.Workspace.Game);

        EditorHost.Content = null;
        _planEditor = null;

        if (workspace.SelectedPlan is { } selectedPlan) {
            _planEditor = new PlanEditor(selectedPlan, SettingsService);
            _planEditor.ContentChanged += OnContentChanged;
            _planEditor.ViewportChanged += OnViewportChanged;
            EditorHost.Content = _planEditor;
        }

        RestartAutosave();
        Refresh();
    }

    public void UnloadWorkspace() {
        _autosaveTimer.Stop();
        _workspace = null;
        _planEditor = null;
        EditorHost.Content = null;
        SaveStateChanged?.Invoke(false, false);
    }

    private void OnHomeClick(object? sender, RoutedEventArgs e) {
        HomeRequested?.Invoke();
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
        var interval = await dialog.ShowDialog<int?>(GetOwner());

        if (interval == null) {
            return;
        }

        SettingsService.AutosaveIntervalMinutes = interval.Value;
        RestartAutosave();
    }

    private void Refresh() {
        var selectedPlan = _workspace?.SelectedPlan;
        EmptyPlanPanel.IsVisible = selectedPlan == null;
        PlanStateText.Text = selectedPlan == null
            ? "No selected plan"
            : $"{selectedPlan.Plan.Name} - {selectedPlan.State}";

        SaveStateChanged?.Invoke(
            selectedPlan is { State: not PlanSessionState.Saved },
            _workspace?.HasUnsavedChanges == true
        );
    }

    public void SetGridVisible(bool value) => _planEditor?.SetGridVisible(value);

    public void SetSnapToGrid(bool value) => _planEditor?.SetSnapToGrid(value);

    public void ShowPosition(bool value) => _planEditor?.ShowPosition(value);

    public void ShowCells(bool value) => _planEditor?.ShowCells(value);

    public void SetConnectionStyle(ConnectionStyle style) => _planEditor?.SetConnectionStyle(style);

    public void SetViewport(PlanViewportState viewport) => _planEditor?.SetViewport(viewport);

    private void OnContentChanged() {
        Refresh();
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

    private static string FormatGame(GameReference game) {
        return $"{game.GameId} / {game.VersionId} / {game.VariantId}";
    }

    private Window GetOwner() {
        return TopLevel.GetTopLevel(this) as Window
               ?? throw new InvalidOperationException("Workspace has no owner window.");
    }

    private SettingsService SettingsService => _settingsService
        ?? throw new InvalidOperationException("Workspace has not been configured.");
}
