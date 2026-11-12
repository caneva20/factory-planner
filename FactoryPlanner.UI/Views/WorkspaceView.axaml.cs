using Avalonia.Controls;
using Avalonia.Threading;
using FactoryPlanner.Models;
using FactoryPlanner.Calculation;
using FactoryPlanner.Diagnostics;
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
    private PlanDiagnostic[] _planNotices = [];
    private int _planNoticeIndex;
    private Flyout PlanNoticesFlyout => (Flyout)PlanNotices.Flyout!;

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

    public void LoadWorkspace(WorkspaceSession workspace, bool deferEditorBinding = false) {
        using var total = LoadPerf.Begin("WorkspaceView.LoadWorkspace total");
        ReleasePlanEditor();
        if (_workspace != null) _workspace.DefinitionChanged -= OnDefinitionChanged;
        _workspace = workspace;
        _workspace.DefinitionChanged += OnDefinitionChanged;
        _boundPlanSession = null;
        EditorIconLibrary.Current = new EditorIconLibrary(workspace.LoadIcon);

        using (LoadPerf.Begin("Sidebar.LoadWorkspace")) {
            Sidebar.LoadWorkspace(workspace);
        }

        RestartAutosave();

        if (!deferEditorBinding) {
            Refresh();
            return;
        }

        var hasPlan = workspace.SelectedPlan != null;
        _viewModel.IsPlanEmpty = !hasPlan;
        _viewModel.IsLoadingPlan = hasPlan;
        // Let the workspace screen paint before the editor build blocks the UI thread.
        Dispatcher.UIThread.Post(() => {
            if (!ReferenceEquals(_workspace, workspace)) return;
            Refresh();
        }, DispatcherPriority.Background);
    }

    public void UnloadWorkspace() {
        _autosaveTimer.Stop();
        ReleasePlanEditor();
        if (_workspace != null) _workspace.DefinitionChanged -= OnDefinitionChanged;
        _workspace = null;
        _boundPlanSession = null;
        EditorIconLibrary.Current = EditorIconLibrary.Empty;
        _viewModel.IsLoadingPlan = false;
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

        using (LoadPerf.Begin("BindSelectedPlan")) {
            BindSelectedPlan();
        }

        using (LoadPerf.Begin("Sidebar.Refresh")) {
            Sidebar.Refresh();
        }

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
        var selectedPlan = _workspace?.SelectedPlan;
        var rebindNeeded = selectedPlan != null
            && (!ReferenceEquals(selectedPlan, _boundPlanSession)
                || !ReferenceEquals(_workspace.Calculations, _boundCalculations));

        if (rebindNeeded) {
            // The editor rebuild is the slow step; let the sidebar click settle and rebind after.
            _viewModel.IsPlanEmpty = false;
            Dispatcher.UIThread.Post(() => {
                if (_workspace != null) Refresh();
            }, DispatcherPriority.Background);

            return;
        }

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

        PlanEditor editor;
        using (LoadPerf.Begin("PlanEditor ctor",
                   $"{selectedPlan.Plan.Nodes.Count} nodes, {selectedPlan.Plan.Connections.Count} connections, {selectedPlan.Plan.Groups.Count} groups")) {
            editor = new PlanEditor(selectedPlan, _workspace!.Recipes, SettingsService);
        }

        selectedPlan.ContentReplaced += OnPlanContentReplaced;
        editor.CalculationFeedbackChanged += OnCalculationFeedbackChanged;
        // The bound editor has no previous feedback to keep, so clear the notices until its
        // first calculation lands instead of inheriting the previous bind's.
        ShowPlanNotices(null);
        editor.EnableCalculation(_workspace.Calculations);
        _planEditor = editor;
        editor.ContentChanged += OnContentChanged;
        editor.ViewportChanged += OnViewportChanged;
        EditorHost.Content = editor;
        _viewModel.IsLoadingPlan = false;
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
        ShowPlanNotices(null);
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
        ShowPlanNotices(feedback);
        Sidebar.SetCalculationFeedback(feedback);
    }

    // Per-graph outcomes are drawn on the canvas; the bar only carries what belongs to no graph.
    private void ShowPlanNotices(PlanCalculationFeedback? feedback) {
        CalculationStatusBar.IsVisible = feedback != null;
        if (feedback == null) {
            PlanNoticesFlyout.Hide();
            _planNotices = [];
            _planNoticeIndex = 0;
            PlanNotices.IsVisible = false;
            CalculationSummary.Text = string.Empty;
            ShowCurrentPlanNotice();
            return;
        }

        var graphKeys = feedback.Graphs.SelectMany(graph => graph.Diagnostics).Select(CalculationDiagnosticIdentity.Key).ToHashSet();
        var notices = feedback.Diagnostics.Where(diagnostic => diagnostic.Elements.Count == 0
            && !graphKeys.Contains(CalculationDiagnosticIdentity.Key(diagnostic))).DistinctBy(CalculationDiagnosticIdentity.Key).ToArray();
        if (!_planNotices.Select(CalculationDiagnosticIdentity.Key).SequenceEqual(notices.Select(CalculationDiagnosticIdentity.Key))) {
            PlanNoticesFlyout.Hide();
            _planNotices = notices;
            _planNoticeIndex = 0;
        }
        var count = feedback.Diagnostics.Concat(feedback.Graphs.SelectMany(graph => graph.Diagnostics))
            .DistinctBy(CalculationDiagnosticIdentity.Key).Count();
        var outcome = feedback.Status switch {
            PlanCalculationStatus.Optimal => "Optimal solution",
            PlanCalculationStatus.Feasible => "Feasible solution",
            PlanCalculationStatus.InvalidPlan => "Incomplete plan",
            PlanCalculationStatus.Infeasible => "No feasible solution",
            PlanCalculationStatus.Unbounded => "Unbounded result",
            _ => "Calculation failed"
        };
        CalculationSummary.Text = $"Last calculation: {outcome} · {count} {(count == 1 ? "issue" : "issues")}";
        ToolTip.SetTip(CalculationSummary, CalculationSummary.Text);
        PlanNotices.Content = $"{notices.Length} plan {(notices.Length == 1 ? "issue" : "issues")}";
        PlanNotices.IsVisible = notices.Length > 0;
        ShowCurrentPlanNotice();
    }

    private void ShowCurrentPlanNotice() {
        var diagnostic = _planNotices.Length > 0 ? _planNotices[_planNoticeIndex] : null;
        PlanDiagnosticDetail.Content = diagnostic == null ? null : CalculationIssueBadge.CreateMessage(diagnostic);
        CalculationSettingsIssue.IsVisible = diagnostic?.Code == PlanDiagnosticCodes.InvalidSettings;
        PlanNoticePosition.Text = diagnostic == null ? string.Empty : $"{_planNoticeIndex + 1} of {_planNotices.Length}";
        PreviousPlanNotice.IsEnabled = _planNoticeIndex > 0;
        NextPlanNotice.IsEnabled = _planNoticeIndex + 1 < _planNotices.Length;
    }

    private void OnPreviousPlanNotice(object? sender, Avalonia.Interactivity.RoutedEventArgs e) {
        if (_planNoticeIndex > 0) _planNoticeIndex--;
        ShowCurrentPlanNotice();
    }

    private void OnNextPlanNotice(object? sender, Avalonia.Interactivity.RoutedEventArgs e) {
        if (_planNoticeIndex + 1 < _planNotices.Length) _planNoticeIndex++;
        ShowCurrentPlanNotice();
    }

    private void OnClosePlanNotices(object? sender, Avalonia.Interactivity.RoutedEventArgs e) {
        PlanNoticesFlyout.Hide();
        PlanNotices.Focus();
    }

    private void OnReviewPlanSettings(object? sender, Avalonia.Interactivity.RoutedEventArgs e) {
        PlanNoticesFlyout.Hide();
        Sidebar.ShowPlanSettings();
    }

    private SettingsService SettingsService => _settingsService
        ?? throw new InvalidOperationException("Workspace has not been configured.");
}
