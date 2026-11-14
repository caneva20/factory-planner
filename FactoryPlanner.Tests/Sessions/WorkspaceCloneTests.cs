using FactoryPlanner.Models;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;

namespace FactoryPlanner.Tests.Sessions;

public sealed class WorkspaceCloneTests : IDisposable {
    private static readonly GameReference SourceGame = new("sample-game", "1.0", "standard");
    private static readonly GameReference TargetGame = new("sample-game", "2.0", "standard");

    private readonly string _temporaryPath = Path.Combine(
        Path.GetTempPath(),
        $"factory-planner-clone-tests-{Guid.NewGuid():N}"
    );

    [Fact]
    public void SaveFactoryAsPreservesContentTrashAndUnavailableReferences() {
        var plan = CreatePlan("Active", SourceGame);
        var missingPlanId = Guid.NewGuid();
        var trashedPlan = CreatePlan("Trashed", SourceGame);
        var sourceRepository = CreateRepository(
            "copy-source",
            SourceGame,
            [plan.Id, missingPlanId],
            plan.Id,
            [new PlanViewportState { PlanId = plan.Id, PanX = 12, PanY = 34, Zoom = 1.5 }]
        );
        sourceRepository.SavePlan(plan);
        sourceRepository.SaveTrashedPlan(trashedPlan);
        var sourceFiles = SnapshotFiles(sourceRepository.RootPath);
        var sourceFactoryId = sourceRepository.Load().Workspace.Id;
        var destinationPath = CreatePath("copy-destination");

        WorkspaceSession.Open(sourceRepository).SaveFactoryAs(destinationPath);

        var copied = new WorkspaceRepository(destinationPath).Load();
        Assert.NotEqual(sourceFactoryId, copied.Workspace.Id);
        Assert.Equal("Factory", copied.Workspace.Name);
        Assert.Equal(SourceGame, copied.Workspace.Game);
        Assert.Equal([plan.Id, missingPlanId], copied.ActivePlans.Select(result => result.PlanId));
        Assert.Equal(plan.Id, copied.SelectedPlanId);
        Assert.Equal(12, Assert.Single(copied.PlanViewports).PanX);
        Assert.IsType<LoadedPlanResult>(copied.ActivePlans[0]);
        Assert.IsType<UnavailablePlanResult>(copied.ActivePlans[1]);
        Assert.Equal(trashedPlan.Id, Assert.Single(copied.TrashedPlans).PlanId);
        Assert.Equal(sourceFiles, SnapshotFiles(sourceRepository.RootPath));
        Assert.Equal(
            sourceFiles[Path.Combine(WorkspaceRepository.PlansDirectoryName, $"{plan.Id:D}.json")],
            SnapshotFiles(destinationPath)[Path.Combine(WorkspaceRepository.PlansDirectoryName, $"{plan.Id:D}.json")]
        );
    }

    [Fact]
    public void SaveFactoryAsCopiesTheEmbeddedDefinitionAndIcons() {
        var sourceRepository = CreateRepository("definition-copy-source", SourceGame, [], null, []);
        var iconsPath = Path.Combine(sourceRepository.RootPath, WorkspaceRepository.IconsDirectoryName);
        Directory.CreateDirectory(iconsPath);
        File.WriteAllText(Path.Combine(iconsPath, "a.svg"), "<svg/>");
        var destinationPath = CreatePath("definition-copy-destination");

        WorkspaceSession.Open(sourceRepository).SaveFactoryAs(destinationPath);

        var copied = new WorkspaceRepository(destinationPath).Load();
        Assert.Equal(sourceRepository.Load().Definition, copied.Definition);
        Assert.Equal(
            File.ReadAllBytes(Path.Combine(sourceRepository.RootPath, WorkspaceRepository.DefinitionFileName)),
            File.ReadAllBytes(Path.Combine(destinationPath, WorkspaceRepository.DefinitionFileName))
        );
        Assert.Equal("<svg/>", File.ReadAllText(Path.Combine(destinationPath, WorkspaceRepository.IconsDirectoryName, "a.svg")));
    }

    [Fact]
    public void RetargetFactoryEmbedsTheTargetDefinition() {
        var sourceRepository = CreateRepository("definition-retarget-source", SourceGame, [], null, []);
        var target = TestDefinitions.For(TargetGame, revision: 3);
        var destinationPath = CreatePath("definition-retarget-destination");

        WorkspaceSession.Open(sourceRepository).RetargetFactory(destinationPath, target);

        var retargeted = new WorkspaceRepository(destinationPath).Load();
        Assert.Equal(target.Source, retargeted.Definition);
        Assert.Equal(TargetGame, retargeted.Workspace.Game);
        Assert.Equal(
            target.Bundle.Content,
            File.ReadAllBytes(Path.Combine(destinationPath, WorkspaceRepository.DefinitionFileName))
        );
    }

    [Fact]
    public void RetargetFactoryRejectsADefinitionForADifferentGame() {
        var sourceRepository = CreateRepository("definition-mismatch-source", SourceGame, [], null, []);
        var session = WorkspaceSession.Open(sourceRepository);
        var destinationPath = CreatePath("definition-mismatch-destination");
        var other = TestDefinitions.For(new GameReference("other-game", "1.0", "standard"));

        Assert.Throws<InvalidOperationException>(() => session.RetargetFactory(destinationPath, other));
        Assert.False(Directory.Exists(destinationPath) && Directory.EnumerateFileSystemEntries(destinationPath).Any());
    }

    [Fact]
    public void RetargetFactoryChangesOnlyFactoryAndPlanGameMetadata() {
        var plan = CreatePlan("Retargeted", SourceGame);
        var trashedPlan = CreatePlan("Not copied", SourceGame);
        var sourceRepository = CreateRepository(
            "retarget-source",
            SourceGame,
            [plan.Id],
            plan.Id,
            [new PlanViewportState { PlanId = plan.Id, PanX = 5, PanY = 8, Zoom = 2 }]
        );
        sourceRepository.SavePlan(plan);
        sourceRepository.SaveTrashedPlan(trashedPlan);
        var sourceFiles = SnapshotFiles(sourceRepository.RootPath);
        var sourceFactoryId = sourceRepository.Load().Workspace.Id;
        var destinationPath = CreatePath("retarget-destination");

        WorkspaceSession.Open(sourceRepository).RetargetFactory(destinationPath, TestDefinitions.For(TargetGame));

        var retargeted = new WorkspaceRepository(destinationPath).Load();
        Assert.NotEqual(sourceFactoryId, retargeted.Workspace.Id);
        Assert.Equal(TargetGame, retargeted.Workspace.Game);
        Assert.Equal([plan.Id], retargeted.ActivePlans.Select(result => result.PlanId));
        Assert.Equal(plan.Id, retargeted.SelectedPlanId);
        Assert.Equal(5, Assert.Single(retargeted.PlanViewports).PanX);
        Assert.Empty(retargeted.TrashedPlans);

        var retargetedPlan = Assert.IsType<LoadedPlanResult>(Assert.Single(retargeted.ActivePlans)).Plan;
        Assert.Equal(plan.Id, retargetedPlan.Id);
        Assert.Equal(TargetGame, retargetedPlan.Game);
        AssertEditorContentEqual(plan, retargetedPlan);
        Assert.Equal(sourceFiles, SnapshotFiles(sourceRepository.RootPath));
    }

    [Fact]
    public void ClonePrerequisiteFailuresLeaveSourceAndDestinationUnchanged() {
        var plan = CreatePlan("Working", SourceGame);
        var sourceRepository = CreateRepository("failure-source", SourceGame, [plan.Id], plan.Id, []);
        sourceRepository.SavePlan(plan);
        var session = WorkspaceSession.Open(sourceRepository);
        session.SelectedPlan!.Plan.Nodes[0].Label = "Unsaved";
        session.MarkPlanDirty(plan.Id);
        var sourceFiles = SnapshotFiles(sourceRepository.RootPath);
        var destinationPath = Path.Combine(_temporaryPath, "not-created");

        Assert.Throws<InvalidOperationException>(() => session.SaveFactoryAs(destinationPath));
        Assert.Throws<InvalidOperationException>(() => session.RetargetFactory(destinationPath, TestDefinitions.For(TargetGame)));

        Assert.False(Directory.Exists(destinationPath));
        Assert.Equal(sourceFiles, SnapshotFiles(sourceRepository.RootPath));

        session.SaveAll();
        var occupiedDestination = CreatePath("occupied-destination");
        var markerPath = Path.Combine(occupiedDestination, "keep.txt");
        File.WriteAllText(markerPath, "keep");

        Assert.Throws<InvalidOperationException>(() => session.SaveFactoryAs(occupiedDestination));
        Assert.Equal("keep", File.ReadAllText(markerPath));
        AssertNoStagingDirectories("occupied-destination");
    }

    [Fact]
    public void RetargetFailureDoesNotPublishAFactoryOrLeaveStagingArtifacts() {
        var missingPlanId = Guid.NewGuid();
        var sourceRepository = CreateRepository(
            "unavailable-source",
            SourceGame,
            [missingPlanId],
            missingPlanId,
            []
        );
        var session = WorkspaceSession.Open(sourceRepository);
        var sourceFiles = SnapshotFiles(sourceRepository.RootPath);
        var destinationPath = Path.Combine(_temporaryPath, "failed-retarget");

        Assert.Throws<InvalidOperationException>(() => session.RetargetFactory(destinationPath, TestDefinitions.For(TargetGame)));
        Assert.False(Directory.Exists(destinationPath));
        AssertNoStagingDirectories("failed-retarget");
        Assert.Equal(sourceFiles, SnapshotFiles(sourceRepository.RootPath));
    }

    public void Dispose() {
        if (Directory.Exists(_temporaryPath)) {
            Directory.Delete(_temporaryPath, true);
        }
    }

    private WorkspaceRepository CreateRepository(
        string directoryName,
        GameReference game,
        IReadOnlyList<Guid> planIds,
        Guid? selectedPlanId,
        IReadOnlyList<PlanViewportState> viewports
    ) {
        var repository = new WorkspaceRepository(CreatePath(directoryName));
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", game);

        foreach (var planId in planIds) {
            workspace.AddPlan(new Plan(planId, $"Plan {planId}", game));
        }

        repository.SaveTestManifest(workspace, selectedPlanId, viewports);

        return repository;
    }

    private string CreatePath(string name) {
        var path = Path.Combine(_temporaryPath, name);
        Directory.CreateDirectory(path);

        return path;
    }

    private void AssertNoStagingDirectories(string destinationName) {
        var matches = Directory.Exists(_temporaryPath)
            ? Directory.EnumerateDirectories(_temporaryPath, $".{destinationName}.*.staging").ToArray()
            : [];

        Assert.Empty(matches);
    }

    private static Dictionary<string, string> SnapshotFiles(string rootPath) {
        return Directory.EnumerateFiles(rootPath, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(rootPath, path), File.ReadAllText);
    }

    private static Plan CreatePlan(string name, GameReference game) {
        var output = new OutputPort(Guid.NewGuid(), "Output") { ValueLabel = "60/min" };
        var input = new InputPort(Guid.NewGuid(), "Input") { ValueLabel = "30/min" };
        var source = new RecipeNode(Guid.NewGuid(), "test-machine", "test-recipe", new Position(10, 20)) {
            Label = "Source", OutputPorts = [output] };
        var target = new RecipeNode(Guid.NewGuid(), "test-machine", "test-recipe", new Position(30, 40)) {
            Label = "Target", InputPorts = [input] };
        var plan = new Plan(Guid.NewGuid(), name, game);
        plan.ChangeIcon(new GameEntityPlanIcon {
            GameId = game.GameId, EntityKind = PlanIconEntityKind.Machine, EntityId = "test-machine"
        });
        plan.Nodes.AddRange([source, target]);
        plan.Connections.Add(new NodeConnection(source, output, target, input));
        plan.Groups.Add(new NodeGroup(Guid.NewGuid(), [source, target], "Process", NodeGroupColor.Teal));

        return plan;
    }

    private static void AssertEditorContentEqual(Plan expected, Plan actual) {
        Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.Icon, actual.Icon);
        Assert.Equal(expected.Nodes.Select(node => node.Id), actual.Nodes.Select(node => node.Id));
        Assert.Equal(
            expected.Nodes.SelectMany(node => node.InputPorts).Cast<InputPort>().Select(port => port.Id),
            actual.Nodes.SelectMany(node => node.InputPorts).Cast<InputPort>().Select(port => port.Id)
        );
        Assert.Equal(
            expected.Nodes.SelectMany(node => node.OutputPorts).Cast<OutputPort>().Select(port => port.Id),
            actual.Nodes.SelectMany(node => node.OutputPorts).Cast<OutputPort>().Select(port => port.Id)
        );
        Assert.Equal(expected.Connections.Count, actual.Connections.Count);
        Assert.Equal(expected.Groups.Select(group => group.Id), actual.Groups.Select(group => group.Id));
    }
}
