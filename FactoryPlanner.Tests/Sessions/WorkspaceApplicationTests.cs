using FactoryPlanner.Calculation;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.Models.Ports;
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
        var application = new WorkspaceApplication(TestDefinitions.Source);

        var session = application.CreateFactory(path, "Factory", FactoryGame);

        Assert.Same(session, application.ActiveWorkspace);
        Assert.Equal(Path.GetFullPath(path), new WorkspaceRepository(path).RootPath);
        Assert.True(File.Exists(Path.Combine(path, WorkspaceRepository.ManifestFileName)));
        Assert.Equal("Factory", session.Workspace.Name);
        Assert.Empty(session.PlanEntries);
    }

    [Fact]
    public async Task EmbeddedIconsCanBeLoadedByTheLocationTheDefinitionNames() {
        var path = CreateTemporaryPath();
        var svg = new DefinitionIcon(IconFormat.Svg, "<svg/>"u8.ToArray());
        var png = new DefinitionIcon(IconFormat.Png, [0x89, 0x50, 0x4E, 0x47]);
        var definition = TestDefinitions.For(
            FactoryGame,
            icons: new Dictionary<string, DefinitionIcon> { ["icons/ore.svg"] = svg, ["icons/plate.png"] = png }
        );
        var application = new WorkspaceApplication(new InMemoryGameDefinitionSource([definition]));

        var session = await application.CreateFactoryAsync(path, "Factory", InMemoryGameDefinitionSource.OfferingOf(definition));

        Assert.Equal(svg.Format, session.LoadIcon("icons/ore.svg")?.Format);
        Assert.Equal(svg.Content, session.LoadIcon("icons/ore.svg")?.Content);
        Assert.Equal(png.Format, session.LoadIcon("icons/plate.png")?.Format);
        Assert.Equal(png.Content, session.LoadIcon("icons/plate.png")?.Content);
        Assert.Null(session.LoadIcon("icons/missing.png"));
    }

    [Fact]
    public async Task CreateFactoryEmbedsTheDefinitionAndItsIcons() {
        var path = CreateTemporaryPath();
        var icon = new DefinitionIcon(IconFormat.Svg, "<svg/>"u8.ToArray());
        var definition = TestDefinitions.For(
            FactoryGame,
            icons: new Dictionary<string, DefinitionIcon> { ["icons/ore.svg"] = icon }
        );
        var application = new WorkspaceApplication(new InMemoryGameDefinitionSource([definition]));

        var session = await application.CreateFactoryAsync(path, "Factory", InMemoryGameDefinitionSource.OfferingOf(definition));

        Assert.Equal(definition.Bundle.Content, File.ReadAllBytes(Path.Combine(path, WorkspaceRepository.DefinitionFileName)));
        Assert.Equal(
            icon.Content,
            File.ReadAllBytes(Path.Combine(path, WorkspaceRepository.IconsDirectoryName, EmbeddedIcons.FileName("icons/ore.svg", IconFormat.Svg)))
        );
        Assert.Equal(definition.Source, session.Definition);

        var reopened = new WorkspaceRepository(path).Load();

        Assert.Equal(definition.Source, reopened.Definition);
    }

    [Fact]
    public async Task CreateFactoryFailsWhenTheGameIsNotInTheRepository() {
        var path = CreateTemporaryPath();
        var application = new WorkspaceApplication(TestDefinitions.Source);

        await Assert.ThrowsAsync<NotSupportedException>(() => application.CreateFactoryAsync(
            path,
            "Factory",
            InMemoryGameDefinitionSource.OfferingOf(TestDefinitions.For(new GameReference("missing-game", "1.0", "standard")))
        ));

        Assert.Empty(Directory.EnumerateFileSystemEntries(path));
        Assert.Null(application.ActiveWorkspace);
    }

    [Fact]
    public void CreateFactoryRejectsANonEmptyFolderWithoutChangingTheActiveWorkspace() {
        var activePath = CreateTemporaryPath();
        var nonEmptyPath = CreateTemporaryPath();
        File.WriteAllText(Path.Combine(nonEmptyPath, "existing.txt"), "content");

        var application = new WorkspaceApplication(TestDefinitions.Source);
        var active = application.CreateFactory(activePath, "Active", FactoryGame);

        Assert.Throws<InvalidOperationException>(() =>
            application.CreateFactory(nonEmptyPath, "Rejected", FactoryGame)
        );

        Assert.Same(active, application.ActiveWorkspace);
        Assert.False(File.Exists(Path.Combine(nonEmptyPath, WorkspaceRepository.ManifestFileName)));
    }

    [Fact]
    public void OnlyNewOrEmptyFoldersAreAvailableForAFactory() {
        var emptyPath = CreateTemporaryPath();
        var nonEmptyPath = CreateTemporaryPath();
        File.WriteAllText(Path.Combine(nonEmptyPath, "existing.txt"), "content");
        var application = new WorkspaceApplication(TestDefinitions.Source);

        Assert.True(application.IsFactoryLocationAvailable(emptyPath));
        Assert.True(application.IsFactoryLocationAvailable(Path.Combine(emptyPath, "missing")));
        Assert.False(application.IsFactoryLocationAvailable(nonEmptyPath));
        Assert.Null(application.ActiveWorkspace);
    }

    [Fact]
    public async Task OpenFailureDoesNotReplaceTheActiveWorkspace() {
        var activePath = CreateTemporaryPath();
        var invalidPath = CreateTemporaryPath();
        var application = new WorkspaceApplication(TestDefinitions.Source);
        var active = application.CreateFactory(activePath, "Active", FactoryGame);

        await Assert.ThrowsAsync<FileNotFoundException>(() => application.OpenFactoryAsync(invalidPath));
        Assert.Same(active, application.ActiveWorkspace);
    }

    [Fact]
    public async Task OpenFactoryRestoresTheSelectedPlanAndViewport() {
        var path = CreateTemporaryPath();
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var plan = new Plan(Guid.NewGuid(), "Plan", FactoryGame);
        workspace.AddPlan(plan);

        var repository = new WorkspaceRepository(path);
        repository.SavePlan(plan);

        repository.SaveTestManifest(workspace, plan.Id, [
            new PlanViewportState {
                PlanId = plan.Id,
                PanX = 80,
                PanY = -30,
                Zoom = 1.5
            }
        ]);

        var application = new WorkspaceApplication(TestDefinitions.Source);
        var session = await application.OpenFactoryAsync(path);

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
        workspace.AddPlan(new Plan(Guid.NewGuid(), "First", FactoryGame));
        workspace.AddPlan(new Plan(Guid.NewGuid(), "Second", FactoryGame));
        new WorkspaceRepository(path).SaveTestManifest(workspace, null, []);
        var application = new WorkspaceApplication(TestDefinitions.Source);

        var inspection = Assert.IsType<AvailableFactoryLocation>(
            application.InspectFactory(path)
        );

        Assert.Equal("Inspected", inspection.Name);
        Assert.Equal(FactoryGame, inspection.Metadata.Game);
        Assert.Equal(2, inspection.PlanCount);
        Assert.Null(application.ActiveWorkspace);
    }

    [Fact]
    public void LoadFactoryPreviewReadsPlanNamesAndTheSelectedPlanGraph() {
        var path = CreateTemporaryPath();
        var application = new WorkspaceApplication(TestDefinitions.Source);
        var session = application.CreateFactory(path, "Preview", FactoryGame);
        var first = session.CreateDraft("First");
        var second = session.CreateDraft("Second");
        var source = new RecipeNode("test-machine", "test-recipe", new Position(10, 20)) {
            Label = "Source", OutputPorts = [new OutputPort("Out")] };
        var target = new RecipeNode("test-machine", "test-recipe", new Position(50, 20)) {
            Label = "Target", InputPorts = [new InputPort("In")] };
        second.Plan.Nodes.AddRange([source, target]);
        second.Plan.Connections.Add(new NodeConnection(source, source.OutputPorts[0], target, target.InputPorts[0]));
        session.SelectPlan(second.Plan.Id);
        session.SaveAll();
        application.CloseFactory(UnsavedChangesChoice.Discard);

        var preview = application.LoadFactoryPreview(path);

        Assert.Equal(["First", "Second"], preview.PlanNames);
        Assert.Equal([new PreviewNode(10, 20), new PreviewNode(50, 20)], preview.SelectedPlan!.Nodes);
        Assert.Equal(new PreviewConnection(0, 1), Assert.Single(preview.SelectedPlan.Connections));
        Assert.NotEqual(first.Plan.Id, second.Plan.Id);
    }

    [Fact]
    public void LoadFactoryPreviewSkipsUnreadablePlansAndMissingFolders() {
        var path = CreateTemporaryPath();
        var application = new WorkspaceApplication(TestDefinitions.Source);
        var session = application.CreateFactory(path, "Preview", FactoryGame);
        var broken = session.CreateDraft("Broken");
        session.CreateDraft("Good");
        session.SaveAll();
        application.CloseFactory(UnsavedChangesChoice.Discard);
        File.WriteAllText(
            Path.Combine(path, WorkspaceRepository.PlansDirectoryName, $"{broken.Plan.Id}.json"),
            "{ not json"
        );

        var preview = application.LoadFactoryPreview(path);

        Assert.Equal(["Good"], preview.PlanNames);
        Assert.NotNull(preview.SelectedPlan);
        Assert.Same(FactoryPreview.Empty, application.LoadFactoryPreview(Path.Combine(path, "missing")));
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

        new WorkspaceRepository(unsupportedPath).SaveTestManifest(
            unsupportedWorkspace,
            null,
            [],
            TestDefinitions.For(FactoryGame)
        );

        var application = new WorkspaceApplication(TestDefinitions.Source);

        var missing = Assert.IsType<UnavailableFactoryLocation>(
            application.InspectFactory(missingPath)
        );

        var unsupported = Assert.IsType<UnavailableFactoryLocation>(
            application.InspectFactory(unsupportedPath)
        );

        Assert.Contains("missing", missing.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("The embedded definition does not match the factory game.", unsupported.Reason);
        Assert.Null(application.ActiveWorkspace);
    }

    [Fact]
    public async Task SwitchFactoryLoadsTheDestinationBeforeDiscardingTheCurrentWorkspace() {
        var activePath = CreateTemporaryPath();
        var invalidPath = CreateTemporaryPath();
        var application = new WorkspaceApplication(TestDefinitions.Source);
        var active = application.CreateFactory(activePath, "Active", FactoryGame);
        var draft = active.CreateDraft("Draft");

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            application.SwitchFactoryAsync(invalidPath, UnsavedChangesChoice.Discard)
        );

        Assert.Same(active, application.ActiveWorkspace);
        Assert.Same(draft, active.SelectedPlan);
        Assert.True(active.HasUnsavedChanges);
    }

    [Fact]
    public async Task SwitchFactoryAppliesSaveDiscardAndCancelChoices() {
        var saveSourcePath = CreateTemporaryPath();
        var saveDestinationPath = CreateStoredFactory("Save Destination");
        var saveApplication = new WorkspaceApplication(TestDefinitions.Source);
        var saveSource = saveApplication.CreateFactory(saveSourcePath, "Save Source", FactoryGame);
        var savedDraft = saveSource.CreateDraft("Saved Draft");

        Assert.Null(await saveApplication.SwitchFactoryAsync(saveDestinationPath, UnsavedChangesChoice.Cancel));
        Assert.Same(saveSource, saveApplication.ActiveWorkspace);

        var saveDestination = await saveApplication.SwitchFactoryAsync(
            saveDestinationPath,
            UnsavedChangesChoice.Save
        );

        Assert.Same(saveDestination, saveApplication.ActiveWorkspace);
        Assert.Equal("Save Destination", saveDestination!.Workspace.Name);
        Assert.IsType<LoadedPlanResult>(
            new WorkspaceRepository(saveSourcePath).LoadPlan(
                savedDraft.Plan.Id,
                FactoryGame
            )
        );

        var discardSourcePath = CreateTemporaryPath();
        var discardDestinationPath = CreateStoredFactory("Discard Destination");
        var discardApplication = new WorkspaceApplication(TestDefinitions.Source);
        var discardSource = discardApplication.CreateFactory(
            discardSourcePath,
            "Discard Source",
            FactoryGame
        );
        discardSource.CreateDraft("Discarded Draft");

        var discardDestination = await discardApplication.SwitchFactoryAsync(
            discardDestinationPath,
            UnsavedChangesChoice.Discard
        );

        Assert.Same(discardDestination, discardApplication.ActiveWorkspace);
        Assert.Equal("Discard Destination", discardDestination!.Workspace.Name);
        Assert.False(discardSource.HasUnsavedChanges);
        Assert.Empty(discardSource.PlanEntries);
    }

    [Fact]
    public async Task SwitchFactoryKeepsTheCurrentWorkspaceWhenSavingFails() {
        var activePath = CreateTemporaryPath();
        var destinationPath = CreateStoredFactory("Destination");
        var application = new WorkspaceApplication(TestDefinitions.Source);
        var active = application.CreateFactory(activePath, "Active", FactoryGame);
        active.CreateDraft("Draft");

        Directory.Delete(activePath, true);
        File.WriteAllText(activePath, "blocks workspace writes");

        await Assert.ThrowsAnyAsync<IOException>(() =>
            application.SwitchFactoryAsync(destinationPath, UnsavedChangesChoice.Save)
        );

        Assert.Same(active, application.ActiveWorkspace);
        Assert.True(active.HasUnsavedChanges);
    }

    [Fact]
    public async Task SwitchFactoryReusesTheCurrentSessionForTheSameFolder() {
        var path = CreateTemporaryPath();
        var application = new WorkspaceApplication(TestDefinitions.Source);
        var active = application.CreateFactory(path, "Factory", FactoryGame);
        var draft = active.CreateDraft("Draft");

        var switched = await application.SwitchFactoryAsync(path, UnsavedChangesChoice.Save);

        Assert.Same(active, switched);
        Assert.Same(active, application.ActiveWorkspace);
        Assert.False(active.HasUnsavedChanges);
        Assert.IsType<LoadedPlanResult>(
            new WorkspaceRepository(path).LoadPlan(draft.Plan.Id, FactoryGame)
        );
    }

    [Fact]
    public async Task OpenFactoryCannotBypassSwitchingWhileAFactoryIsActive() {
        var activePath = CreateTemporaryPath();
        var destinationPath = CreateStoredFactory("Destination");
        var application = new WorkspaceApplication(TestDefinitions.Source);
        var active = application.CreateFactory(activePath, "Active", FactoryGame);

        await Assert.ThrowsAsync<InvalidOperationException>(() => application.OpenFactoryAsync(destinationPath));

        Assert.Same(active, application.ActiveWorkspace);
    }

    [Fact]
    public void CloseFactoryAppliesTheUnsavedChoice() {
        var path = CreateTemporaryPath();
        var application = new WorkspaceApplication(TestDefinitions.Source);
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

    [Fact]
    public async Task CheckDefinitionUpdateReturnsNullWhenTheFactoryIsCurrent() {
        var application = new WorkspaceApplication(new InMemoryGameDefinitionSource([TestDefinitions.For(FactoryGame)]));
        var session = application.CreateFactory(CreateTemporaryPath(), "Factory", FactoryGame);

        Assert.Null(await application.CheckDefinitionUpdateAsync(session));
    }

    [Fact]
    public async Task ApplyDefinitionUpdateReplacesTheDefinitionIconsAndManifestInPlace() {
        var path = CreateTemporaryPath();
        var oldIcon = new DefinitionIcon(IconFormat.Svg, "<svg id=\"old\"/>"u8.ToArray());
        var newIcon = new DefinitionIcon(IconFormat.Svg, "<svg id=\"new\"/>"u8.ToArray());
        var definitions = new List<DownloadedDefinition> {
            TestDefinitions.For(FactoryGame, icons: new Dictionary<string, DefinitionIcon> { ["icons/old.svg"] = oldIcon })
        };
        var application = new WorkspaceApplication(new InMemoryGameDefinitionSource(definitions));
        var session = application.CreateFactory(path, "Factory", FactoryGame);
        var plan = session.CreateDraft("Plan");
        session.SaveAll();
        var latest = TestDefinitions.For(
            FactoryGame,
            revision: 2,
            icons: new Dictionary<string, DefinitionIcon> { ["icons/new.svg"] = newIcon }
        );
        definitions[0] = latest;

        var update = await application.CheckDefinitionUpdateAsync(session);

        Assert.NotNull(update);
        Assert.Equal(1, update.CurrentRevision);
        Assert.Equal(2, update.Target.Source.Revision);

        session.ApplyDefinitionUpdate(update);

        Assert.Equal(latest.Source, session.Definition);
        Assert.Equal(latest.Bundle.Content, File.ReadAllBytes(Path.Combine(path, WorkspaceRepository.DefinitionFileName)));
        var iconFiles = Directory.GetFiles(Path.Combine(path, WorkspaceRepository.IconsDirectoryName)).Select(Path.GetFileName);
        Assert.Equal([EmbeddedIcons.FileName("icons/new.svg", IconFormat.Svg)], iconFiles);
        Assert.Equal(latest.Source, new WorkspaceRepository(path).Load().Definition);
        Assert.Equal(
            new[] { WorkspaceRepository.DefinitionFileName, WorkspaceRepository.IconsDirectoryName, WorkspaceRepository.ManifestFileName, WorkspaceRepository.PlansDirectoryName, WorkspaceRepository.TrashDirectoryName }.Order(),
            Directory.GetFileSystemEntries(path).Select(Path.GetFileName).Order()
        );
        Assert.Contains(session.PlanEntries, entry => entry.PlanId == plan.Plan.Id);
    }

    [Fact]
    public async Task DefinitionUpdateReplacesCalculationServiceAndUsesTheNewRecipeRates() {
        var original = TestDefinitions.For(FactoryGame);
        var definitions = new List<DownloadedDefinition> { original };
        var application = new WorkspaceApplication(new InMemoryGameDefinitionSource(definitions));
        var session = application.CreateFactory(CreateTemporaryPath(), "Factory", FactoryGame);
        var plan = session.CreateDraft("Production").Plan;
        var recipe = new RecipeNode("smelter", "smelt", default);
        session.Recipes.ChangeRecipe(recipe, session.Recipes.Choices.Single(choice => choice.RecipeId == "smelt"));
        var target = new TargetNode("ore", 1, default);
        plan.Nodes.AddRange([recipe, target]);
        plan.Connections.Add(new NodeConnection(recipe, recipe.OutputPorts[0], target, target.InputPorts[0]));
        var previous = session.Calculations;
        var before = previous.Calculate(previous.Capture(plan));
        Assert.Equal(PlanCalculationStatus.Optimal, before.Status);
        Assert.Equal(2m, before.MachineCounts[recipe.Id]);

        var json = System.Text.Encoding.UTF8.GetString(original.Bundle.Content)
            .Replace("\"revision\":1", "\"revision\":2")
            .Replace("\"duration\":2", "\"duration\":4");
        definitions[0] = TestDefinitions.FromJson(FactoryGame, json, revision: 2);
        var update = await application.CheckDefinitionUpdateAsync(session);
        Assert.NotNull(update);
        session.ApplyDefinitionUpdate(update);

        Assert.NotSame(previous, session.Calculations);
        var after = session.Calculations.Calculate(session.Calculations.Capture(plan));
        Assert.Equal(PlanCalculationStatus.Optimal, after.Status);
        Assert.Equal(4m, after.MachineCounts[recipe.Id]);
    }

    [Fact]
    public void DefinitionUpdateNotifiesWhenManifestPersistenceFails() {
        var path = CreateTemporaryPath();
        var application = new WorkspaceApplication(TestDefinitions.Source);
        var session = application.CreateFactory(path, "Factory", FactoryGame);
        var latest = TestDefinitions.For(FactoryGame, revision: 2);
        var update = session.PrepareDefinitionUpdate(latest);
        Assert.NotNull(update);

        var previous = session.Calculations;
        var originalManifest = File.ReadAllBytes(Path.Combine(path, WorkspaceRepository.ManifestFileName));
        var notifications = 0;
        session.DefinitionChanged += () => {
            notifications++;
            Assert.NotSame(previous, session.Calculations);
            Assert.IsType<PlanCalculationService>(session.Calculations);
            Assert.Equal(latest.Source, session.Definition);
        };

        var plansPath = Path.Combine(path, WorkspaceRepository.PlansDirectoryName);
        Directory.Delete(plansPath);
        File.WriteAllText(plansPath, "blocks manifest persistence");

        Assert.ThrowsAny<IOException>(() => session.ApplyDefinitionUpdate(update));

        Assert.Equal(1, notifications);
        Assert.NotSame(previous, session.Calculations);
        Assert.Equal(latest.Source, session.Definition);
        Assert.Equal(latest.Bundle.Content,
            File.ReadAllBytes(Path.Combine(path, WorkspaceRepository.DefinitionFileName)));
        Assert.Equal(originalManifest,
            File.ReadAllBytes(Path.Combine(path, WorkspaceRepository.ManifestFileName)));
    }

    [Fact]
    public async Task CheckDefinitionUpdateReportsAnUnavailableGame() {
        var application = new WorkspaceApplication(new InMemoryGameDefinitionSource([TestDefinitions.For(FactoryGame)]));
        var session = application.CreateFactory(CreateTemporaryPath(), "Factory", FactoryGame);
        var emptyApplication = new WorkspaceApplication(new InMemoryGameDefinitionSource([]));

        await Assert.ThrowsAsync<NotSupportedException>(() => emptyApplication.CheckDefinitionUpdateAsync(session));
    }

    public void Dispose() {
        foreach (var path in _temporaryPaths) {
            if (Directory.Exists(path)) {
                Directory.Delete(path, true);
            } else if (File.Exists(path)) {
                File.Delete(path);
            }
        }
    }

    private string CreateStoredFactory(string name) {
        var path = CreateTemporaryPath();
        var workspace = new FactoryWorkspace(Guid.NewGuid(), name, FactoryGame);
        new WorkspaceRepository(path).SaveTestManifest(workspace, null, []);

        return path;
    }

    private string CreateTemporaryPath() {
        var path = Path.Combine(Path.GetTempPath(), $"FactoryPlanner-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        _temporaryPaths.Add(path);

        return path;
    }
}
