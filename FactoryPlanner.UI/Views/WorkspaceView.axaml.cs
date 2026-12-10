using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using FactoryPlanner.Models;
using FactoryPlanner.Calculation;
using FactoryPlanner.Diagnostics;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.IconPacks;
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
    private PlanCalculationFeedback? _calculationFeedback;
    private PlanDiagnostic[] _planNotices = [];
    private int _planNoticeIndex;
    private SidebarViewportAnchor? _sidebarViewportAnchor;
    private Flyout PlanNoticesFlyout => (Flyout)PlanNotices.Flyout!;
    private FactoryIconService? _factoryIcons;
    private FactoryIconPackViewModel? _iconPackSettings;

    private sealed record SidebarViewportAnchor(
        WorkspaceSession Workspace, PlanSession Plan, PlanEditor Editor, Point Origin);

    public event Action<bool, bool>? SaveStateChanged;
    public event Action<WorkspaceHeaderState>? HeaderStateChanged;
    public event Action? RetargetFactoryRequested;
    public event Action? CheckDefinitionRequested;
    public event Action? UpdateDefinitionRequested;
    public event Action? ManageIconPacksRequested;

    public void SetDefinitionCheck(DefinitionCheck check) => Sidebar.SetDefinitionCheck(check);

    public WorkspaceView() {
        InitializeComponent();
        DataContext = _viewModel;
        _autosaveTimer.Tick += OnAutosaveTick;
        Sidebar.WorkspaceChanged += OnSidebarWorkspaceChanged;
        Sidebar.SettingsPresentationChanged += OnSettingsPresentationChanged;
        Sidebar.RetargetFactoryRequested += () => RetargetFactoryRequested?.Invoke();
        Sidebar.CheckDefinitionRequested += () => CheckDefinitionRequested?.Invoke();
        Sidebar.UpdateDefinitionRequested += () => UpdateDefinitionRequested?.Invoke();
        UpdateSidebarPlacement();
    }

    public void Configure(SettingsService settingsService) {
        _settingsService = settingsService;
        _settingsService.PreferencesChanged += OnPreferencesChanged;
        RestartAutosave();
    }

    public void LoadWorkspace(WorkspaceSession workspace, bool deferEditorBinding = false) {
        using var total = LoadPerf.Begin("WorkspaceView.LoadWorkspace total");
        ReleasePlanEditor();
        ReleaseFactoryIcons();
        if (_workspace != null) _workspace.DefinitionChanged -= OnDefinitionChanged;
        _workspace = workspace;
        _boundPlanSession = null;
        if (_settingsService is { } settings) {
            _factoryIcons = new FactoryIconService(workspace, settings.IconPacks);
            _iconPackSettings = new FactoryIconPackViewModel(workspace, settings.IconPacks, _factoryIcons,
                () => ManageIconPacksRequested?.Invoke());
            _factoryIcons.Changed += OnFactoryIconsChanged;
        }
        _workspace.DefinitionChanged += OnDefinitionChanged;
        EditorIconLibrary.Current = new EditorIconLibrary(workspace.LoadIcon, _factoryIcons);

        using (LoadPerf.Begin("Sidebar.LoadWorkspace")) {
            Sidebar.LoadWorkspace(workspace);
            Sidebar.SetIconPacks(_iconPackSettings);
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
        ReleaseFactoryIcons();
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
        if (_factoryIcons is null) EditorIconLibrary.Current = new EditorIconLibrary(_workspace.LoadIcon);
        Refresh();
    }

    private void OnFactoryIconsChanged() {
        if (_workspace is null) return;
        EditorIconLibrary.Current = new EditorIconLibrary(_workspace.LoadIcon, _factoryIcons);
        _planEditor?.RefreshIcons();
        Sidebar.Refresh();
    }

    private void ReleaseFactoryIcons() {
        _iconPackSettings?.Dispose();
        _iconPackSettings = null;
        if (_factoryIcons is { } icons) {
            icons.Changed -= OnFactoryIconsChanged;
            icons.Dispose();
        }
        _factoryIcons = null;
        Sidebar.SetIconPacks(null);
    }

    private void OnSidebarWorkspaceChanged() {
        var selectedPlan = _workspace?.SelectedPlan;
        var rebindNeeded = _workspace != null && selectedPlan != null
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

            await DialogService.ShowInformation(
                this,
                "Autosave Failed",
                "Autosave could not write your plans.",
                InformationKind.Warning,
                new ConfirmationDetail {
                    Facts = [new ConfirmationFact("Reason", exception.Message)],
                    Note = "Autosave has stopped for this session.",
                    IsCaution = true
                }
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
            editor = new PlanEditor(selectedPlan, _workspace!.Recipes, SettingsService, stagedLoad: true);
        }

        selectedPlan.ContentReplaced += OnPlanContentReplaced;
        editor.CalculationFeedbackChanged += OnCalculationFeedbackChanged;
        // The bound editor has no previous feedback to keep, so clear the notices until its
        // first calculation lands instead of inheriting the previous bind's.
        OnCalculationFeedbackChanged(null);
        editor.EnableCalculation(_workspace.Calculations);
        _planEditor = editor;
        editor.ContentChanged += OnContentChanged;
        editor.ViewportChanged += OnViewportChanged;
        EditorHost.Content = editor;
        _viewModel.IsLoadingPlan = false;
        Dispatcher.UIThread.Post(() => editor.Focus());
    }

    private void ReleasePlanEditor() {
        ClearSidebarViewportAnchor();
        var editor = _planEditor;

        if (editor == null) {
            return;
        }

        _boundPlanSession!.ContentReplaced -= OnPlanContentReplaced;

        editor.ContentChanged -= OnContentChanged;
        editor.CalculationFeedbackChanged -= OnCalculationFeedbackChanged;
        OnCalculationFeedbackChanged(null);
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
        _calculationFeedback = feedback;
        Sidebar.SetCalculationFeedback(feedback);
        ShowPlanPower(feedback);
        ShowPlanNotices(feedback);
    }

    private void OnSettingsPresentationChanged() {
        UpdateSidebarPlacement();
        ShowPlanNotices(_calculationFeedback);
    }

    private void UpdateSidebarPlacement() {
        var expanded = Sidebar.IsExpanded;
        if (expanded != (Grid.GetColumn(Sidebar) == 0)
            && _sidebarViewportAnchor == null
            && _workspace is { } workspace
            && _boundPlanSession is { } plan
            && _planEditor is { IsArrangeValid: true } editor
            && ReferenceEquals(workspace.SelectedPlan, plan)
            && editor.GetViewportOrigin(this) is { } origin) {
            _sidebarViewportAnchor = new SidebarViewportAnchor(workspace, plan, editor, origin);
            LayoutUpdated += OnSidebarLayoutUpdated;
        }

        Grid.SetColumn(Sidebar, expanded ? 0 : 1);
        Grid.SetRow(Sidebar, expanded ? 0 : 1);
        Grid.SetRowSpan(Sidebar, expanded ? 3 : 1);
        Sidebar.VerticalAlignment = expanded ? VerticalAlignment.Stretch : VerticalAlignment.Top;
        Sidebar.Margin = expanded ? new Thickness(0) : new Thickness(12, 12, 0, 0);
    }

    private async void OnSidebarLayoutUpdated(object? sender, EventArgs args) {
        var anchor = _sidebarViewportAnchor;
        if (anchor == null) return;

        if (!ReferenceEquals(_workspace, anchor.Workspace)
            || !ReferenceEquals(_boundPlanSession, anchor.Plan)
            || !ReferenceEquals(_planEditor, anchor.Editor)
            || !ReferenceEquals(anchor.Workspace.SelectedPlan, anchor.Plan)) {
            ClearSidebarViewportAnchor();
            return;
        }

        if (!IsArrangeValid || !anchor.Editor.IsArrangeValid
            || anchor.Editor.GetViewportOrigin(this) is not { } origin) return;

        ClearSidebarViewportAnchor();
        var offset = anchor.Origin - origin;
        if (offset == default) return;

        // Pan is canvas-local, so compensate for the canvas moving within the workspace.
        var current = anchor.Editor.GetViewport();
        var corrected = new PlanViewportState {
            PlanId = anchor.Plan.Plan.Id,
            PanX = current.PanX + offset.X,
            PanY = current.PanY + offset.Y,
            Zoom = current.Zoom
        };
        try {
            anchor.Workspace.UpdateViewport(corrected.PlanId, corrected.PanX, corrected.PanY, corrected.Zoom);
            anchor.Editor.SetViewport(corrected);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await WorkspaceOperationErrors.Show(this, "Unable to Save View", exception.Message);
        }
    }

    private void ClearSidebarViewportAnchor() {
        _sidebarViewportAnchor = null;
        LayoutUpdated -= OnSidebarLayoutUpdated;
    }

    // Canvas and visible settings diagnostics already have a place to request attention.
    private void ShowPlanNotices(PlanCalculationFeedback? feedback) {
        if (feedback == null) {
            CalculationStatusBar.IsVisible = false;
            PlanNoticesFlyout.Hide();
            _planNotices = [];
            _planNoticeIndex = 0;
            PlanNotices.IsVisible = false;
            ShowCurrentPlanNotice();
            return;
        }

        var graphKeys = feedback.Graphs.SelectMany(graph => graph.Diagnostics).Select(CalculationDiagnosticIdentity.Key).ToHashSet();
        var notices = feedback.Diagnostics.Where(diagnostic => diagnostic.Elements.Count == 0
            && diagnostic.Severity is PlanDiagnosticSeverity.Warning or PlanDiagnosticSeverity.Error
            && !(diagnostic.Code == PlanDiagnosticCodes.InvalidSettings && Sidebar.IsSettingsCalculationErrorVisible)
            && !graphKeys.Contains(CalculationDiagnosticIdentity.Key(diagnostic))).DistinctBy(CalculationDiagnosticIdentity.Key).ToArray();
        if (!_planNotices.Select(CalculationDiagnosticIdentity.Key).SequenceEqual(notices.Select(CalculationDiagnosticIdentity.Key))) {
            PlanNoticesFlyout.Hide();
            _planNotices = notices;
            _planNoticeIndex = 0;
        }
        PlanNotices.Content = $"{notices.Length} plan {(notices.Length == 1 ? "issue" : "issues")}";
        PlanNotices.IsVisible = notices.Length > 0;
        CalculationStatusBar.IsVisible = notices.Length > 0 || PlanPowerTotals.IsVisible;
        ShowCurrentPlanNotice();
    }

    private void ShowPlanPower(PlanCalculationFeedback? feedback) {
        PlanPowerTotals.Children.Clear();
        PlanPowerTotals.ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto)];
        var totals = feedback != null && _boundPlanSession is { } session
            ? PlanPower.Summarize(session.Plan, feedback.PortRates) : [];
        PlanPowerTotals.IsVisible = totals.Count > 0;
        if (totals.Count == 0) return;

        PlanPowerTotals.RowDefinitions = new RowDefinitions(string.Join(",", Enumerable.Repeat("Auto", totals.Count + 1)));
        AddPowerCell(0, 0, "Plan power", AppTextRole.Heading, AppTextTone.Default);
        AddPowerCell(0, 1, "Drawn from outside", AppTextRole.Caption, AppTextTone.Muted);
        AddPowerCell(0, 2, "Sent outside", AppTextRole.Caption, AppTextTone.Muted);
        for (var i = 0; i < totals.Count; i++) {
            var total = totals[i];
            AddPowerCell(i + 1, 0, total.Name, AppTextRole.Body, AppTextTone.Default);
            AddPowerCell(i + 1, 1, PlanPower.Format(total.DrawnFromOutside, total.Unit), AppTextRole.Body, AppTextTone.Default);
            AddPowerCell(i + 1, 2, PlanPower.Format(total.SentOutside, total.Unit), AppTextRole.Body, AppTextTone.Default);
        }
    }

    private void AddPowerCell(int row, int column, string text, AppTextRole role, AppTextTone tone) {
        var cell = new AppText {
            Text = text, Role = role, Tone = tone, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = column > 0 ? HorizontalAlignment.Right : HorizontalAlignment.Left
        };
        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, column);
        PlanPowerTotals.Children.Add(cell);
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
