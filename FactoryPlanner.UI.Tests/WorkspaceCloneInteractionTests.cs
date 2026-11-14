using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using FactoryPlanner.Models;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class WorkspaceCloneInteractionTests : IDisposable {
    private static readonly GameReference SourceGame = new("sample-game", "1.0", "standard");
    private static readonly GameReference TargetGame = new("sample-game", "2.0", "standard");

    private readonly string _temporaryPath = Path.Combine(
        Path.GetTempPath(),
        $"factory-planner-clone-ui-tests-{Guid.NewGuid():N}"
    );

    [AvaloniaFact]
    public async Task SaveFactoryAsSavesPlansAndKeepsTheSourceOpenWhenRequested() {
        var (window, application, settings, source) = await CreateWindow("copy-source");
        var destinationPath = CreatePath("copy-destination");
        var interaction = new TestTransferInteraction {
            DestinationPath = destinationPath,
            ConfirmationResults = new Queue<bool>([true, false])
        };
        window.TransferInteraction = interaction;
        Assert.IsType<RecipeNode>(source.SelectedPlan!.Plan.Nodes[0]).RecipeId = "Saved before copy";
        source.MarkPlanDirty(source.SelectedPlan.Plan.Id);

        await window.SaveFactoryAs();

        Assert.Equal(PlanSessionState.Saved, source.SelectedPlan.State);
        Assert.Same(source, application.ActiveWorkspace);
        Assert.Equal("Saved before copy", Assert.IsType<RecipeNode>(WorkspaceSession.Open(
            new WorkspaceRepository(destinationPath)
        ).SelectedPlan!.Plan.Nodes[0]).RecipeId);
        Assert.Equal(Path.GetFullPath(destinationPath), Assert.Single(settings.RecentFactories).Path);
        Assert.Collection(
            interaction.Confirmations,
            request => Assert.Equal(("Save Plans First?", "Save All", "Cancel"), request),
            request => Assert.Equal(("Factory Copied", "Switch Factory", "Stay Here"), request)
        );
        Assert.Empty(interaction.InformationMessages);
    }

    [AvaloniaFact]
    public async Task RetargetFactorySwitchesToTheNewFactoryWhenRequested() {
        var (window, application, settings, source) = await CreateWindow("retarget-source");
        var sourceFiles = SnapshotFiles(source.RootPath);
        var destinationPath = CreatePath("retarget-destination");
        var interaction = new TestTransferInteraction {
            DestinationPath = destinationPath,
            RetargetGame = TargetGame,
            ConfirmationResults = new Queue<bool>([true])
        };
        window.TransferInteraction = interaction;

        await window.RetargetFactory();

        // The workspace screen defers the editor bind to a Background-priority job; drain it.
        Dispatcher.UIThread.RunJobs();

        var active = Assert.IsType<WorkspaceSession>(application.ActiveWorkspace);
        Assert.Equal(Path.GetFullPath(destinationPath), active.RootPath);
        Assert.Equal(TargetGame, active.Workspace.Game);
        Assert.Equal(TargetGame, active.SelectedPlan!.Plan.Game);
        var workspaceView = window.FindControl<WorkspaceView>("WorkspaceScreen")
                            ?? throw new InvalidOperationException("Workspace view was not found.");
        var editorHost = workspaceView.FindControl<ContentControl>("EditorHost")
                         ?? throw new InvalidOperationException("Editor host was not found.");
        Assert.True(workspaceView.IsVisible);
        Assert.IsType<PlanEditor>(editorHost.Content);
        Assert.Equal(sourceFiles, SnapshotFiles(source.RootPath));
        Assert.Equal(Path.GetFullPath(destinationPath), Assert.Single(settings.RecentFactories).Path);
        Assert.Equal(
            ("Factory Retargeted", "Switch Factory", "Stay Here"),
            Assert.Single(interaction.Confirmations)
        );
        Assert.Empty(interaction.InformationMessages);
    }

    [AvaloniaFact]
    public async Task SaveFactoryAsReportsFailureWithoutSwitchingOrReplacingDestination() {
        var (window, application, settings, source) = await CreateWindow("failure-source");
        var destinationPath = CreatePath("occupied-destination");
        var markerPath = Path.Combine(destinationPath, "keep.txt");
        File.WriteAllText(markerPath, "keep");
        var interaction = new TestTransferInteraction { DestinationPath = destinationPath };
        window.TransferInteraction = interaction;

        await window.SaveFactoryAs();

        Assert.Same(source, application.ActiveWorkspace);
        Assert.Equal("keep", File.ReadAllText(markerPath));
        Assert.Empty(settings.RecentFactories);
        var failure = Assert.Single(interaction.InformationMessages);
        Assert.Equal("Unable to Save Factory As", failure.Title);
        Assert.Contains("new or empty folder", failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(interaction.Confirmations);
    }

    public void Dispose() {
        if (Directory.Exists(_temporaryPath)) {
            Directory.Delete(_temporaryPath, true);
        }
    }

    private async Task<(MainWindow Window, WorkspaceApplication Application, SettingsService Settings, WorkspaceSession Source)>
        CreateWindow(string sourceDirectoryName) {
        var sourcePath = CreatePath(sourceDirectoryName);
        var plan = new Plan(Guid.NewGuid(), "Plan", SourceGame);
        plan.Nodes.Add(new RecipeNode("test-machine", "Original", default));
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", SourceGame);
        workspace.AddPlan(plan);
        var repository = new WorkspaceRepository(sourcePath);
        repository.SavePlan(plan);
        repository.SaveTestManifest(workspace, plan.Id, []);

        var application = new WorkspaceApplication(TestDefinitions.Source);
        var source = await application.OpenFactoryAsync(sourcePath);
        var settings = new SettingsService(CreatePath($"settings-{sourceDirectoryName}")) {
            AutosaveEnabled = false
        };
        var window = new MainWindow(application, settings);

        return (window, application, settings, source);
    }

    private string CreatePath(string name) {
        var path = Path.Combine(_temporaryPath, name);
        Directory.CreateDirectory(path);

        return path;
    }

    private static Dictionary<string, string> SnapshotFiles(string rootPath) {
        return Directory.EnumerateFiles(rootPath, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(rootPath, path), File.ReadAllText);
    }

    private sealed class TestTransferInteraction : IWorkspaceTransferInteraction {
        public string? DestinationPath { get; init; }
        public GameReference? RetargetGame { get; init; }
        public Queue<bool> ConfirmationResults { get; init; } = [];
        public List<(string Title, string ConfirmText, string CancelText)> Confirmations { get; } = [];
        public List<(string Title, string Message)> InformationMessages { get; } = [];

        public Task<string?> SelectPlanToImport(Control source) => Task.FromResult<string?>(null);

        public Task<string?> SelectPlanExportDestination(Control source, string suggestedFileName) {
            return Task.FromResult<string?>(null);
        }

        public Task<string?> SelectSourceFactory(Control source) => Task.FromResult<string?>(null);

        public Task<string?> SelectFactoryDestination(Control source, string title) {
            return Task.FromResult(DestinationPath);
        }

        public Task<GameReference?> SelectRetargetGame(Control source, SupportedGameMetadata current, IReadOnlyList<SupportedGameMetadata> choices) {
            return Task.FromResult(RetargetGame);
        }

        public Task<IReadOnlyList<Guid>?> SelectSourcePlans(
            Control source,
            FactoryPlanImportPreview preview
        ) {
            return Task.FromResult<IReadOnlyList<Guid>?>(null);
        }

        public Task<bool> Confirm(
            Control source,
            string title,
            string message,
            string confirmText,
            string cancelText = "Cancel",
            ConfirmationDetail? detail = null
        ) {
            Confirmations.Add((title, confirmText, cancelText));

            return Task.FromResult(ConfirmationResults.Dequeue());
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
