using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;

namespace FactoryPlanner.Tests.Sessions;

public sealed class WorkspaceApplicationTests : IDisposable {
    private static readonly GameReference FactoryGame = new("sample-game", "1.0", "standard");
    private readonly List<string> _temporaryPaths = [];

    [Fact]
    public void CreateFactoryUsesTheExactEmptyFolderAndOpensIt() {
        var path = CreateTemporaryPath();
        var application = new WorkspaceApplication(GameCatalog.Default);

        var session = application.CreateFactory(path, "Factory", FactoryGame);

        Assert.Same(session, application.ActiveWorkspace);
        Assert.Equal(Path.GetFullPath(path), new WorkspaceRepository(path, GameCatalog.Default).RootPath);
        Assert.True(File.Exists(Path.Combine(path, WorkspaceRepository.ManifestFileName)));
        Assert.Equal("Factory", session.Workspace.Name);
        Assert.Empty(session.PlanEntries);
    }

    [Fact]
    public void CreateFactoryRejectsANonEmptyFolderWithoutChangingTheActiveWorkspace() {
        var activePath = CreateTemporaryPath();
        var nonEmptyPath = CreateTemporaryPath();
        File.WriteAllText(Path.Combine(nonEmptyPath, "existing.txt"), "content");

        var application = new WorkspaceApplication(GameCatalog.Default);
        var active = application.CreateFactory(activePath, "Active", FactoryGame);

        Assert.Throws<InvalidOperationException>(() =>
            application.CreateFactory(nonEmptyPath, "Rejected", FactoryGame)
        );

        Assert.Same(active, application.ActiveWorkspace);
        Assert.False(File.Exists(Path.Combine(nonEmptyPath, WorkspaceRepository.ManifestFileName)));
    }

    [Fact]
    public void ValidateFactoryLocationRejectsANonEmptyFolderBeforeCreation() {
        var emptyPath = CreateTemporaryPath();
        var nonEmptyPath = CreateTemporaryPath();
        File.WriteAllText(Path.Combine(nonEmptyPath, "existing.txt"), "content");
        var application = new WorkspaceApplication(GameCatalog.Default);

        application.ValidateFactoryLocation(emptyPath);

        Assert.Throws<InvalidOperationException>(() =>
            application.ValidateFactoryLocation(nonEmptyPath)
        );

        Assert.Null(application.ActiveWorkspace);
    }

    [Fact]
    public void OpenFailureDoesNotReplaceTheActiveWorkspace() {
        var activePath = CreateTemporaryPath();
        var invalidPath = CreateTemporaryPath();
        var application = new WorkspaceApplication(GameCatalog.Default);
        var active = application.CreateFactory(activePath, "Active", FactoryGame);

        Assert.Throws<FileNotFoundException>(() => application.OpenFactory(invalidPath));
        Assert.Same(active, application.ActiveWorkspace);
    }

    [Fact]
    public void OpenFactoryRestoresTheSelectedPlanAndViewport() {
        var path = CreateTemporaryPath();
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var plan = new Plan(Guid.NewGuid(), "Plan", FactoryGame);
        workspace.AddPlan(plan);

        var repository = new WorkspaceRepository(path, GameCatalog.Default);
        repository.SavePlan(plan);

        repository.SaveManifest(workspace, plan.Id, [
            new PlanViewportState {
                PlanId = plan.Id,
                PanX = 80,
                PanY = -30,
                Zoom = 1.5
            }
        ]);

        var application = new WorkspaceApplication(GameCatalog.Default);
        var session = application.OpenFactory(path);

        Assert.Same(session, application.ActiveWorkspace);
        Assert.Equal(plan.Id, session.SelectedPlanId);
        Assert.Equal(80, session.SelectedPlan!.Viewport.PanX);
        Assert.Equal(-30, session.SelectedPlan.Viewport.PanY);
        Assert.Equal(1.5, session.SelectedPlan.Viewport.Zoom);
    }

    [Fact]
    public void InspectFactoryReadsTheManifestWithoutOpeningIt() {
        var path = CreateTemporaryPath();
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Inspected", FactoryGame);
        new WorkspaceRepository(path, GameCatalog.Default).SaveManifest(workspace, null, []);
        var application = new WorkspaceApplication(GameCatalog.Default);

        var inspection = Assert.IsType<AvailableFactoryLocation>(
            application.InspectFactory(path)
        );

        Assert.Equal("Inspected", inspection.Name);
        Assert.Null(application.ActiveWorkspace);
    }

    [Fact]
    public void InspectFactoryReportsMissingAndUnsupportedLocations() {
        var missingPath = Path.Combine(Path.GetTempPath(), $"FactoryPlanner-{Guid.NewGuid():N}");
        var unsupportedPath = CreateTemporaryPath();

        var unsupportedWorkspace = new FactoryWorkspace(
            Guid.NewGuid(),
            "Unsupported",
            new GameReference("sample-game", "9.9", "standard")
        );

        new WorkspaceRepository(unsupportedPath, GameCatalog.Default).SaveManifest(
            unsupportedWorkspace,
            null,
            []
        );

        var application = new WorkspaceApplication(GameCatalog.Default);

        var missing = Assert.IsType<UnavailableFactoryLocation>(
            application.InspectFactory(missingPath)
        );

        var unsupported = Assert.IsType<UnavailableFactoryLocation>(
            application.InspectFactory(unsupportedPath)
        );

        Assert.Contains("missing", missing.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Game sample-game/9.9/standard is not supported.", unsupported.Reason);
        Assert.Null(application.ActiveWorkspace);
    }

    [Fact]
    public void CloseFactoryAppliesTheUnsavedChoice() {
        var path = CreateTemporaryPath();
        var application = new WorkspaceApplication(GameCatalog.Default);
        var session = application.CreateFactory(path, "Factory", FactoryGame);

        application.CloseFactory(UnsavedChangesChoice.Cancel);
        Assert.Same(session, application.ActiveWorkspace);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            application.CloseFactory((UnsavedChangesChoice)int.MaxValue)
        );

        Assert.Same(session, application.ActiveWorkspace);

        session.CreateDraft("Draft");

        application.CloseFactory(UnsavedChangesChoice.Cancel);
        Assert.Same(session, application.ActiveWorkspace);

        application.CloseFactory(UnsavedChangesChoice.Discard);
        Assert.Null(application.ActiveWorkspace);
    }

    public void Dispose() {
        foreach (var path in _temporaryPaths) {
            Directory.Delete(path, true);
        }
    }

    private string CreateTemporaryPath() {
        var path = Path.Combine(Path.GetTempPath(), $"FactoryPlanner-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        _temporaryPaths.Add(path);

        return path;
    }
}
