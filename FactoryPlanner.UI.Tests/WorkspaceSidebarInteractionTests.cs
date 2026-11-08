using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.Headless.XUnit;
using FactoryPlanner.Models;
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

            Assert.Equal(mismatched.Id, session.SelectedPlanId);
            Assert.True(GetPlanItems(sidebar).Single(item => item.DisplayName == mismatched.Name).IsSelected);
            Assert.IsType<PlanEditor>(GetEditorHost(view).Content);

            var workspaceViewModel = Assert.IsType<WorkspaceViewModel>(view.DataContext);
            Assert.True(workspaceViewModel.IsMismatch);
            Assert.Contains("experimental", workspaceViewModel.MismatchMessage);

            var sidebarViewModel = Assert.IsType<WorkspaceSidebarViewModel>(sidebar.DataContext);
            sidebarViewModel.ShowPlanSettingsCommand.Execute(null);
            Assert.True(sidebarViewModel.IsPlanSettingsActive);
            Assert.True(sidebarViewModel.IsActivityPanelVisible);

            sidebarViewModel.ShowPlanSettingsCommand.Execute(null);
            Assert.False(sidebarViewModel.IsActivityPanelVisible);
        } finally {
            view.UnloadWorkspace();
        }
    }

    [AvaloniaFact]
    public void ZoomStripFitsContentAndTogglesTheGrid() {
        var plan = CreatePlan("Wide", FactoryGame);
        plan.Nodes.Add(new Node("test-machine", "Left", new Position(0, 0)));
        plan.Nodes.Add(new Node("test-machine", "Right", new Position(5000, 0)));
        var view = CreateView(CreateSession([plan]));
        var window = new Window { Width = 1100, Height = 720, Content = view };

        try {
            window.Show();
            var strip = view.GetVisualDescendants().OfType<CanvasZoomStrip>().Single();
            var zoomLabel = strip.FindControl<Button>("ZoomLevelButton")!;
            var gridToggles = new List<bool>();
            view.GridVisibilityChanged += gridToggles.Add;

            strip.GetVisualDescendants().OfType<IconButton>()
                .Single(button => button.Label.StartsWith("Fit"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            strip.GetVisualDescendants().OfType<IconButton>()
                .Single(button => button.Label == "Show grid")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.NotEqual("100%", zoomLabel.Content);
            Assert.Equal([false], gridToggles);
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
        plan.Nodes.Add(new Node("test-machine", "Saved content", default));
        var session = CreateSession([plan]);
        var planSession = session.SelectedPlan!;
        planSession.Plan.Nodes[0].RecipeId = "Working content";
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
            Assert.Equal("Working content", PlanDocumentSerializer.Deserialize(File.ReadAllText(exportPath)).Nodes[0].RecipeId);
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

    private WorkspaceView CreateView(WorkspaceSession session) {
        var settings = new SettingsService(Path.Combine(_temporaryPath, "settings")) {
            AutosaveEnabled = false
        };
        var view = new WorkspaceView();
        view.Configure(settings);
        view.LoadWorkspace(session);

        return view;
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
            string cancelText = "Cancel"
        ) {
            Confirmations.Add((title, message));

            return Task.FromResult(true);
        }

        public Task ShowInformation(Control source, string title, string message) {
            InformationMessages.Add((title, message));

            return Task.CompletedTask;
        }
    }
}
