using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using FactoryPlanner.Models;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.VisualTests;

public sealed class WorkspaceSidebarVisualTests {
    private static readonly GameReference FactoryGame = new("sample-game", "1.0", "standard");
    private static readonly GameReference MismatchedGame = new("sample-game", "1.0", "experimental");

    [AvaloniaFact]
    public Task Plans_Default_Dark() => VerifySidebar(1100, 720, ThemeVariant.Dark, false);

    [AvaloniaFact]
    public Task Plans_Minimum_Light() => VerifySidebar(720, 480, ThemeVariant.Light, false);

    [AvaloniaFact]
    public Task Trash_Default_Light() => VerifySidebar(1100, 720, ThemeVariant.Light, true);

    [AvaloniaFact]
    public Task Trash_Minimum_Dark() => VerifySidebar(720, 480, ThemeVariant.Dark, true);

    private static async Task VerifySidebar(
        double width,
        double height,
        ThemeVariant theme,
        bool showTrash,
        [CallerMemberName] string testName = ""
    ) {
        var application = Application.Current
                          ?? throw new InvalidOperationException("Avalonia application is not initialized.");
        application.RequestedThemeVariant = theme;

        var settingsDirectory = Path.Combine("visual-test-settings", testName);
        var workspaceDirectory = Path.Combine("visual-test-workspaces", testName);
        ResetDirectory(settingsDirectory);
        ResetDirectory(workspaceDirectory);

        WorkspaceView? view = null;

        try {
            var settingsService = new SettingsService(settingsDirectory) {
                AutosaveEnabled = false
            };
            view = new WorkspaceView();
            view.Configure(settingsService);
            view.LoadWorkspace(CreateWorkspace(workspaceDirectory));

            if (showTrash) {
                var sidebar = view.FindControl<WorkspaceSidebar>("Sidebar")
                              ?? throw new InvalidOperationException("Workspace sidebar was not found.");
                var sidebarViewModel = (WorkspaceSidebarViewModel)sidebar.DataContext!;
                sidebarViewModel.ShowTrashCommand.Execute(null);
            }

            var window = new Window {
                Width = width,
                Height = height,
                Content = view
            };

            window.Show();
            await CalculationVisualTestSupport.WaitForStatus(view, "Calculated");

            await Verify(window)
                .UseDirectory("Snapshots")
                .UseMethodName(testName);
        } finally {
            if (view != null) {
                await Dispatcher.UIThread.InvokeAsync(view.UnloadWorkspace);
            }

            DeleteDirectory(settingsDirectory);
            DeleteDirectory(workspaceDirectory);
        }
    }

    private static WorkspaceSession CreateWorkspace(string path) {
        var workspace = new FactoryWorkspace(
            Guid.Parse("10000000-0000-0000-0000-000000000000"),
            "Assembly Workspace",
            FactoryGame
        );
        var saved = CreatePlan("20000000-0000-0000-0000-000000000000", "Saved plan", FactoryGame);
        var dirty = CreatePlan("30000000-0000-0000-0000-000000000000", "Dirty plan", FactoryGame);
        var mismatched = CreatePlan("40000000-0000-0000-0000-000000000000", "Variant mismatch", MismatchedGame);
        var missing = CreatePlan("50000000-0000-0000-0000-000000000000", "Missing plan", FactoryGame);

        AddNodes(saved, (0, 0), (120, 40), (240, 0));
        AddNodes(dirty, (0, 0), (100, 80));

        workspace.AddPlan(saved);
        workspace.AddPlan(dirty);
        workspace.AddPlan(mismatched);
        workspace.AddPlan(missing);

        var repository = new WorkspaceRepository(path);
        repository.SaveTestManifest(workspace, saved.Id, []);
        repository.SavePlan(saved);
        repository.SavePlan(dirty);
        repository.SavePlan(mismatched);

        var restorable = CreatePlan(
            "60000000-0000-0000-0000-000000000000",
            "Restorable plan",
            FactoryGame
        );
        repository.SaveTrashedPlan(restorable);

        var unavailableId = Guid.Parse("70000000-0000-0000-0000-000000000000");
        var wrongIdentity = CreatePlan(
            "80000000-0000-0000-0000-000000000000",
            "Wrong identity",
            FactoryGame
        );
        File.WriteAllText(
            Path.Combine(path, WorkspaceRepository.TrashDirectoryName, $"{unavailableId:D}.json"),
            PlanDocumentSerializer.Serialize(wrongIdentity)
        );

        var session = WorkspaceSession.Open(repository);
        session.MarkPlanDirty(dirty.Id);
        session.CreateDraft("Unsaved draft");

        return session;
    }

    private static Plan CreatePlan(string id, string name, GameReference game) =>
        new(Guid.Parse(id), name, game);

    private static void AddNodes(Plan plan, params (double X, double Y)[] positions) {
        foreach (var (x, y) in positions) {
            plan.Nodes.Add(new RecipeNode("test-machine", "test-recipe", new Position(x, y)) { Label = "Node" });
        }
    }

    private static void ResetDirectory(string path) {
        DeleteDirectory(path);
        Directory.CreateDirectory(path);
    }

    private static void DeleteDirectory(string path) {
        if (Directory.Exists(path)) {
            Directory.Delete(path, true);
        }
    }
}
