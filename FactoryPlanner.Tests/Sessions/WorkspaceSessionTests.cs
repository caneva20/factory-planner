using FactoryPlanner.Models;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;

namespace FactoryPlanner.Tests.Sessions;

public sealed class WorkspaceSessionTests : IDisposable {
    private static readonly GameReference FactoryGame = new("sample-game", "1.0", "standard");
    private readonly List<string> _temporaryPaths = [];

    private static readonly PlanIcon SelectedIcon = new GameEntityPlanIcon {
        GameId = FactoryGame.GameId, EntityKind = PlanIconEntityKind.Item, EntityId = "ore"
    };

    [Fact]
    public void ChangingDirtyPlanIconPersistsOnlySavedContentAndSurvivesRenameAndDiscard() {
        var plan = CreatePlan("Original", "Saved content");
        var (repository, session) = CreateSession(plan);
        var working = GetSession(session, plan.Id);
        Assert.IsType<RecipeNode>(working.Plan.Nodes[0]).RecipeId = "Working content";
        session.MarkPlanDirty(plan.Id);

        session.ChangePlanIcon(plan.Id, SelectedIcon);
        session.RenamePlan(plan.Id, "Renamed");

        var stored = Assert.IsType<LoadedPlanResult>(repository.LoadPlan(plan.Id, FactoryGame)).Plan;
        Assert.Equal(SelectedIcon, stored.Icon);
        Assert.Equal("Saved content", Assert.IsType<RecipeNode>(stored.Nodes[0]).RecipeId);
        Assert.Equal("Working content", Assert.IsType<RecipeNode>(working.Plan.Nodes[0]).RecipeId);
        Assert.Equal(PlanSessionState.Dirty, working.State);

        session.DiscardPlan(plan.Id);
        Assert.Equal(SelectedIcon, working.Plan.Icon);
        Assert.Equal("Renamed", working.Plan.Name);
        Assert.Equal(PlanSessionState.Saved, working.State);
        Assert.Equal(SelectedIcon, GetSession(WorkspaceSession.Open(repository), plan.Id).Plan.Icon);
    }

    [Fact]
    public void DraftIconStaysInMemoryUntilItsFirstSave() {
        var (repository, session) = CreateSession(CreatePlan("Saved", "Saved content"));
        var draft = session.CreateDraft("Draft");

        session.ChangePlanIcon(draft.Plan.Id, SelectedIcon);

        Assert.Equal(PlanSessionState.Draft, draft.State);
        Assert.DoesNotContain(draft.Plan.Id, repository.Load().ActivePlans.Select(plan => plan.PlanId));
        session.SavePlan(draft.Plan.Id);
        Assert.Equal(SelectedIcon, GetSession(WorkspaceSession.Open(repository), draft.Plan.Id).Plan.Icon);
    }

    [Fact]
    public void FailedIconWriteLeavesWorkingAndSavedMetadataUnchanged() {
        var plan = CreatePlan("Plan", "Saved content");
        var (repository, session) = CreateSession(plan);
        var path = Path.Combine(repository.RootPath, "plans", $"{plan.Id}.json");
        File.Delete(path);
        Directory.CreateDirectory(path);

        Assert.ThrowsAny<IOException>(() => session.ChangePlanIcon(plan.Id, SelectedIcon));

        var working = GetSession(session, plan.Id);
        Assert.Equal(PlanIcon.Default, working.Plan.Icon);
        Assert.Equal(PlanSessionState.Saved, working.State);
        session.MarkPlanDirty(plan.Id);
        session.DiscardPlan(plan.Id);
        Assert.Equal(PlanIcon.Default, working.Plan.Icon);
    }

    [Fact]
    public void SwitchingPlansPreservesWorkingContentAndPersistsSelectionAndViewport() {
        var first = CreatePlan("First", "Original");
        var second = CreatePlan("Second", "Second node");
        var (repository, session) = CreateSession(first, second);
        var firstSession = GetSession(session, first.Id);
        var secondSession = GetSession(session, second.Id);

        Assert.IsType<RecipeNode>(firstSession.Plan.Nodes[0]).RecipeId = "Working change";
        session.MarkPlanDirty(first.Id);
        session.UpdateViewport(first.Id, 120, -45, 1.5);
        session.SelectPlan(second.Id);
        session.SelectPlan(first.Id);

        Assert.Same(firstSession, session.SelectedPlan);
        Assert.Equal("Working change", Assert.IsType<RecipeNode>(firstSession.Plan.Nodes[0]).RecipeId);
        Assert.Equal(PlanSessionState.Dirty, firstSession.State);
        Assert.Equal(120, firstSession.Viewport.PanX);
        Assert.NotSame(firstSession.SelectionService, secondSession.SelectionService);
        Assert.NotSame(firstSession.GroupService, secondSession.GroupService);

        var reopened = WorkspaceSession.Open(repository);
        Assert.Equal(first.Id, reopened.SelectedPlanId);
        Assert.Equal("Original", Assert.IsType<RecipeNode>(GetSession(reopened, first.Id).Plan.Nodes[0]).RecipeId);
        Assert.Equal(120, GetSession(reopened, first.Id).Viewport.PanX);
        Assert.Equal(-45, GetSession(reopened, first.Id).Viewport.PanY);
        Assert.Equal(1.5, GetSession(reopened, first.Id).Viewport.Zoom);
    }

    [Fact]
    public void PlanMismatchComparesVersionAndVariantAgainstTheFactory() {
        var matching = CreatePlan("Matching", "Content");
        var mismatched = new Plan(
            Guid.NewGuid(),
            "Mismatched",
            new GameReference("sample-game", "2.0", "standard")
        );
        var (_, session) = CreateSession(matching, mismatched);

        Assert.False(session.IsPlanMismatched(matching));
        Assert.True(session.IsPlanMismatched(mismatched));
    }

    [Fact]
    public void SaveSelectedAndSaveAllPersistDraftsAndDirtyPlans() {
        var first = CreatePlan("First", "First node");
        var second = CreatePlan("Second", "Second node");
        var (repository, session) = CreateSession(first, second);

        Assert.IsType<RecipeNode>(GetSession(session, first.Id).Plan.Nodes[0]).RecipeId = "First changed";
        session.MarkPlanDirty(first.Id);
        Assert.IsType<RecipeNode>(GetSession(session, second.Id).Plan.Nodes[0]).RecipeId = "Second changed";
        session.MarkPlanDirty(second.Id);

        var draft = session.CreateDraft("Draft");
        draft.Plan.Nodes.Add(new RecipeNode("test-machine", "Draft node", new Position(5, 10)));

        var beforeFirstSave = repository.Load();
        Assert.DoesNotContain(draft.Plan.Id, beforeFirstSave.ActivePlans.Select(result => result.PlanId));
        Assert.Equal(first.Id, beforeFirstSave.SelectedPlanId);

        Assert.True(session.SaveSelectedPlan());
        Assert.Equal(PlanSessionState.Saved, draft.State);

        session.SaveAll();

        Assert.All(
            session.PlanEntries.OfType<AvailablePlanEntry>(),
            entry => Assert.Equal(PlanSessionState.Saved, entry.Session.State)
        );

        var reopened = WorkspaceSession.Open(repository);
        Assert.Equal(draft.Plan.Id, reopened.SelectedPlanId);
        Assert.Equal("First changed", Assert.IsType<RecipeNode>(GetSession(reopened, first.Id).Plan.Nodes[0]).RecipeId);
        Assert.Equal("Second changed", Assert.IsType<RecipeNode>(GetSession(reopened, second.Id).Plan.Nodes[0]).RecipeId);
        Assert.Equal("Draft node", Assert.IsType<RecipeNode>(GetSession(reopened, draft.Plan.Id).Plan.Nodes[0]).RecipeId);
    }

    [Fact]
    public void AutosaveUsesDefaultsAndSkipsDrafts() {
        var saved = CreatePlan("Saved", "Original");
        var (repository, session) = CreateSession(saved);
        var savedSession = GetSession(session, saved.Id);

        Assert.IsType<RecipeNode>(savedSession.Plan.Nodes[0]).RecipeId = "Autosaved";
        session.MarkPlanDirty(saved.Id);
        var draft = session.CreateDraft("Draft");
        draft.Plan.Nodes.Add(new RecipeNode("test-machine", "Unsaved", default));

        var options = new AutosaveOptions();

        Assert.True(options.Enabled);
        Assert.Equal(2, options.IntervalMinutes);
        Assert.Equal(1, session.Autosave(options));
        Assert.Equal(PlanSessionState.Saved, savedSession.State);
        Assert.Equal(PlanSessionState.Draft, draft.State);
        Assert.Equal(0, session.Autosave(new AutosaveOptions(false, 5)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AutosaveOptions(true, 0));

        var reopened = WorkspaceSession.Open(repository);
        Assert.Equal("Autosaved", Assert.IsType<RecipeNode>(GetSession(reopened, saved.Id).Plan.Nodes[0]).RecipeId);
        Assert.DoesNotContain(draft.Plan.Id, reopened.PlanEntries.Select(entry => entry.PlanId));
    }

    [Fact]
    public void RenamingDirtyPlanPersistsOnlyItsSavedContent() {
        var plan = CreatePlan("Original name", "Saved content");
        var (repository, session) = CreateSession(plan);
        var planSession = GetSession(session, plan.Id);

        Assert.IsType<RecipeNode>(planSession.Plan.Nodes[0]).RecipeId = "Working content";
        session.MarkPlanDirty(plan.Id);
        session.RenamePlan(plan.Id, "Renamed");

        var stored = Assert.IsType<LoadedPlanResult>(repository.LoadPlan(plan.Id, FactoryGame)).Plan;
        Assert.Equal("Renamed", stored.Name);
        Assert.Equal("Saved content", Assert.IsType<RecipeNode>(stored.Nodes[0]).RecipeId);
        Assert.Equal("Renamed", planSession.Plan.Name);
        Assert.Equal("Working content", Assert.IsType<RecipeNode>(planSession.Plan.Nodes[0]).RecipeId);
        Assert.Equal(PlanSessionState.Dirty, planSession.State);

        session.DiscardPlan(plan.Id);

        Assert.Equal("Renamed", planSession.Plan.Name);
        Assert.Equal("Saved content", Assert.IsType<RecipeNode>(planSession.Plan.Nodes[0]).RecipeId);
        Assert.Equal(PlanSessionState.Saved, planSession.State);
    }

    [Fact]
    public void DiscardRestoresSavedSettingsAndBoundaryNodes() {
        var plan = CreatePlan("Plan", "Recipe");
        plan.Nodes.Add(new SupplyNode("ore", default) { MaximumRate = 5 });
        plan.Nodes.Add(new TargetNode("plate", 2.5, default));
        var (_, session) = CreateSession(plan);
        var planSession = GetSession(session, plan.Id);
        var savedSettings = planSession.Plan.Settings;
        var workingSupply = Assert.IsType<SupplyNode>(planSession.Plan.Nodes[1]);
        planSession.Plan.Settings = new PlanSettings {
            Mode = PlanningMode.CapacityDriven,
            Objective = PlanningObjective.MaximizeTargetOutput
        };
        workingSupply.MaximumRate = 1;
        Assert.IsType<TargetNode>(planSession.Plan.Nodes[2]).Rate = 20;
        session.MarkPlanDirty(plan.Id);

        session.DiscardPlan(plan.Id);

        Assert.Equal(savedSettings, planSession.Plan.Settings);
        var restoredSupply = Assert.IsType<SupplyNode>(planSession.Plan.Nodes[1]);
        Assert.Equal(5.0, restoredSupply.MaximumRate);
        Assert.Equal(workingSupply.Id, restoredSupply.Id);
        Assert.NotSame(workingSupply, restoredSupply);
        Assert.Equal(2.5, Assert.IsType<TargetNode>(planSession.Plan.Nodes[2]).Rate);
        Assert.Equal(PlanSessionState.Saved, planSession.State);
    }

    [Fact]
    public void DraftDiscardRemovesItWithoutChangingTheManifest() {
        var saved = CreatePlan("Saved", "Saved node");
        var (repository, session) = CreateSession(saved);
        var draft = session.CreateDraft("Draft");

        session.DiscardPlan(draft.Plan.Id);

        Assert.DoesNotContain(draft.Plan.Id, session.PlanEntries.Select(entry => entry.PlanId));
        Assert.Equal(saved.Id, session.SelectedPlanId);
        Assert.Equal([saved.Id], repository.Load().ActivePlans.Select(result => result.PlanId));
    }

    [Fact]
    public void DirtyTrashSupportsCancelDiscardAndRestore() {
        var plan = CreatePlan("Plan", "Saved content");
        var (repository, session) = CreateSession(plan);
        var planSession = GetSession(session, plan.Id);

        Assert.IsType<RecipeNode>(planSession.Plan.Nodes[0]).RecipeId = "Working content";
        session.MarkPlanDirty(plan.Id);

        Assert.False(session.TrashPlan(plan.Id, UnsavedChangesChoice.Cancel));
        Assert.Contains(plan.Id, session.PlanEntries.Select(entry => entry.PlanId));
        Assert.Empty(session.TrashedPlans);

        Assert.True(session.TrashPlan(plan.Id, UnsavedChangesChoice.Discard));
        Assert.DoesNotContain(plan.Id, session.PlanEntries.Select(entry => entry.PlanId));
        Assert.Contains(plan.Id, session.TrashedPlans.Select(result => result.PlanId));
        Assert.Empty(repository.Load().ActivePlans);

        session.RestoreTrashedPlan(plan.Id);

        Assert.Contains(plan.Id, session.PlanEntries.Select(entry => entry.PlanId));
        Assert.Empty(session.TrashedPlans);
        Assert.Equal("Saved content", Assert.IsType<RecipeNode>(GetSession(session, plan.Id).Plan.Nodes[0]).RecipeId);
        Assert.Contains(plan.Id, repository.Load().ActivePlans.Select(result => result.PlanId));
    }

    [Fact]
    public void DraftTrashCanDiscardOrSaveBeforeMoving() {
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var repository = CreateRepository(workspace);
        var session = WorkspaceSession.Open(repository);
        var discarded = session.CreateDraft("Discarded");

        Assert.True(session.TrashPlan(discarded.Plan.Id, UnsavedChangesChoice.Discard));
        Assert.Empty(session.PlanEntries);
        Assert.Empty(session.TrashedPlans);

        var saved = session.CreateDraft("Saved");
        saved.Plan.Nodes.Add(new RecipeNode("test-machine", "Content", default));

        Assert.True(session.TrashPlan(saved.Plan.Id, UnsavedChangesChoice.Save));
        Assert.Empty(session.PlanEntries);
        Assert.Contains(saved.Plan.Id, session.TrashedPlans.Select(result => result.PlanId));

        var reopened = WorkspaceSession.Open(repository);
        var trashed = Assert.IsType<LoadedPlanResult>(Assert.Single(reopened.TrashedPlans));
        Assert.Equal(saved.Plan.Id, trashed.Plan.Id);
        Assert.Equal("Content", Assert.IsType<RecipeNode>(trashed.Plan.Nodes[0]).RecipeId);
    }

    [Fact]
    public void DirtyTrashCanSaveWorkingContentBeforeMoving() {
        var plan = CreatePlan("Plan", "Saved content");
        var (repository, session) = CreateSession(plan);
        var planSession = GetSession(session, plan.Id);

        Assert.IsType<RecipeNode>(planSession.Plan.Nodes[0]).RecipeId = "Working content";
        session.MarkPlanDirty(plan.Id);

        Assert.True(session.TrashPlan(plan.Id, UnsavedChangesChoice.Save));

        var reopened = WorkspaceSession.Open(repository);
        var trashed = Assert.IsType<LoadedPlanResult>(Assert.Single(reopened.TrashedPlans));
        Assert.Equal("Working content", Assert.IsType<RecipeNode>(trashed.Plan.Nodes[0]).RecipeId);
    }

    [Fact]
    public void TrashRejectsUndefinedUnsavedChangeChoices() {
        var plan = CreatePlan("Plan", "Content");
        var (_, session) = CreateSession(plan);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            session.TrashPlan(plan.Id, (UnsavedChangesChoice)99)
        );

        Assert.Contains(plan.Id, session.PlanEntries.Select(entry => entry.PlanId));
    }

    [Fact]
    public void UnavailablePlansCanRetryOrRemoveTheirReference() {
        var availableLater = CreatePlan("Available later", "Content");
        var removed = CreatePlan("Removed", "Content");
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        workspace.AddPlan(availableLater);
        workspace.AddPlan(removed);
        var repository = CreateRepository(workspace, savePlans: false);
        var session = WorkspaceSession.Open(repository);

        Assert.All(session.PlanEntries, entry => Assert.IsType<UnavailablePlanEntry>(entry));

        repository.SavePlan(availableLater);
        var retried = session.RetryUnavailablePlan(availableLater.Id);

        Assert.IsType<LoadedPlanResult>(retried);
        Assert.IsType<AvailablePlanEntry>(session.PlanEntries[0]);

        session.RemoveUnavailableReference(removed.Id);

        Assert.DoesNotContain(removed.Id, session.PlanEntries.Select(entry => entry.PlanId));
        Assert.Equal([availableLater.Id], repository.Load().ActivePlans.Select(result => result.PlanId));
    }

    [Fact]
    public void FailedPlanSavePreservesDirtyOrDraftStateAndManifestReferences() {
        var saved = CreatePlan("Saved", "Content");
        var (repository, session) = CreateSession(saved);
        var savedSession = GetSession(session, saved.Id);

        savedSession.Plan.Nodes[0].Position = new Position(double.NaN, 0);
        session.MarkPlanDirty(saved.Id);

        Assert.Throws<InvalidDataException>(() => session.SavePlan(saved.Id));
        Assert.Equal(PlanSessionState.Dirty, savedSession.State);

        var draft = session.CreateDraft("Draft");
        draft.Plan.Nodes.Add(new RecipeNode("test-machine", "Invalid", new Position(0, double.PositiveInfinity)));

        Assert.Throws<InvalidDataException>(() => session.SavePlan(draft.Plan.Id));
        Assert.Equal(PlanSessionState.Draft, draft.State);
        Assert.DoesNotContain(draft.Plan.Id, repository.Load().ActivePlans.Select(result => result.PlanId));
    }

    [Fact]
    public void FactoryRenamePersistsImmediately() {
        var plan = CreatePlan("Plan", "Content");
        var (repository, session) = CreateSession(plan);

        session.RenameFactory("Renamed factory");

        Assert.Equal("Renamed factory", repository.Load().Workspace.Name);
    }

    [Fact]
    public void GroupChangesMarkSavedPlansDirty() {
        var plan = CreatePlan("Plan", "Content");
        var (_, session) = CreateSession(plan);
        var planSession = GetSession(session, plan.Id);

        planSession.GroupService.CreateGroup(planSession.Plan.Nodes);

        Assert.Equal(PlanSessionState.Dirty, planSession.State);
        Assert.Single(planSession.Plan.Groups);
    }

    [Fact]
    public void FailedTrashMoveLeavesSessionAndManifestUnchanged() {
        var plan = CreatePlan("Plan", "Content");
        var (repository, session) = CreateSession(plan);

        var planPath = Path.Combine(
            repository.RootPath,
            WorkspaceRepository.PlansDirectoryName,
            $"{plan.Id:D}.json"
        );

        File.Delete(planPath);

        Assert.Throws<FileNotFoundException>(() => session.TrashPlan(plan.Id));
        Assert.Contains(plan.Id, session.PlanEntries.Select(entry => entry.PlanId));
        Assert.Contains(plan.Id, repository.Load().ActivePlans.Select(result => result.PlanId));
        Assert.Empty(session.TrashedPlans);
    }

    public void Dispose() {
        foreach (var path in _temporaryPaths) {
            if (Directory.Exists(path)) {
                Directory.Delete(path, true);
            }
        }
    }

    [Fact]
    public void DraftCreationKeepsItsChosenSettingsThroughSave() {
        var (repository, session) = CreateSession();
        var settings = new PlanSettings {
            Mode = PlanningMode.CapacityDriven,
            Objective = PlanningObjective.MaximizeTargetOutput
        };
        var draft = session.CreateDraft("Capacity", settings);
        Assert.Equal(settings, draft.Plan.Settings);
        Assert.Equal(PlanSessionState.Draft, draft.State);
        session.SavePlan(draft.Plan.Id);
        Assert.Equal(settings, WorkspaceSession.Open(repository).SelectedPlan!.Plan.Settings);
    }

    [Fact]
    public void SettingsChangesAreDirtyAndCanBeSavedOrDiscarded() {
        var plan = CreatePlan("Plan", "Content");
        var (repository, session) = CreateSession(plan);
        var selected = session.SelectedPlan!;
        var settings = new PlanSettings { Objective = PlanningObjective.MinimizeSurplus };

        session.UpdatePlanSettings(plan.Id, new PlanSettings());
        Assert.Equal(PlanSessionState.Saved, selected.State);
        session.UpdatePlanSettings(plan.Id, settings);
        Assert.Equal(PlanSessionState.Dirty, selected.State);
        Assert.Equal(new PlanSettings(), WorkspaceSession.Open(repository).SelectedPlan!.Plan.Settings);
        session.DiscardPlan(plan.Id);
        Assert.Equal(new PlanSettings(), selected.Plan.Settings);
        session.UpdatePlanSettings(plan.Id, settings);
        session.SavePlan(plan.Id);
        Assert.Equal(settings, WorkspaceSession.Open(repository).SelectedPlan!.Plan.Settings);
    }

    [Fact]
    public void InvalidSettingsDoNotChangeDraftInventoryOrSavedContent() {
        var plan = CreatePlan("Plan", "Content");
        var (_, session) = CreateSession(plan);
        var invalid = new PlanSettings { Mode = PlanningMode.CapacityDriven };
        Assert.Throws<InvalidDataException>(() => session.CreateDraft("Invalid", invalid));
        Assert.Throws<InvalidDataException>(() => session.UpdatePlanSettings(plan.Id, invalid));
        Assert.Single(session.PlanEntries);
        Assert.Equal(PlanSessionState.Saved, session.SelectedPlan!.State);
        Assert.Equal(new PlanSettings(), session.SelectedPlan.Plan.Settings);
    }

    [Fact]
    public void UndoingBackToTheSavedPointRestoresSavedState() {
        var plan = CreatePlan("Plan", "Content");
        var (_, session) = CreateSession(plan);
        var planSession = session.SelectedPlan!;
        var kinds = new List<PlanChangeKind>();
        planSession.ContentChanged += kinds.Add;

        planSession.History.Execute(new NoopCommand(PlanChangeKind.Layout));
        planSession.MarkDirty(PlanChangeKind.Layout);
        Assert.Equal(PlanSessionState.Dirty, planSession.State);

        Assert.True(planSession.Undo());
        Assert.Equal(PlanSessionState.Saved, planSession.State);
        Assert.True(planSession.Redo());
        Assert.Equal(PlanSessionState.Dirty, planSession.State);
        Assert.False(planSession.Redo());
        Assert.Equal([PlanChangeKind.Layout, PlanChangeKind.Layout, PlanChangeKind.Layout], kinds);
    }

    [Fact]
    public void SavingMovesTheSavedPointAndDiscardingClearsHistory() {
        var plan = CreatePlan("Plan", "Content");
        var (_, session) = CreateSession(plan);
        var planSession = session.SelectedPlan!;

        planSession.History.Execute(new NoopCommand(PlanChangeKind.Content));
        planSession.MarkDirty();
        session.SavePlan(plan.Id);
        planSession.Undo();
        Assert.Equal(PlanSessionState.Dirty, planSession.State);
        planSession.Redo();
        Assert.Equal(PlanSessionState.Saved, planSession.State);

        planSession.History.Execute(new NoopCommand(PlanChangeKind.Content));
        planSession.MarkDirty();
        session.DiscardPlan(plan.Id);

        Assert.False(planSession.History.CanUndo);
        Assert.False(planSession.History.CanRedo);
    }

    [Fact]
    public void ReplayingOnADraftKeepsItADraft() {
        var (_, session) = CreateSession();
        var draft = session.CreateDraft("Draft");

        draft.History.Execute(new NoopCommand(PlanChangeKind.Content));
        draft.Undo();

        Assert.Equal(PlanSessionState.Draft, draft.State);
    }

    private sealed class NoopCommand(PlanChangeKind change) : IUndoableCommand {
        public PlanChangeKind Change { get; } = change;

        public void Execute() {
        }

        public void Undo() {
        }
    }

    private (WorkspaceRepository Repository, WorkspaceSession Session) CreateSession(params Plan[] plans) {
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);

        foreach (var plan in plans) {
            workspace.AddPlan(plan);
        }

        var repository = CreateRepository(workspace);
        repository.SaveTestManifest(workspace, plans.FirstOrDefault()?.Id, []);

        return (repository, WorkspaceSession.Open(repository));
    }

    private WorkspaceRepository CreateRepository(FactoryWorkspace workspace, bool savePlans = true) {
        var path = Path.Combine(Path.GetTempPath(), $"factory-planner-session-tests-{Guid.NewGuid():N}");
        _temporaryPaths.Add(path);
        var repository = new WorkspaceRepository(path);

        if (savePlans) {
            foreach (var plan in workspace.Plans) {
                repository.SavePlan(plan);
            }
        }

        repository.SaveTestManifest(workspace, null, []);

        return repository;
    }

    private static Plan CreatePlan(string name, string nodeLabel) {
        var plan = new Plan(Guid.NewGuid(), name, FactoryGame);
        plan.Nodes.Add(new RecipeNode("test-machine", nodeLabel, default));

        return plan;
    }

    private static PlanSession GetSession(WorkspaceSession workspaceSession, Guid planId) {
        return workspaceSession.PlanEntries
            .OfType<AvailablePlanEntry>()
            .Single(entry => entry.PlanId == planId)
            .Session;
    }
}
