using FactoryPlanner.Models;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;

namespace FactoryPlanner.Tests.Sessions;

public sealed class PlanTransferTests : IDisposable {
    private static readonly GameReference FactoryGame = new("sample-game", "1.0", "standard");
    private static readonly GameReference MismatchedGame = new("sample-game", "2.0", "standard");
    private static readonly GameReference OtherGame = new("other-game", "1.0", "standard");

    private readonly List<string> _temporaryPaths = [];

    [Fact]
    public void ExportRequiresSavedContentAndWritesTheVersionedPlanDocument() {
        var plan = CreatePlan("Exported", FactoryGame);
        var (_, session) = CreateSession("destination", FactoryGame, plan);
        var exportPath = Path.Combine(CreateTemporaryPath("export"), "plan.json");
        File.WriteAllText(exportPath, "unchanged");

        var planSession = GetSession(session, plan.Id);
        planSession.Plan.Nodes[0].Label = "Working content";
        session.MarkPlanDirty(plan.Id);

        Assert.Throws<InvalidOperationException>(() => session.ExportPlan(plan.Id, exportPath));
        Assert.Equal("unchanged", File.ReadAllText(exportPath));

        session.SavePlan(plan.Id);
        session.ExportPlan(plan.Id, exportPath);

        Assert.Equal(PlanDocumentSerializer.Serialize(planSession.Plan), File.ReadAllText(exportPath));
        Assert.Equal(
            PlanDocument.CurrentSchemaVersion,
            PlanDocumentSerializer.ToDocument(PlanDocumentSerializer.Deserialize(File.ReadAllText(exportPath))).SchemaVersion
        );
    }

    [Fact]
    public void IndividualImportAssignsANewPlanIdAndPreservesCompleteEditorContent() {
        var source = CreatePlan("Imported", FactoryGame);
        var sourcePath = Path.Combine(CreateTemporaryPath("individual-source"), "source.json");
        File.WriteAllText(sourcePath, PlanDocumentSerializer.Serialize(source));
        var sourceContents = File.ReadAllText(sourcePath);
        var (repository, session) = CreateSession("individual-destination", FactoryGame);

        var preview = session.InspectPlanImport(sourcePath);
        var imported = session.ImportPlan(sourcePath, false);

        Assert.Equal(source.Id, preview.SourcePlanId);
        Assert.False(preview.IsMismatched);
        Assert.NotEqual(source.Id, imported.Plan.Id);
        AssertPlanContentPreserved(source, imported.Plan);
        Assert.Equal(imported.Plan.Id, session.SelectedPlanId);
        Assert.Equal(sourceContents, File.ReadAllText(sourcePath));

        var reopened = WorkspaceSession.Open(repository);
        AssertPlanContentPreserved(source, GetSession(reopened, imported.Plan.Id).Plan);
    }

    [Fact]
    public void RejectedAndInvalidIndividualImportsLeaveTheDestinationUnchanged() {
        var existing = CreatePlan("Existing", FactoryGame);
        var (repository, session) = CreateSession("rejected-destination", FactoryGame, existing);
        var beforeManifest = ReadManifest(repository.RootPath);
        var beforePlanFiles = SnapshotPlanFiles(repository.RootPath);

        var mismatchedPath = WritePlanFile("mismatched", CreatePlan("Mismatched", MismatchedGame));
        var crossGamePath = WritePlanFile("cross-game", CreatePlan("Cross game", OtherGame));
        var malformedPath = Path.Combine(CreateTemporaryPath("malformed"), "plan.json");
        File.WriteAllText(malformedPath, "{ not valid json");

        var mismatchPreview = session.InspectPlanImport(mismatchedPath);
        Assert.True(mismatchPreview.IsMismatched);
        Assert.Throws<InvalidOperationException>(() => session.ImportPlan(mismatchedPath, false));
        Assert.Throws<InvalidDataException>(() => session.InspectPlanImport(crossGamePath));
        Assert.ThrowsAny<Exception>(() => session.InspectPlanImport(malformedPath));

        Assert.Equal([existing.Id], session.PlanEntries.Select(entry => entry.PlanId));
        Assert.Equal(beforeManifest, ReadManifest(repository.RootPath));
        Assert.Equal(beforePlanFiles, SnapshotPlanFiles(repository.RootPath));

        var imported = session.ImportPlan(mismatchedPath, true);
        Assert.Equal(MismatchedGame, imported.Plan.Game);
        Assert.True(session.IsPlanMismatched(imported.Plan));
    }

    [Fact]
    public void ImportFromFactoryImportsSelectedPlansTogetherWithoutChangingTheSource() {
        var first = CreatePlan("First", FactoryGame);
        var second = CreatePlan("Second", MismatchedGame);
        var ignored = CreatePlan("Ignored", FactoryGame);
        var (sourceRepository, _) = CreateSession("source-factory", FactoryGame, first, second, ignored);
        var sourceFiles = SnapshotAllJsonFiles(sourceRepository.RootPath);
        var (destinationRepository, destination) = CreateSession("multi-destination", FactoryGame);

        var preview = destination.InspectFactoryImport(sourceRepository.RootPath);
        Assert.Equal([first.Id, second.Id, ignored.Id], preview.Plans.Select(plan => plan.SourcePlanId));

        var imported = destination.ImportPlansFromFactory(
            sourceRepository.RootPath,
            [first.Id, second.Id],
            true
        );

        Assert.Equal(2, imported.Count);
        Assert.All(imported, plan => Assert.DoesNotContain(plan.Plan.Id, new[] { first.Id, second.Id }));
        AssertPlanContentPreserved(first, imported[0].Plan);
        AssertPlanContentPreserved(second, imported[1].Plan);
        Assert.Equal(sourceFiles, SnapshotAllJsonFiles(sourceRepository.RootPath));
        Assert.Equal(2, WorkspaceSession.Open(destinationRepository).PlanEntries.Count);
    }

    [Fact]
    public void ImportFromFactoryFailuresDoNotPartiallyChangeTheDestination() {
        var matching = CreatePlan("Matching", FactoryGame);
        var mismatched = CreatePlan("Mismatched", MismatchedGame);
        var (sourceRepository, _) = CreateSession("failure-source", FactoryGame, matching, mismatched);
        var existing = CreatePlan("Existing", FactoryGame);
        var (destinationRepository, destination) = CreateSession("failure-destination", FactoryGame, existing);
        var beforeManifest = ReadManifest(destinationRepository.RootPath);
        var beforePlanFiles = SnapshotPlanFiles(destinationRepository.RootPath);

        Assert.Throws<InvalidOperationException>(() => destination.ImportPlansFromFactory(
            sourceRepository.RootPath,
            [matching.Id, mismatched.Id],
            false
        ));

        File.Delete(GetPlanPath(sourceRepository.RootPath, mismatched.Id));

        var unavailable = Assert.Throws<InvalidDataException>(() => destination.ImportPlansFromFactory(
            sourceRepository.RootPath,
            [matching.Id, mismatched.Id],
            true
        ));

        Assert.Contains("unavailable", unavailable.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Throws<InvalidOperationException>(() => destination.InspectFactoryImport(destination.RootPath));
        Assert.Equal([existing.Id], destination.PlanEntries.Select(entry => entry.PlanId));
        Assert.Equal(beforeManifest, ReadManifest(destinationRepository.RootPath));
        Assert.Equal(beforePlanFiles, SnapshotPlanFiles(destinationRepository.RootPath));
    }

    [Fact]
    public void FailedManifestCommitRemovesStagedImportsAndRestoresSessionState() {
        var source = CreatePlan("Source", FactoryGame);
        var sourcePath = WritePlanFile("rollback-source", source);
        var existing = CreatePlan("Existing", FactoryGame);
        var (repository, session) = CreateSession("rollback-destination", FactoryGame, existing);
        var manifestPath = Path.Combine(repository.RootPath, WorkspaceRepository.ManifestFileName);
        File.Delete(manifestPath);
        Directory.CreateDirectory(manifestPath);

        Assert.ThrowsAny<IOException>(() => session.ImportPlan(sourcePath, false));

        Assert.Equal([existing.Id], session.PlanEntries.Select(entry => entry.PlanId));
        Assert.Equal(existing.Id, session.SelectedPlanId);
        Assert.Equal([existing.Id], SnapshotPlanFiles(repository.RootPath).Keys.Select(Guid.Parse));
    }

    public void Dispose() {
        foreach (var path in _temporaryPaths.Distinct()) {
            if (Directory.Exists(path)) {
                Directory.Delete(path, true);
            }
        }
    }

    private (WorkspaceRepository Repository, WorkspaceSession Session) CreateSession(
        string pathName,
        GameReference game,
        params Plan[] plans
    ) {
        var workspace = new FactoryWorkspace(Guid.NewGuid(), pathName, game);

        foreach (var plan in plans) {
            workspace.AddPlan(plan);
        }

        var repository = new WorkspaceRepository(CreateTemporaryPath(pathName));
        var definition = TestDefinitions.For(game);

        repository.Create(workspace, definition);

        foreach (var plan in plans) {
            repository.SavePlan(plan);
        }

        repository.SaveTestManifest(workspace, plans.FirstOrDefault()?.Id, []);

        return (repository, WorkspaceSession.Open(repository));
    }

    private string WritePlanFile(string pathName, Plan plan) {
        var path = Path.Combine(CreateTemporaryPath(pathName), "plan.json");
        File.WriteAllText(path, PlanDocumentSerializer.Serialize(plan));

        return path;
    }

    private string CreateTemporaryPath(string name) {
        var path = Path.Combine(Path.GetTempPath(), $"factory-planner-transfer-{name}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        _temporaryPaths.Add(path);

        return path;
    }

    private static Plan CreatePlan(string name, GameReference game) {
        var output = new OutputPort(Guid.NewGuid(), "Output") {
            IconId = "output-icon",
            ValueLabel = "60/min"
        };

        var input = new InputPort(Guid.NewGuid(), "Input") {
            IconId = "input-icon",
            ValueLabel = "30/min"
        };

        var sourceNode = new RecipeNode(Guid.NewGuid(), "test-machine", "test-recipe", new Position(10, 20)) {
            Label = "Source",
            IconId = "source-icon",
            OutputPorts = [output]
        };

        var targetNode = new RecipeNode(Guid.NewGuid(), "test-machine", "test-recipe", new Position(30, 40)) {
            Label = "Target",
            InputPorts = [input]
        };

        var plan = new Plan(Guid.NewGuid(), name, game);
        plan.ChangeIcon(new GameEntityPlanIcon {
            GameId = game.GameId, EntityKind = PlanIconEntityKind.Recipe, EntityId = "test-recipe"
        });
        plan.Nodes.AddRange([sourceNode, targetNode]);
        plan.Connections.Add(new NodeConnection(sourceNode, output, targetNode, input));
        plan.Groups.Add(new NodeGroup(Guid.NewGuid(), [sourceNode, targetNode], "Process", NodeGroupColor.Teal));

        return plan;
    }

    private static void AssertPlanContentPreserved(Plan expected, Plan actual) {
        Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.Icon, actual.Icon);
        Assert.Equal(expected.Game, actual.Game);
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
        Assert.Equal(expected.Groups[0].Nodes.Select(node => node.Id), actual.Groups[0].Nodes.Select(node => node.Id));
    }

    private static PlanSession GetSession(WorkspaceSession session, Guid planId) {
        return session.PlanEntries
            .OfType<AvailablePlanEntry>()
            .Single(entry => entry.PlanId == planId)
            .Session;
    }

    private static string ReadManifest(string rootPath) {
        return File.ReadAllText(Path.Combine(rootPath, WorkspaceRepository.ManifestFileName));
    }

    private static Dictionary<string, string> SnapshotPlanFiles(string rootPath) {
        var plansPath = Path.Combine(rootPath, WorkspaceRepository.PlansDirectoryName);

        return Directory.EnumerateFiles(plansPath, "*.json")
            .ToDictionary(path => Path.GetFileNameWithoutExtension(path), File.ReadAllText);
    }

    private static Dictionary<string, string> SnapshotAllJsonFiles(string rootPath) {
        return Directory.EnumerateFiles(rootPath, "*.json", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(rootPath, path), File.ReadAllText);
    }

    private static string GetPlanPath(string rootPath, Guid planId) {
        return Path.Combine(rootPath, WorkspaceRepository.PlansDirectoryName, $"{planId:D}.json");
    }
}
