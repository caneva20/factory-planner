using Avalonia.Controls;
using Avalonia.Threading;
using FactoryPlanner.Models;
using FactoryPlanner.Calculation;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using System;
using System.Threading.Tasks;
using System.Linq;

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
    private AutosaveOptions? _appliedAutosave;
    private WorkspaceSession? _workspace;
    private PlanEditor? _planEditor;
    private PlanSession? _boundPlanSession;
    private IPlanCalculationService? _boundCalculations;

    public event Action<bool, bool>? SaveStateChanged;
    public event Action<WorkspaceHeaderState>? HeaderStateChanged;

    public WorkspaceView() {
        InitializeComponent();
        DataContext = _viewModel;
        _autosaveTimer.Tick += OnAutosaveTick;
        Sidebar.WorkspaceChanged += OnSidebarWorkspaceChanged;
    }

    public void Configure(SettingsService settingsService) {
        _settingsService = settingsService;
        _settingsService.PreferencesChanged += OnPreferencesChanged;
        RestartAutosave();
    }

    public void LoadWorkspace(WorkspaceSession workspace) {
        ReleasePlanEditor();
        if (_workspace != null) _workspace.DefinitionChanged -= OnDefinitionChanged;
        _workspace = workspace;
        _workspace.DefinitionChanged += OnDefinitionChanged;
        _boundPlanSession = null;
        EditorIconLibrary.Current = new EditorIconLibrary(workspace.LoadIcon);
        Sidebar.LoadWorkspace(workspace);

        RestartAutosave();
        Refresh();
    }

    public void UnloadWorkspace() {
        _autosaveTimer.Stop();
        ReleasePlanEditor();
        if (_workspace != null) _workspace.DefinitionChanged -= OnDefinitionChanged;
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

    public void SetViewport(PlanViewportState viewport) => _planEditor?.SetViewport(viewport);

    private void OnContentChanged() {
        Refresh();
    }

    private void OnDefinitionChanged() {
        if (_workspace == null) return;
        EditorIconLibrary.Current = new EditorIconLibrary(_workspace.LoadIcon);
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

    private void OnPreferencesChanged() {
        if (SettingsService.AutosaveOptions != _appliedAutosave) {
            RestartAutosave();
        }
    }

    private void RestartAutosave() {
        _appliedAutosave = SettingsService.AutosaveOptions;
        _autosaveTimer.Stop();
        _autosaveTimer.Interval = TimeSpan.FromMinutes(SettingsService.AutosaveIntervalMinutes);

        if (SettingsService.AutosaveEnabled) {
            _autosaveTimer.Start();
        }
    }

    private void BindSelectedPlan() {
        var selectedPlan = _workspace?.SelectedPlan;

        if (ReferenceEquals(selectedPlan, _boundPlanSession)
            && ReferenceEquals(_workspace?.Calculations, _boundCalculations)) {
            return;
        }

        ReleasePlanEditor();
        _boundPlanSession = selectedPlan;
        _boundCalculations = _workspace?.Calculations;

        if (selectedPlan == null) {
            return;
        }

        var editor = new PlanEditor(selectedPlan, _workspace!.Recipes, SettingsService);
        selectedPlan.ContentReplaced += OnPlanContentReplaced;
        editor.CalculationFeedbackChanged += OnCalculationFeedbackChanged;
        CalculationStatusBar.IsVisible = true;
        // The bound editor has no previous feedback to keep, so show the pending state until its
        // first calculation lands instead of inheriting the previous bind's text and badges.
        CalculationStatus.Text = "Calculating…";
        CalculationFailure.IsVisible = false;
        CalculationSettingsIssue.IsVisible = false;
        editor.EnableCalculation(_workspace.Calculations);
        _planEditor = editor;
        editor.ContentChanged += OnContentChanged;
        editor.ViewportChanged += OnViewportChanged;
        EditorHost.Content = editor;
        Dispatcher.UIThread.Post(() => editor.Focus());
    }

    private void ReleasePlanEditor() {
        var editor = _planEditor;

        if (editor == null) {
            return;
        }

        _boundPlanSession!.ContentReplaced -= OnPlanContentReplaced;

        editor.ContentChanged -= OnContentChanged;
        editor.CalculationFeedbackChanged -= OnCalculationFeedbackChanged;
        CalculationStatusBar.IsVisible = false;
        Sidebar.SetCalculationFeedback(null);
        editor.ViewportChanged -= OnViewportChanged;
        EditorHost.Content = null;
        editor.Dispose();
        _planEditor = null;
    }

    private void OnPlanContentReplaced() {
        ReleasePlanEditor();
        _boundPlanSession = null;
        Refresh();
    }

    private void OnCalculationFeedbackChanged(PlanCalculationFeedback? feedback) {
        CalculationStatus.Text = feedback?.Status switch {
            null => "Calculating…",
            PlanCalculationStatus.Optimal => "Calculated",
            PlanCalculationStatus.Feasible => "Feasible",
            PlanCalculationStatus.InvalidPlan => "Incomplete plan",
            PlanCalculationStatus.Infeasible => "No feasible solution",
            PlanCalculationStatus.Unbounded => "Unbounded plan",
            _ => "Calculation failed"
        };
        var failures = feedback?.Diagnostics.Where(diagnostic => diagnostic.Elements.Count == 0
            && diagnostic.Code != PlanDiagnosticCodes.InvalidSettings).ToArray() ?? [];
        CalculationFailure.Text = string.Join(Environment.NewLine, failures.Select(diagnostic => diagnostic.Message));
        CalculationFailure.IsVisible = failures.Length > 0;
        CalculationSettingsIssue.IsVisible = feedback?.Diagnostics.Any(diagnostic => diagnostic.Code == PlanDiagnosticCodes.InvalidSettings) == true;
        Sidebar.SetCalculationFeedback(feedback);
    }

    private void OnReviewPlanSettings(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Sidebar.ShowPlanSettings();

    private SettingsService SettingsService => _settingsService
        ?? throw new InvalidOperationException("Workspace has not been configured.");
}
