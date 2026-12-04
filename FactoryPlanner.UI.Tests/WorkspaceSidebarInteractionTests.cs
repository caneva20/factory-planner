using Avalonia.Controls;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.Headless.XUnit;
using FactoryPlanner.Models;
using FactoryPlanner.Calculation;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class WorkspaceSidebarInteractionTests : IDisposable {
    private static readonly GameReference FactoryGame = new("sample-game", "1.0", "standard");
    private static readonly GameReference MismatchedGame = new("sample-game", "1.0", "experimental");

    private readonly string _temporaryPath = Path.Combine(
        Path.GetTempPath(),
        $"factory-planner-sidebar-tests-{Guid.NewGuid():N}"
    );

    [AvaloniaFact]
    public async Task PlanSelectionRefreshesEditorRowsAndMismatchBanner() {
        var matching = CreatePlan("Matching", FactoryGame);
        var mismatched = CreatePlan("Mismatched", MismatchedGame);
        var session = CreateSession([matching, mismatched]);
        var view = CreateView(session);

        try {
            var sidebar = GetSidebar(view);
            var mismatchedItem = GetPlanItems(sidebar).Single(item => item.DisplayName == mismatched.Name);

            await mismatchedItem.SelectCommand.ExecuteAsync(null);
            // The editor rebind is deferred to a Background-priority job; drain it.
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(mismatched.Id, session.SelectedPlanId);
            Assert.True(GetPlanItems(sidebar).Single(item => item.DisplayName == mismatched.Name).IsSelected);
            Assert.IsType<PlanEditor>(GetEditorHost(view).Content);

            var workspaceViewModel = Assert.IsType<WorkspaceViewModel>(view.DataContext);
            Assert.True(workspaceViewModel.IsMismatch);
            Assert.Contains("experimental", workspaceViewModel.MismatchMessage);

            var sidebarViewModel = Assert.IsType<WorkspaceSidebarViewModel>(sidebar.DataContext);
        sidebarViewModel.ShowWorkspaceSettingsCommand.Execute(null);
        Assert.True(sidebarViewModel.IsWorkspaceSettingsActive);
            Assert.True(sidebarViewModel.IsActivityPanelVisible);

        sidebarViewModel.ShowWorkspaceSettingsCommand.Execute(null);
            Assert.False(sidebarViewModel.IsActivityPanelVisible);
        } finally {
            view.UnloadWorkspace();
        }
    }

    [AvaloniaFact]
    public void ZoomStripFitsContentAndTogglesTheGrid() {
        var plan = CreatePlan("Wide", FactoryGame);
        plan.Nodes.Add(new RecipeNode("test-machine", "Left", new Position(0, 0)));
        plan.Nodes.Add(new RecipeNode("test-machine", "Right", new Position(5000, 0)));
        var view = CreateView(CreateSession([plan]));
        var window = new Window { Width = 1100, Height = 720, Content = view };

        try {
            window.Show();
            var strip = view.GetVisualDescendants().OfType<CanvasZoomStrip>().Single();
            var zoomLabel = strip.FindControl<Button>("ZoomLevelButton")!;

            strip.FindControl<AppButton>("FitButton")!
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var options = Assert.IsType<Flyout>(strip.FindControl<AppButton>("GridButton")!.Flyout);
            options.ShowAt(strip.FindControl<AppButton>("GridButton")!);
            strip.FindControl<ToggleSwitch>("GridToggle")!.IsChecked = false;
            strip.FindControl<ToggleSwitch>("CoordinatesToggle")!.IsChecked = false;

            Assert.NotEqual("100%", zoomLabel.Content);
            var savedSettings = new SettingsService(Path.Combine(_temporaryPath, "settings"));
            Assert.False(savedSettings.ShowGrid);
            Assert.False(savedSettings.ShowPosition);
            Assert.False(savedSettings.ShowCells);
            options.Hide();
        } finally {
            view.UnloadWorkspace();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task RetryAndRestoreCommandsRefreshVisibleLists() {
        var saved = CreatePlan("Saved", FactoryGame);
        var unavailable = CreatePlan("Available after retry", FactoryGame);
        var restorable = CreatePlan("Restorable", FactoryGame);
        var session = CreateSession([saved, unavailable], [saved], [restorable]);
        var view = CreateView(session);

        try {
            var sidebar = GetSidebar(view);
            var unavailableItem = Assert.Single(GetPlanItems(sidebar), item => item.IsUnavailable);
            var repository = new WorkspaceRepository(session.RootPath);
            repository.SavePlan(unavailable);

            await unavailableItem.RetryCommand.ExecuteAsync(null);

            Assert.Contains(session.PlanEntries, entry => entry is AvailablePlanEntry && entry.PlanId == unavailable.Id);
            Assert.Contains(GetPlanItems(sidebar), item => item.DisplayName == unavailable.Name && item.IsAvailable);

            var sidebarViewModel = Assert.IsType<WorkspaceSidebarViewModel>(sidebar.DataContext);
            sidebarViewModel.ShowTrashCommand.Execute(null);
            var trashItem = Assert.Single(GetTrashItems(sidebar), item => item.DisplayName == restorable.Name);

            await trashItem.RestoreCommand.ExecuteAsync(null);

            Assert.Contains(session.PlanEntries, entry => entry.PlanId == restorable.Id);
            Assert.DoesNotContain(session.TrashedPlans, result => result.PlanId == restorable.Id);
            Assert.Empty(GetTrashItems(sidebar));
            Assert.Contains(GetPlanItems(sidebar), item => item.DisplayName == restorable.Name);
        } finally {
            view.UnloadWorkspace();
        }
    }

    [AvaloniaFact]
    public async Task ImportActionsRefreshPlansAndSelectedEditor() {
        var existing = CreatePlan("Existing", FactoryGame);
        var destination = CreateSession([existing]);
        var individual = CreatePlan("Individual import", MismatchedGame);
        var individualPath = Path.Combine(_temporaryPath, "individual.json");
        File.WriteAllText(individualPath, PlanDocumentSerializer.Serialize(individual));

        var sourceFirst = CreatePlan("Source first", FactoryGame);
        var sourceSecond = CreatePlan("Source second", MismatchedGame);
        var source = CreateSession([sourceFirst, sourceSecond], workspaceDirectory: "source-workspace");
        var interaction = new TestTransferInteraction {
            PlanImportPath = individualPath,
            SourceFactoryPath = source.RootPath,
            SelectedSourcePlanIds = [sourceFirst.Id, sourceSecond.Id]
        };

        var view = CreateView(destination);

        try {
            var sidebar = GetSidebar(view);
            sidebar.TransferInteraction = interaction;
            await view.ImportPlan();

            var individualItem = Assert.Single(
                GetPlanItems(sidebar),
                item => item.DisplayName == individual.Name
            );

            Assert.True(individualItem.IsSelected);
            Assert.Equal(MismatchedGame, destination.SelectedPlan?.Plan.Game);
            Assert.IsType<PlanEditor>(GetEditorHost(view).Content);

            await view.ImportFromFactory();

            Assert.Contains(GetPlanItems(sidebar), item => item.DisplayName == sourceFirst.Name);
            Assert.Contains(GetPlanItems(sidebar), item => item.DisplayName == sourceSecond.Name);
            Assert.Equal(4, destination.PlanEntries.Count);
            Assert.Equal(2, interaction.Confirmations.Count);
            Assert.Empty(interaction.InformationMessages);
        } finally {
            view.UnloadWorkspace();
        }
    }

    [AvaloniaFact]
    public async Task ExportCommandSavesWritesAndReportsTheDestination() {
        var plan = CreatePlan("Exported", FactoryGame);
        plan.Nodes.Add(new RecipeNode("test-machine", "Saved content", default));
        var session = CreateSession([plan]);
        var planSession = session.SelectedPlan!;
        Assert.IsType<RecipeNode>(planSession.Plan.Nodes[0]).RecipeId = "Working content";
        session.MarkPlanDirty(plan.Id);

        var exportPath = Path.Combine(_temporaryPath, "exported.json");
        var interaction = new TestTransferInteraction {
            ExportPath = exportPath
        };

        var view = CreateView(session);

        try {
            var sidebar = GetSidebar(view);
            sidebar.TransferInteraction = interaction;
            var item = Assert.Single(GetPlanItems(sidebar));

            await item.ExportCommand.ExecuteAsync(null);

            Assert.Equal(PlanSessionState.Saved, planSession.State);
            Assert.Equal("Working content", Assert.IsType<RecipeNode>(PlanDocumentSerializer.Deserialize(File.ReadAllText(exportPath)).Nodes[0]).RecipeId);
            Assert.Contains(interaction.Confirmations, request => request.Title == "Save Plan Before Export?");
            Assert.Contains(interaction.InformationMessages, message => message.Title == "Plan Exported");
        } finally {
            view.UnloadWorkspace();
        }
    }

    [AvaloniaFact]
    public async Task ImportCommandReportsFailureWithoutChangingPlans() {
        var existing = CreatePlan("Existing", FactoryGame);
        var session = CreateSession([existing]);
        var incompatible = CreatePlan(
            "Incompatible",
            new GameReference("different-game", "1.0", "standard")
        );
        var importPath = Path.Combine(_temporaryPath, "incompatible.json");
        File.WriteAllText(importPath, PlanDocumentSerializer.Serialize(incompatible));
        var interaction = new TestTransferInteraction {
            PlanImportPath = importPath
        };

        var view = CreateView(session);

        try {
            var sidebar = GetSidebar(view);
            sidebar.TransferInteraction = interaction;
            await view.ImportPlan();

            Assert.Single(session.PlanEntries);
            Assert.Single(GetPlanItems(sidebar));
            Assert.Empty(interaction.Confirmations);
            var failure = Assert.Single(interaction.InformationMessages);
            Assert.Equal("Unable to Import Plan", failure.Title);
            Assert.Contains("another game", failure.Message, StringComparison.Ordinal);
        } finally {
            view.UnloadWorkspace();
        }
    }

    public void Dispose() {
        if (Directory.Exists(_temporaryPath)) {
            Directory.Delete(_temporaryPath, true);
        }
    }

    [AvaloniaFact]
    public async Task CreatePlanDialogUsesChosenSettingsAndSupportsCancellation() {
        var session = CreateSession([]);
        var view = CreateView(session);
        var window = new Window { Width = 1100, Height = 720, Content = view };
        window.Show();
        try {
            var pending = view.CreatePlan();
            var dialog = Assert.IsType<PlanSettingsDialog>(Assert.Single(window.OwnedWindows));
            dialog.FindControl<AppButton>("ConfirmButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("Enter a name.", dialog.Model.Error);
            Assert.True(dialog.FindControl<TextBox>("NameInput")!.Classes.Contains("invalid"));
            Assert.True(dialog.FindControl<TextBox>("NameInput")!.IsFocused);
            dialog.FindControl<TextBox>("NameInput")!.Text = "Capacity plan";
            dialog.FindControl<RadioButton>("CapacityModeInput")!.IsChecked = true;
            Assert.Equal(PlanningObjective.MaximizeTargetOutput, dialog.Model.SelectedObjective.Value);
            dialog.FindControl<AppButton>("ConfirmButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await pending;

            var draft = session.SelectedPlan!;
            Assert.Equal("Capacity plan", draft.Plan.Name);
            Assert.Equal(PlanningMode.CapacityDriven, draft.Plan.Settings.Mode);
            Assert.Equal(PlanningObjective.MaximizeTargetOutput, draft.Plan.Settings.Objective);
            Assert.Equal(PlanSessionState.Draft, draft.State);
            Assert.Single(GetPlanItems(GetSidebar(view)));

            pending = view.CreatePlan();
            dialog = Assert.IsType<PlanSettingsDialog>(Assert.Single(window.OwnedWindows));
            dialog.FindControl<AppButton>("CancelButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await pending;
            Assert.Single(session.PlanEntries);
        } finally {
            view.UnloadWorkspace();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task SettingsButtonEditsItsOwnPlanWithoutSelectingIt() {
        var first = CreatePlan("First", FactoryGame);
        var second = CreatePlan("Second", FactoryGame);
        var session = CreateSession([first, second]);
        var view = CreateView(session);
        var window = new Window { Width = 1100, Height = 720, Content = view };
        window.Show();
        try {
            var sidebar = GetSidebar(view);
            var item = GetPlanItems(sidebar).Single(row => row.DisplayName == second.Name);
            ClickRowAction(window, sidebar, item, "Plan settings");
            var pending = item.SettingsCommand.ExecutionTask;
            Assert.NotNull(pending);
            Assert.Equal(first.Id, session.SelectedPlanId);
            var dialog = Assert.IsType<PlanSettingsDialog>(Assert.Single(window.OwnedWindows));
            Assert.False(dialog.FindControl<FormField>("NameField")!.IsEffectivelyVisible);
            Assert.DoesNotContain(dialog.GetVisualDescendants().OfType<TextBox>(),
                input => input.Name == "NameInput" && input.IsEffectivelyVisible);
            dialog.FindControl<RadioButton>("SurplusInput")!.IsChecked = true;
            dialog.FindControl<AppButton>("ConfirmButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await pending;

            var edited = session.PlanEntries.OfType<AvailablePlanEntry>().Single(entry => entry.PlanId == second.Id).Session;
            Assert.Equal(PlanningObjective.MinimizeSurplus, edited.Plan.Settings.Objective);
            Assert.Equal(PlanSessionState.Dirty, edited.State);
            Assert.Equal(first.Id, session.SelectedPlanId);
            Assert.Equal(PlanSessionState.Dirty, GetPlanItems(sidebar).Single(row => row.DisplayName == second.Name).State);

            pending = GetPlanItems(sidebar).Single(row => row.DisplayName == second.Name).SettingsCommand.ExecuteAsync(null);
            dialog = Assert.IsType<PlanSettingsDialog>(Assert.Single(window.OwnedWindows));
            Assert.Equal(PlanningObjective.MinimizeSurplus, dialog.Model.SelectedObjective.Value);
            dialog.FindControl<RadioButton>("CapacityModeInput")!.IsChecked = true;
            dialog.FindControl<AppButton>("CancelButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await pending;
            Assert.Equal(PlanningMode.TargetDriven, edited.Plan.Settings.Mode);
        } finally {
            view.UnloadWorkspace();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task IconButtonEditsItsOwnPlanWithoutSelectingItAndSupportsCancellation() {
        var first = CreatePlan("First", FactoryGame);
        var second = CreatePlan("Second", FactoryGame);
        var session = CreateSession([first, second]);
        var view = CreateView(session);
        var window = new Window { Width = 1100, Height = 720, Content = view };
        window.Show();
        try {
            var sidebar = GetSidebar(view);
            var item = GetPlanItems(sidebar).Single(row => row.DisplayName == second.Name);
            ClickRowAction(window, sidebar, item, "Change plan icon");
            var pending = item.ChangeIconCommand.ExecutionTask;
            Assert.NotNull(pending);
            Assert.Equal(first.Id, session.SelectedPlanId);
            var dialog = Assert.IsType<PlanIconPickerDialog>(Assert.Single(window.OwnedWindows));
            var model = Assert.IsType<PlanIconPickerViewModel>(dialog.DataContext);
            var choice = model.Choices.First(candidate => candidate.Icon is GameEntityPlanIcon);
            dialog.FindControl<TextBox>("SearchInput")!.Text = choice.Name;
            Assert.Contains(choice, model.FilteredChoices);
            dialog.FindControl<ListBox>("IconChoices")!.SelectedItem = choice;
            dialog.FindControl<AppButton>("ConfirmButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await pending;

            var edited = session.PlanEntries.OfType<AvailablePlanEntry>().Single(entry => entry.PlanId == second.Id).Session;
            Assert.Equal(choice.Icon, edited.Plan.Icon);
            Assert.Equal(PlanSessionState.Saved, edited.State);
            Assert.Equal(first.Id, session.SelectedPlanId);
            Assert.Equal(choice.Icon, WorkspaceSession.Open(new WorkspaceRepository(session.RootPath))
                .PlanEntries.OfType<AvailablePlanEntry>().Single(entry => entry.PlanId == second.Id).Session.Plan.Icon);

            pending = GetPlanItems(sidebar).Single(row => row.DisplayName == second.Name).ChangeIconCommand.ExecuteAsync(null);
            dialog = Assert.IsType<PlanIconPickerDialog>(Assert.Single(window.OwnedWindows));
            dialog.FindControl<ListBox>("IconChoices")!.SelectedIndex = 0;
            dialog.FindControl<AppButton>("CancelButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await pending;
            Assert.Equal(choice.Icon, edited.Plan.Icon);
            Assert.Equal(first.Id, session.SelectedPlanId);
        } finally {
            view.UnloadWorkspace();
            window.Close();
        }
    }

    private static void ClickRowAction(Window window, WorkspaceSidebar sidebar, PlanSidebarItemViewModel item, string label) {
        window.UpdateLayout();
        var row = sidebar.GetVisualDescendants().OfType<PlanSidebarRow>()
            .Single(row => ReferenceEquals(row.DataContext, item));
        var button = row.GetVisualDescendants().OfType<IconButton>().Single(button => button.Label == label);
        var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        if (label == "Plan settings") Assert.Equal(0, button.Opacity);
        window.MouseMove(center);
        Dispatcher.UIThread.RunJobs();
        Assert.True(row.IsPointerOver);
        Assert.Equal(1, button.Opacity);
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private WorkspaceView CreateView(WorkspaceSession session) {
        var settings = new SettingsService(Path.Combine(_temporaryPath, "settings")) {
            AutosaveEnabled = false
        };
        var view = new WorkspaceView();
        view.Configure(settings);
        view.LoadWorkspace(session);

        return view;
    }

    [AvaloniaFact]
    public async Task SettingsDiagnosticsRemainDiscoverableWhenTheSettingsPanelIsClosed() {
        var view = CreateView(CreateSession([CreatePlan("Production", FactoryGame)]));
        var window = new Window { Width = 1100, Height = 720, Content = view };
        window.Show();
        try {
            var sidebar = GetSidebar(view);
            var model = Assert.IsType<WorkspaceSidebarViewModel>(sidebar.DataContext);
            model.IsActivityPanelVisible = false;
            var editor = Assert.IsType<PlanEditor>(GetEditorHost(view).Content);
            var invalid = new PlanCalculationFeedback(PlanCalculationStatus.InvalidPlan,
                new Dictionary<Guid, decimal>(), [new(PlanDiagnosticCodes.InvalidSettings,
                    PlanDiagnosticSeverity.Error, "Choose a compatible objective.", [])]);
            editor.EnableCalculation(new DiagnosticService(invalid));
            await VisualTests.CalculationVisualTestSupport.WaitForFeedback(editor, invalid);

            var review = view.FindControl<Button>("CalculationSettingsIssue")!;
            var notices = view.FindControl<Button>("PlanNotices")!;
            Assert.True(notices.IsEffectivelyVisible);
            notices.Flyout!.ShowAt(notices);
            window.UpdateLayout();
            Assert.True(review.IsEffectivelyVisible);
            review.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(model.IsWorkspaceSettingsActive);
            Assert.True(model.IsActivityPanelVisible);
            Assert.Equal("Choose a compatible objective.", sidebar.FindControl<TextBlock>("SettingsCalculationError")!.Text);
            window.UpdateLayout();
            Assert.True(sidebar.FindControl<TextBlock>("SettingsCalculationError")!.IsEffectivelyVisible);
            Assert.False(notices.Flyout.IsOpen);
            Assert.False(view.FindControl<Border>("CalculationStatusBar")!.IsVisible);
            model.IsActivityPanelVisible = false;
            Assert.True(notices.IsEffectivelyVisible);
            model.IsActivityPanelVisible = true;
            Assert.False(notices.IsVisible);
            model.ActiveActivity = WorkspaceSidebarActivity.Plans;
            Assert.True(notices.IsEffectivelyVisible);

            var optimal = new PlanCalculationFeedback(PlanCalculationStatus.Optimal, new Dictionary<Guid, decimal>(), []);
            editor.EnableCalculation(new DiagnosticService(optimal));
            await VisualTests.CalculationVisualTestSupport.WaitForFeedback(editor, optimal);
            Assert.False(review.IsVisible);
            Assert.False(sidebar.FindControl<TextBlock>("SettingsCalculationError")!.IsVisible);
        } finally {
            view.UnloadWorkspace();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task SourceLessFailuresStayOutsideTheCanvasAndClearOnPlanSwitch() {
        var first = CreatePlan("First", FactoryGame);
        var second = CreatePlan("Second", FactoryGame);
        var view = CreateView(CreateSession([first, second]));
        var window = new Window { Width = 1100, Height = 720, Content = view };
        window.Show();
        try {
            var editor = Assert.IsType<PlanEditor>(GetEditorHost(view).Content);
            var broken = PlanCalculationFeedback.Failure();
            editor.EnableCalculation(new DiagnosticService(broken));
            await VisualTests.CalculationVisualTestSupport.WaitForFeedback(editor, broken);
            var failure = view.FindControl<Button>("PlanNotices")!;
            Assert.True(failure.IsEffectivelyVisible);
            Assert.Equal("1 plan issue", failure.Content);
            var notices = view.FindControl<Button>("PlanNotices")!;
            notices.Flyout!.ShowAt(notices);
            Assert.True(notices.Flyout.IsOpen);
            Assert.Null(failure.FindAncestorOfType<PlanEditor>());
            Assert.Null(editor.FindControl<Control>("CalculationPanel"));

            await GetPlanItems(GetSidebar(view)).Single(item => item.DisplayName == second.Name).SelectCommand.ExecuteAsync(null);
            // The editor rebind is deferred to a Background-priority job; drain it.
            Dispatcher.UIThread.RunJobs();

            Assert.Null(editor.CalculationFeedback);
            Assert.False(notices.Flyout.IsOpen);
            Assert.False(notices.IsVisible);
            Assert.All(editor.GetVisualDescendants().OfType<CalculationIssueBadge>(), badge => Assert.Empty(badge.Diagnostics));
            Assert.Throws<ObjectDisposedException>(() => editor.EnableCalculation(new DiagnosticService(PlanCalculationFeedback.Failure())));
        } finally {
            view.UnloadWorkspace();
            window.Close();
        }
        Assert.False(view.FindControl<Border>("CalculationStatusBar")!.IsVisible);
    }

    private sealed class DiagnosticService(PlanCalculationFeedback feedback) : IPlanCalculationService {
        private sealed record Input : IPlanCalculationInput;
        public IPlanCalculationInput Capture(Plan plan) => new Input();
        public PlanCalculationFeedback Calculate(IPlanCalculationInput input) => feedback;
    }

    [AvaloniaFact]
    public void DefinitionUpdateReplacesTheMountedEditorWithoutAnUnrelatedRefresh() {
        var plan = CreatePlan("Production", FactoryGame);
        var session = CreateSession([plan]);
        var mountedPlan = session.SelectedPlan!.Plan;
        var view = CreateView(session);
        var window = new Window { Width = 1100, Height = 720, Content = view };
        window.Show();
        try {
            var originalEditor = Assert.IsType<PlanEditor>(GetEditorHost(view).Content);
            var originalCalculations = session.Calculations;
            var update = session.PrepareDefinitionUpdate(TestDefinitions.For(FactoryGame, revision: 2));
            Assert.NotNull(update);

            session.ApplyDefinitionUpdate(update);

            Assert.NotSame(originalCalculations, session.Calculations);
            var replacement = Assert.IsType<PlanEditor>(GetEditorHost(view).Content);
            Assert.NotSame(originalEditor, replacement);
            Assert.Same(mountedPlan, session.SelectedPlan!.Plan);
            Assert.False(session.HasUnsavedChanges);
        } finally {
            view.UnloadWorkspace();
            window.Close();
        }
    }

    [AvaloniaFact]
    public void DiscardReplacesMountedEditorWithoutReplacingThePlanSession() {
        var plan = CreatePlan("Production", FactoryGame);
        plan.Nodes.Add(new SupplyNode("ore", default) { MaximumRate = 5 });
        var session = CreateSession([plan]);
        var planSession = session.SelectedPlan!;
        var view = CreateView(session);
        var window = new Window { Width = 1100, Height = 720, Content = view };
        window.Show();
        try {
            var originalEditor = Assert.IsType<PlanEditor>(GetEditorHost(view).Content);
            var originalNode = Assert.IsType<SupplyNode>(planSession.Plan.Nodes[0]);
            originalNode.MaximumRate = 12;
            session.MarkPlanDirty(plan.Id);

            session.DiscardPlan(plan.Id);
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            Assert.Same(planSession, session.SelectedPlan);
            var replacement = Assert.IsType<PlanEditor>(GetEditorHost(view).Content);
            Assert.NotSame(originalEditor, replacement);
            var restoredNode = Assert.IsType<SupplyNode>(planSession.Plan.Nodes[0]);
            Assert.NotSame(originalNode, restoredNode);
            Assert.Equal(5, restoredNode.MaximumRate);
            Assert.Same(restoredNode, Assert.Single(replacement.GetVisualDescendants().OfType<NodeView>()).Node);
        } finally {
            view.UnloadWorkspace();
            window.Close();
        }
    }

    private WorkspaceSession CreateSession(
        IReadOnlyList<Plan> activePlans,
        IReadOnlyList<Plan>? savedPlans = null,
        IReadOnlyList<Plan>? trashedPlans = null,
        string workspaceDirectory = "workspace"
    ) {
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);

        foreach (var plan in activePlans) {
            workspace.AddPlan(plan);
        }

        var repository = new WorkspaceRepository(Path.Combine(_temporaryPath, workspaceDirectory));
        repository.SaveTestManifest(workspace, activePlans.FirstOrDefault()?.Id, []);

        foreach (var plan in savedPlans ?? activePlans) {
            repository.SavePlan(plan);
        }

        foreach (var plan in trashedPlans ?? []) {
            repository.SaveTrashedPlan(plan);
        }

        return WorkspaceSession.Open(repository);
    }

    private static Plan CreatePlan(string name, GameReference game) => new(Guid.NewGuid(), name, game);

    private static WorkspaceSidebar GetSidebar(WorkspaceView view) =>
        view.FindControl<WorkspaceSidebar>("Sidebar")
        ?? throw new InvalidOperationException("Workspace sidebar was not found.");

    private static ContentControl GetEditorHost(WorkspaceView view) =>
        view.FindControl<ContentControl>("EditorHost")
        ?? throw new InvalidOperationException("Editor host was not found.");

    private static PlanSidebarItemViewModel[] GetPlanItems(WorkspaceSidebar sidebar) {
        var list = sidebar.FindControl<ItemsControl>("PlansList")
                   ?? throw new InvalidOperationException("Plans list was not found.");

        return Assert.IsType<PlanSidebarItemViewModel[]>(list.ItemsSource);
    }

    private static TrashSidebarItemViewModel[] GetTrashItems(WorkspaceSidebar sidebar) {
        var list = sidebar.FindControl<ItemsControl>("TrashList")
                   ?? throw new InvalidOperationException("Trash list was not found.");

        return Assert.IsType<TrashSidebarItemViewModel[]>(list.ItemsSource);
    }

    private sealed class TestTransferInteraction : IWorkspaceTransferInteraction {
        public string? PlanImportPath { get; init; }
        public string? ExportPath { get; init; }
        public string? SourceFactoryPath { get; init; }
        public IReadOnlyList<Guid>? SelectedSourcePlanIds { get; init; }
        public List<(string Title, string Message)> Confirmations { get; } = [];
        public List<(string Title, string Message)> InformationMessages { get; } = [];

        public Task<string?> SelectPlanToImport(Control source) => Task.FromResult(PlanImportPath);

        public Task<string?> SelectPlanExportDestination(Control source, string suggestedFileName) {
            return Task.FromResult(ExportPath);
        }

        public Task<string?> SelectSourceFactory(Control source) => Task.FromResult(SourceFactoryPath);

        public Task<string?> SelectFactoryDestination(Control source, string title) {
            return Task.FromResult<string?>(null);
        }

        public Task<GameReference?> SelectRetargetGame(Control source, SupportedGameMetadata current, IReadOnlyList<SupportedGameMetadata> choices) {
            return Task.FromResult<GameReference?>(null);
        }

        public Task<IReadOnlyList<Guid>?> SelectSourcePlans(
            Control source,
            FactoryPlanImportPreview preview
        ) {
            return Task.FromResult(SelectedSourcePlanIds);
        }

        public Task<bool> Confirm(
            Control source,
            string title,
            string message,
            string confirmText,
            string cancelText = "Cancel",
            ConfirmationDetail? detail = null
        ) {
            Confirmations.Add((title, message));

            return Task.FromResult(true);
        }

        public Task ShowInformation(
            Control source,
            string title,
            string message,
            InformationKind kind = InformationKind.Information,
            ConfirmationDetail? detail = null
        ) {
            InformationMessages.Add((title, string.Join("\n", [message, .. (detail?.Facts.Select(fact => fact.Value) ?? [])])));

            return Task.CompletedTask;
        }
    }
}
