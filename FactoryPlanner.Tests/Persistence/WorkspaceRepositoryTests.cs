using System.Text.Json;
using FactoryPlanner.Models;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;

namespace FactoryPlanner.Tests.Persistence;

public sealed class WorkspaceRepositoryTests : IDisposable {
    private static readonly GameReference FactoryGame = new("sample-game", "1.0", "standard");
    private readonly List<string> _temporaryPaths = [];

    [Fact]
    public void WorkspaceRoundTripsAfterFolderRelocation() {
        var originalPath = CreateTemporaryPath();
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var available = CreatePlan("Available", FactoryGame);
        var missing = CreatePlan("Missing", FactoryGame);
        var trashed = CreatePlan("Trashed", FactoryGame);
        workspace.AddPlan(available);
        workspace.AddPlan(missing);

        var repository = new WorkspaceRepository(originalPath);
        repository.SavePlan(available);
        repository.SaveTrashedPlan(trashed);

        repository.SaveTestManifest(workspace, available.Id, [
            new PlanViewportState {
                PlanId = available.Id,
                PanX = 125.5,
                PanY = -42,
                Zoom = 1.75
            }
        ]);

        Assert.True(File.Exists(Path.Combine(originalPath, WorkspaceRepository.ManifestFileName)));

        Assert.True(File.Exists(Path.Combine(
            originalPath,
            WorkspaceRepository.PlansDirectoryName,
            $"{available.Id:D}.json"
        )));

        Assert.True(File.Exists(Path.Combine(
            originalPath,
            WorkspaceRepository.TrashDirectoryName,
            $"{trashed.Id:D}.json"
        )));

        var manifestJson = File.ReadAllText(
            Path.Combine(originalPath, WorkspaceRepository.ManifestFileName)
        );

        Assert.DoesNotContain(originalPath, manifestJson, StringComparison.Ordinal);

        var relocatedPath = CreateTemporaryPath();
        Directory.Delete(relocatedPath);
        Directory.Move(originalPath, relocatedPath);

        var restored = new WorkspaceRepository(relocatedPath).Load();

        Assert.Equal(workspace.Id, restored.Workspace.Id);
        Assert.Equal(workspace.Name, restored.Workspace.Name);
        Assert.Equal(workspace.Game, restored.Workspace.Game);
        Assert.Equal([available.Id, missing.Id], restored.ActivePlans.Select(result => result.PlanId));
        Assert.Equal([available.Id], restored.Workspace.Plans.Select(plan => plan.Id));
        Assert.Equal(available.Id, restored.SelectedPlanId);

        var viewport = Assert.Single(restored.PlanViewports);
        Assert.Equal(available.Id, viewport.PlanId);
        Assert.Equal(125.5, viewport.PanX);
        Assert.Equal(-42, viewport.PanY);
        Assert.Equal(1.75, viewport.Zoom);

        Assert.IsType<LoadedPlanResult>(restored.ActivePlans[0]);
        var unavailable = Assert.IsType<UnavailablePlanResult>(restored.ActivePlans[1]);
        Assert.Equal(missing.Id, unavailable.PlanId);
        Assert.Contains("missing", unavailable.Reason, StringComparison.OrdinalIgnoreCase);

        var restoredTrash = Assert.IsType<LoadedPlanResult>(Assert.Single(restored.TrashedPlans));
        Assert.Equal(trashed.Id, restoredTrash.Plan.Id);
    }

    [Fact]
    public void PartialPlanFailuresRetainReferencesAndDoNotBlockValidPlans() {
        var workspacePath = CreateTemporaryPath();
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var valid = CreatePlan("Valid", FactoryGame);

        var versionMismatch = CreatePlan(
            "Version mismatch",
            new GameReference("sample-game", "2.0", "standard")
        );

        var missing = CreatePlan("Missing", FactoryGame);
        var malformed = CreatePlan("Malformed", FactoryGame);

        var crossGameReference = CreatePlan("Cross-game reference", FactoryGame);

        foreach (var plan in new[] {
                     valid,
                     versionMismatch,
                     missing,
                     malformed,
                     crossGameReference
                 }) {
            workspace.AddPlan(plan);
        }

        var repository = new WorkspaceRepository(workspacePath);
        repository.SaveTestManifest(workspace, valid.Id, []);
        repository.SavePlan(valid);
        repository.SavePlan(versionMismatch);

        repository.SavePlan(new Plan(
            crossGameReference.Id,
            crossGameReference.Name,
            new GameReference("another-game", "1.0", "standard")
        ));

        File.WriteAllText(
            GetPlanPath(workspacePath, WorkspaceRepository.PlansDirectoryName, malformed.Id),
            "{ not valid json"
        );

        var restored = repository.Load();

        Assert.Equal(
            [
                valid.Id,
                versionMismatch.Id,
                missing.Id,
                malformed.Id,
                crossGameReference.Id
            ],
            restored.ActivePlans.Select(result => result.PlanId)
        );

        Assert.Equal([valid.Id, versionMismatch.Id], restored.Workspace.Plans.Select(plan => plan.Id));
        Assert.IsType<LoadedPlanResult>(restored.ActivePlans[0]);
        Assert.IsType<LoadedPlanResult>(restored.ActivePlans[1]);
        AssertUnavailable(restored.ActivePlans[2], missing.Id, "missing");
        var malformedResult = Assert.IsType<UnavailablePlanResult>(restored.ActivePlans[3]);
        Assert.Equal(malformed.Id, malformedResult.PlanId);
        Assert.NotEmpty(malformedResult.Reason);
        AssertUnavailable(restored.ActivePlans[4], crossGameReference.Id, "same game");
    }

    [Fact]
    public void TrashLoadReportsInvalidFilesWithoutBlockingValidFiles() {
        var workspacePath = CreateTemporaryPath();
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var valid = CreatePlan("Valid trash", FactoryGame);
        var malformedId = Guid.NewGuid();
        var repository = new WorkspaceRepository(workspacePath);
        repository.SaveTestManifest(workspace, null, []);
        repository.SaveTrashedPlan(valid);

        File.WriteAllText(
            GetPlanPath(workspacePath, WorkspaceRepository.TrashDirectoryName, malformedId),
            "[]"
        );

        var restored = repository.Load();

        Assert.Equal(2, restored.TrashedPlans.Count);

        Assert.Contains(
            restored.TrashedPlans,
            result => result is LoadedPlanResult loaded && loaded.Plan.Id == valid.Id
        );

        Assert.Contains(
            restored.TrashedPlans,
            result => result is UnavailablePlanResult unavailable
                      && unavailable.PlanId == malformedId
                      && unavailable.Reason.Length > 0
        );
    }

    [Fact]
    public void EmbeddedDefinitionMustMatchTheFactoryGame() {
        var workspacePath = CreateTemporaryPath();
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var repository = new WorkspaceRepository(workspacePath);
        repository.SaveTestManifest(
            workspace,
            null,
            [],
            TestDefinitions.For(new GameReference("sample-game", "9.9", "standard"))
        );

        var exception = Assert.Throws<InvalidDataException>(() => repository.Load());

        Assert.Contains("does not match", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingEmbeddedDefinitionIsRejected() {
        var workspacePath = CreateTemporaryPath();
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var repository = new WorkspaceRepository(workspacePath);
        repository.SaveTestManifest(workspace, null, []);
        File.Delete(Path.Combine(workspacePath, WorkspaceRepository.DefinitionFileName));

        Assert.Throws<InvalidDataException>(() => repository.Load());
    }

    [Fact]
    public void InvalidSavesDoNotReplaceExistingFiles() {
        var workspacePath = CreateTemporaryPath();
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var plan = CreatePlan("Plan", FactoryGame);
        workspace.AddPlan(plan);

        var repository = new WorkspaceRepository(workspacePath);
        repository.SaveTestManifest(workspace, plan.Id, []);
        repository.SavePlan(plan);

        var manifestPath = Path.Combine(workspacePath, WorkspaceRepository.ManifestFileName);
        var planPath = GetPlanPath(workspacePath, WorkspaceRepository.PlansDirectoryName, plan.Id);
        var originalManifest = File.ReadAllText(manifestPath);
        var originalPlan = File.ReadAllText(planPath);

        Assert.Throws<InvalidDataException>(() => repository.SaveTestManifest(
            workspace,
            Guid.NewGuid(),
            []
        ));

        var detached = new RecipeNode("test-machine", "test-recipe", default) {
            Label = "Detached",
            OutputPorts = [new OutputPort("Output")]
        };

        plan.Connections.Add(new NodeConnection(
            detached,
            detached.OutputPorts[0],
            plan.Nodes[1],
            plan.Nodes[1].InputPorts[0]
        ));

        Assert.Throws<InvalidDataException>(() => repository.SavePlan(plan));
        Assert.Equal(originalManifest, File.ReadAllText(manifestPath));
        Assert.Equal(originalPlan, File.ReadAllText(planPath));
        Assert.Empty(Directory.EnumerateFiles(workspacePath, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void MalformedAndUnsupportedManifestsAreRejected() {
        var workspacePath = CreateTemporaryPath();
        Directory.CreateDirectory(workspacePath);
        var manifestPath = Path.Combine(workspacePath, WorkspaceRepository.ManifestFileName);
        File.WriteAllText(manifestPath, "{ not valid json");

        var repository = new WorkspaceRepository(workspacePath);
        Assert.Throws<JsonException>(() => repository.Load());

        var document = new WorkspaceManifestDocument {
            SchemaVersion = WorkspaceManifestDocument.CurrentSchemaVersion + 1,
            Id = Guid.NewGuid(),
            Name = "Factory",
            Game = new GameReferenceDocument {
                GameId = FactoryGame.GameId,
                VersionId = FactoryGame.VersionId,
                VariantId = FactoryGame.VariantId
            },
            Definition = new DefinitionSourceDocument {
                RepositoryId = "repository",
                RepositoryUrl = "file:///index.json",
                Revision = 1,
                Sha256 = "hash",
                GameName = "Game",
                VersionName = "1.0",
                VariantName = "Standard"
            }
        };

        Assert.Throws<NotSupportedException>(() => WorkspaceManifestSerializer.FromDocument(document));
    }

    [Fact]
    public void ManifestRejectsInvalidSessionReferencesAndViewportValues() {
        var planId = Guid.NewGuid();
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        workspace.AddPlan(CreatePlan(planId, "Plan", FactoryGame));

        Assert.Throws<InvalidDataException>(() => WorkspaceManifestSerializer.ToDocument(
            workspace,
            TestDefinitions.For(FactoryGame).Source,
            Guid.NewGuid(),
            []
        ));

        Assert.Throws<InvalidDataException>(() => WorkspaceManifestSerializer.ToDocument(
            workspace,
            TestDefinitions.For(FactoryGame).Source,
            planId,
            [
                new PlanViewportState {
                    PlanId = planId,
                    PanX = 0,
                    PanY = 0,
                    Zoom = 0
                }
            ]
        ));

        Assert.Throws<InvalidDataException>(() => WorkspaceManifestSerializer.ToDocument(
            workspace,
            TestDefinitions.For(FactoryGame).Source,
            planId,
            [
                new PlanViewportState {
                    PlanId = Guid.NewGuid(),
                    PanX = 0,
                    PanY = 0,
                    Zoom = 1
                }
            ]
        ));
    }

    public void Dispose() {
        foreach (var path in _temporaryPaths.Distinct()) {
            if (Directory.Exists(path)) {
                Directory.Delete(path, true);
            }
        }
    }

    private string CreateTemporaryPath() {
        var path = Path.Combine(Path.GetTempPath(), $"factory-planner-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        _temporaryPaths.Add(path);

        return path;
    }

    private static Plan CreatePlan(string name, GameReference game) {
        return CreatePlan(Guid.NewGuid(), name, game);
    }

    private static Plan CreatePlan(Guid id, string name, GameReference game) {
        var source = new RecipeNode("test-machine", "test-recipe", new Position(10, 20)) {
            Label = "Source",
            OutputPorts = [new OutputPort("Output")]
        };

        var target = new RecipeNode("test-machine", "test-recipe", new Position(30, 40)) {
            Label = "Target",
            InputPorts = [new InputPort("Input")]
        };

        var plan = new Plan(id, name, game);
        plan.Nodes.AddRange([source, target]);

        plan.Connections.Add(new NodeConnection(
            source,
            source.OutputPorts[0],
            target,
            target.InputPorts[0]
        ));

        return plan;
    }

    private static string GetPlanPath(string workspacePath, string directoryName, Guid planId) {
        return Path.Combine(workspacePath, directoryName, $"{planId:D}.json");
    }

    private static void AssertUnavailable(PlanLoadResult result, Guid planId, string reasonFragment) {
        var unavailable = Assert.IsType<UnavailablePlanResult>(result);
        Assert.Equal(planId, unavailable.PlanId);
        Assert.Contains(reasonFragment, unavailable.Reason, StringComparison.OrdinalIgnoreCase);
    }
}
