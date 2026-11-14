using FactoryPlanner.Definitions;
using FactoryPlanner.Calculation;
using FactoryPlanner.Diagnostics;
using FactoryPlanner.Models;
using FactoryPlanner.Persistence;

namespace FactoryPlanner.Sessions;

public enum UnsavedChangesChoice {
    Save,
    Discard,
    Cancel
}

public sealed class WorkspaceSession {
    private const double DefaultZoom = 1;

    private readonly List<WorkspacePlanEntry> _planEntries;
    private readonly List<PlanLoadResult> _trashedPlans;
    private readonly WorkspaceRepository _repository;
    private Guid? _persistedSelectedPlanId;

    public FactoryWorkspace Workspace { get; }
    public DefinitionSource Definition { get; private set; }
    public RecipeCatalog Recipes { get; private set; }
    public IPlanCalculationService Calculations { get; private set; }
    public SupportedGameMetadata GameMetadata => Definition.Metadata;
    public string RootPath => _repository.RootPath;
    public IReadOnlyList<WorkspacePlanEntry> PlanEntries => _planEntries;
    public IReadOnlyList<PlanLoadResult> TrashedPlans => _trashedPlans;
    public Guid? SelectedPlanId { get; private set; }
    public PlanSession? SelectedPlan => FindAvailable(SelectedPlanId)?.Session;

    public event Action? DefinitionChanged;

    public DefinitionIcon? LoadIcon(string location) => _repository.LoadIcon(location);

    public bool IsPlanMismatched(Guid planId) {
        return IsPlanMismatched(GetAvailable(planId).Session.Plan);
    }

    public bool IsPlanMismatched(Plan plan) {
        return plan.Game != Workspace.Game;
    }

    public IEnumerable<PlanSession> UnsavedPlans => _planEntries
        .OfType<AvailablePlanEntry>()
        .Select(entry => entry.Session)
        .Where(session => session.State is PlanSessionState.Dirty or PlanSessionState.Draft);

    public bool HasUnsavedChanges => UnsavedPlans.Any();

    private WorkspaceSession(WorkspaceRepository repository, WorkspaceLoadResult loaded) {
        using var ctor = LoadPerf.Begin("WorkspaceSession ctor total");
        _repository = repository;
        Workspace = loaded.Workspace;
        Definition = loaded.Definition;
        var definition = loaded.Document;

        using (LoadPerf.Begin("RecipeCatalog", $"{definition.Recipes.Count} recipes, {definition.Items.Count} items")) {
            Recipes = new RecipeCatalog(definition);
        }

        using (LoadPerf.Begin("PlanCalculationService")) {
            Calculations = new PlanCalculationService(definition);
        }

        _persistedSelectedPlanId = loaded.SelectedPlanId;
        SelectedPlanId = loaded.SelectedPlanId;

        var viewports = loaded.PlanViewports.ToDictionary(viewport => viewport.PlanId);

        using var entries = LoadPerf.Begin("PlanSession entries (clones each plan)", $"{loaded.ActivePlans.Count} plans");
        _planEntries = loaded.ActivePlans.Select(result => {
            var viewport = viewports.GetValueOrDefault(result.PlanId) ?? CreateDefaultViewport(result.PlanId);

            return result switch {
                LoadedPlanResult available => (WorkspacePlanEntry)new AvailablePlanEntry(
                    new PlanSession(available.Plan, viewport, false)
                ),
                UnavailablePlanResult unavailable => new UnavailablePlanEntry(
                    unavailable.PlanId,
                    unavailable.Reason,
                    viewport
                ),
                _ => throw new InvalidOperationException("Unknown plan load result.")
            };
        }).ToList();

        _trashedPlans = [.. loaded.TrashedPlans];
    }

    public static WorkspaceSession Open(WorkspaceRepository repository) {
        return new WorkspaceSession(repository, repository.Load());
    }

    public PlanSession CreateDraft(string name) => CreateDraft(name, new PlanSettings());

    public PlanSession CreateDraft(string name, PlanSettings settings) {
        settings.Validate();
        var plan = new Plan(Guid.NewGuid(), name, Workspace.Game) { Settings = settings };
        var session = new PlanSession(plan, CreateDefaultViewport(plan.Id), true);

        _planEntries.Add(new AvailablePlanEntry(session));
        SelectedPlanId = plan.Id;

        return session;
    }

    public void SelectPlan(Guid planId) {
        var entry = FindAvailable(planId)
                    ?? throw new InvalidOperationException($"Plan '{planId}' is not available.");

        if (SelectedPlanId == planId) {
            return;
        }

        var previousSelectedPlanId = SelectedPlanId;
        var previousPersistedSelectedPlanId = _persistedSelectedPlanId;
        SelectedPlanId = planId;

        if (entry.Session.IsDraft) {
            return;
        }

        _persistedSelectedPlanId = planId;

        try {
            PersistManifest();
        } catch {
            SelectedPlanId = previousSelectedPlanId;
            _persistedSelectedPlanId = previousPersistedSelectedPlanId;

            throw;
        }
    }

    public void RenameFactory(string name) {
        var previousName = Workspace.Name;
        Workspace.Rename(name);

        try {
            PersistManifest();
        } catch {
            Workspace.Rename(previousName);

            throw;
        }
    }

    public void RenamePlan(Guid planId, string name) {
        var session = GetAvailable(planId).Session;

        if (session.IsDraft) {
            session.AcceptRename(name, null);

            return;
        }

        var renamedSavedPlan = session.CreateRenamedSavedPlan(name);
        _repository.SavePlan(renamedSavedPlan);
        session.AcceptRename(name, renamedSavedPlan);
    }

    public void ChangePlanIcon(Guid planId, PlanIcon icon) {
        var session = GetAvailable(planId).Session;
        if (session.Plan.Icon == icon) return;

        if (session.IsDraft) {
            session.AcceptIcon(icon, null);
            return;
        }

        var savedPlan = session.CreateSavedPlanWithIcon(icon);
        _repository.SavePlan(savedPlan);
        session.AcceptIcon(icon, savedPlan);
    }

    public void UpdateViewport(Guid planId, double panX, double panY, double zoom) {
        if (!double.IsFinite(panX)) {
            throw new ArgumentOutOfRangeException(nameof(panX), "Viewport pan must be finite.");
        }

        if (!double.IsFinite(panY)) {
            throw new ArgumentOutOfRangeException(nameof(panY), "Viewport pan must be finite.");
        }

        if (!double.IsFinite(zoom) || zoom <= 0) {
            throw new ArgumentOutOfRangeException(nameof(zoom), "Viewport zoom must be finite and positive.");
        }

        var entry = GetAvailable(planId);
        var previousViewport = entry.Session.Viewport;

        entry.Session.Viewport = new PlanViewportState {
            PlanId = planId,
            PanX = panX,
            PanY = panY,
            Zoom = zoom
        };

        if (entry.Session.IsDraft) {
            return;
        }

        try {
            PersistManifest();
        } catch {
            entry.Session.Viewport = previousViewport;

            throw;
        }
    }

    public void MarkPlanDirty(Guid planId) {
        GetAvailable(planId).Session.MarkDirty();
    }

    public void UpdatePlanSettings(Guid planId, PlanSettings settings) {
        settings.Validate();
        var session = GetAvailable(planId).Session;
        if (session.Plan.Settings == settings) return;
        session.Plan.Settings = settings;
        session.MarkDirty();
    }

    public bool SaveSelectedPlan() {
        if (SelectedPlan == null) {
            return false;
        }

        SavePlan(SelectedPlan.Plan.Id);

        return true;
    }

    public void SavePlan(Guid planId) {
        var session = GetAvailable(planId).Session;

        if (session.State == PlanSessionState.Saved) {
            return;
        }

        _repository.SavePlan(session.Plan);

        if (session.IsDraft) {
            Workspace.AddPlan(session.Plan);
            var previousPersistedSelectedPlanId = _persistedSelectedPlanId;

            if (SelectedPlanId == planId) {
                _persistedSelectedPlanId = planId;
            }

            try {
                PersistManifest();
            } catch {
                Workspace.RemovePlanReference(planId);
                _persistedSelectedPlanId = previousPersistedSelectedPlanId;

                throw;
            }
        }

        session.AcceptSave();
    }

    public void SaveAll() {
        foreach (var entry in _planEntries.OfType<AvailablePlanEntry>().ToArray()) {
            if (entry.Session.State is PlanSessionState.Dirty or PlanSessionState.Draft) {
                SavePlan(entry.PlanId);
            }
        }
    }

    public void ExportPlan(Guid planId, string destinationPath) {
        var session = GetAvailable(planId).Session;

        if (session.State != PlanSessionState.Saved) {
            throw new InvalidOperationException("Save the plan before exporting it.");
        }

        _repository.SavePlanDocument(session.Plan, destinationPath);
    }

    public PlanImportPreview InspectPlanImport(string sourcePath) {
        var plan = _repository.LoadPlanDocument(sourcePath);
        ValidateImportGame(plan, true);

        return CreateImportPreview(plan);
    }

    public FactoryPlanImportPreview InspectFactoryImport(string sourcePath) {
        ValidateInactiveSource(sourcePath);
        var loaded = _repository.LoadWorkspace(sourcePath);
        ValidateFactoryGame(loaded.Workspace);

        var plans = loaded.ActivePlans
            .OfType<LoadedPlanResult>()
            .Select(result => CreateImportPreview(result.Plan))
            .ToArray();

        if (plans.Length == 0) {
            throw new InvalidOperationException("The source factory has no available plans to import.");
        }

        return new FactoryPlanImportPreview(loaded.Workspace.Name, plans);
    }

    public PlanSession ImportPlan(string sourcePath, bool allowMismatch) {
        var sourcePlan = _repository.LoadPlanDocument(sourcePath);
        ValidateImportGame(sourcePlan, allowMismatch);

        return ImportPlans([sourcePlan]).Single();
    }

    public IReadOnlyList<PlanSession> ImportPlansFromFactory(
        string sourcePath,
        IReadOnlyCollection<Guid> sourcePlanIds,
        bool allowMismatches
    ) {
        ArgumentNullException.ThrowIfNull(sourcePlanIds);

        if (sourcePlanIds.Count == 0) {
            throw new ArgumentException("Select at least one plan to import.", nameof(sourcePlanIds));
        }

        if (sourcePlanIds.Distinct().Count() != sourcePlanIds.Count) {
            throw new ArgumentException("Selected plan identities must be unique.", nameof(sourcePlanIds));
        }

        ValidateInactiveSource(sourcePath);
        var loaded = _repository.LoadWorkspace(sourcePath);
        ValidateFactoryGame(loaded.Workspace);
        var resultsById = loaded.ActivePlans.ToDictionary(result => result.PlanId);
        var sourcePlans = new List<Plan>(sourcePlanIds.Count);

        foreach (var planId in sourcePlanIds) {
            if (!resultsById.TryGetValue(planId, out var result)) {
                throw new InvalidDataException($"Plan '{planId}' is not active in the source factory.");
            }

            if (result is UnavailablePlanResult unavailable) {
                throw new InvalidDataException(
                    $"Plan '{planId}' is unavailable in the source factory: {unavailable.Reason}"
                );
            }

            var plan = ((LoadedPlanResult)result).Plan;
            ValidateImportGame(plan, allowMismatches);
            sourcePlans.Add(plan);
        }

        return ImportPlans(sourcePlans);
    }

    public void SaveFactoryAs(string destinationPath) {
        RequireSavedPlans();
        _repository.CopyWorkspace(destinationPath);
    }

    public void RetargetFactory(string destinationPath, DownloadedDefinition target) {
        RequireSavedPlans();

        if (_planEntries.Any(entry => entry is UnavailablePlanEntry)) {
            throw new InvalidOperationException(
                "Every active plan must be available before retargeting the factory."
            );
        }

        _repository.RetargetWorkspace(destinationPath, target);
    }

    /// <returns>The update to <paramref name="latest"/>, or null when the factory already embeds that definition.</returns>
    public DefinitionUpdate? PrepareDefinitionUpdate(DownloadedDefinition latest) {
        if (latest.Game != Workspace.Game) {
            throw new InvalidOperationException("The definition does not match the factory game.");
        }

        if (latest.Source.Sha256 == Definition.Sha256) {
            return null;
        }

        return new DefinitionUpdate(
            latest,
            Definition.Revision,
            DefinitionChanges.Between(_repository.LoadDefinition(), latest.Bundle.Definition)
        );
    }

    public void ApplyDefinitionUpdate(DefinitionUpdate update) {
        _repository.ReplaceDefinition(update.Target);
        Definition = update.Target.Source;
        Recipes = new RecipeCatalog(update.Target.Bundle.Definition);
        Calculations = new PlanCalculationService(update.Target.Bundle.Definition);
        try {
            PersistManifest();
        } finally {
            DefinitionChanged?.Invoke();
        }
    }

    public int Autosave(AutosaveOptions options) {
        if (!options.Enabled) {
            return 0;
        }

        var savedCount = 0;

        foreach (var entry in _planEntries.OfType<AvailablePlanEntry>().ToArray()) {
            if (!entry.Session.IsDirty) {
                continue;
            }

            SavePlan(entry.PlanId);
            savedCount++;
        }

        return savedCount;
    }

    public void DiscardPlan(Guid planId) {
        var entry = GetAvailable(planId);

        if (entry.Session.IsDraft) {
            RemoveDraft(entry);
        } else if (entry.Session.IsDirty) {
            entry.Session.DiscardChanges();
        }
    }

    public void DiscardAll() {
        foreach (var entry in _planEntries.OfType<AvailablePlanEntry>().ToArray()) {
            DiscardPlan(entry.PlanId);
        }
    }

    public bool TrashPlan(Guid planId, UnsavedChangesChoice? choice = null) {
        if (choice is { } suppliedChoice && !Enum.IsDefined(suppliedChoice)) {
            throw new ArgumentOutOfRangeException(nameof(choice), suppliedChoice, null);
        }

        var entry = GetAvailable(planId);

        if (entry.Session.State is PlanSessionState.Dirty or PlanSessionState.Draft) {
            var requiredChoice = choice ?? throw new InvalidOperationException("Unsaved plan changes require a save or discard choice.");

            if (requiredChoice == UnsavedChangesChoice.Cancel) {
                return false;
            }

            if (requiredChoice == UnsavedChangesChoice.Save) {
                SavePlan(planId);
                entry = GetAvailable(planId);
            } else if (entry.Session.IsDraft) {
                RemoveDraft(entry);

                return true;
            } else {
                entry.Session.DiscardChanges();
            }
        }

        _repository.MovePlanToTrash(planId);
        var entryIndex = _planEntries.IndexOf(entry);
        var referenceIndex = Workspace.RemovePlanReference(planId);
        var previousSelectedPlanId = SelectedPlanId;
        var previousPersistedSelectedPlanId = _persistedSelectedPlanId;

        _planEntries.RemoveAt(entryIndex);
        _trashedPlans.Add(new LoadedPlanResult(entry.Session.Plan));
        SelectFallbackAfterRemoval(planId);

        try {
            PersistManifest();
        } catch (Exception exception) {
            Exception? rollbackFailure = null;

            try {
                _repository.RestorePlanFromTrash(planId);
            } catch (Exception rollbackException) {
                rollbackFailure = rollbackException;
            }

            _trashedPlans.RemoveAt(_trashedPlans.Count - 1);
            _planEntries.Insert(entryIndex, entry);
            Workspace.RestorePlanReference(planId, referenceIndex, entry.Session.Plan);
            SelectedPlanId = previousSelectedPlanId;
            _persistedSelectedPlanId = previousPersistedSelectedPlanId;

            if (rollbackFailure != null) {
                throw new AggregateException(
                    "Unable to restore the plan file after the manifest save failed.",
                    exception,
                    rollbackFailure
                );
            }

            throw;
        }

        return true;
    }

    public PlanLoadResult RetryUnavailablePlan(Guid planId) {
        var entry = _planEntries.OfType<UnavailablePlanEntry>().SingleOrDefault(candidate => candidate.PlanId == planId)
                    ?? throw new InvalidOperationException($"Plan '{planId}' is not unavailable.");

        var result = _repository.LoadPlan(planId, Workspace.Game);

        if (result is LoadedPlanResult loaded) {
            var entryIndex = _planEntries.IndexOf(entry);
            var replacement = new AvailablePlanEntry(new PlanSession(loaded.Plan, entry.Viewport, false));

            Workspace.AddPlan(loaded.Plan);
            _planEntries[entryIndex] = replacement;
        } else {
            entry.Reason = ((UnavailablePlanResult)result).Reason;
        }

        return result;
    }

    public void RemoveUnavailableReference(Guid planId) {
        var entry = _planEntries.OfType<UnavailablePlanEntry>().SingleOrDefault(candidate => candidate.PlanId == planId)
                    ?? throw new InvalidOperationException($"Plan '{planId}' is not unavailable.");

        var entryIndex = _planEntries.IndexOf(entry);
        var referenceIndex = Workspace.RemovePlanReference(planId);
        var previousSelectedPlanId = SelectedPlanId;
        var previousPersistedSelectedPlanId = _persistedSelectedPlanId;

        _planEntries.RemoveAt(entryIndex);
        SelectFallbackAfterRemoval(planId);

        try {
            PersistManifest();
        } catch {
            _planEntries.Insert(entryIndex, entry);
            Workspace.RestorePlanReference(planId, referenceIndex);
            SelectedPlanId = previousSelectedPlanId;
            _persistedSelectedPlanId = previousPersistedSelectedPlanId;

            throw;
        }
    }

    public void RestoreTrashedPlan(Guid planId) {
        var result = _trashedPlans.SingleOrDefault(candidate => candidate.PlanId == planId)
                     ?? throw new InvalidOperationException($"Plan '{planId}' is not in trash.");

        var loaded = result as LoadedPlanResult
                     ?? throw new InvalidOperationException($"Trashed plan '{planId}' is unavailable.");

        _repository.RestorePlanFromTrash(planId);
        var trashIndex = _trashedPlans.IndexOf(result);

        var entry = new AvailablePlanEntry(new PlanSession(
            loaded.Plan,
            CreateDefaultViewport(planId),
            false
        ));

        _trashedPlans.RemoveAt(trashIndex);
        _planEntries.Add(entry);
        Workspace.AddPlan(loaded.Plan);

        try {
            PersistManifest();
        } catch (Exception exception) {
            Workspace.RemovePlanReference(planId);
            _planEntries.RemoveAt(_planEntries.Count - 1);
            _trashedPlans.Insert(trashIndex, result);

            try {
                _repository.MovePlanToTrash(planId);
            } catch (Exception rollbackException) {
                throw new AggregateException(
                    "Unable to restore the trash file after the manifest save failed.",
                    exception,
                    rollbackException
                );
            }

            throw;
        }
    }

    private AvailablePlanEntry GetAvailable(Guid planId) {
        return FindAvailable(planId)
               ?? throw new InvalidOperationException($"Plan '{planId}' is not available.");
    }

    private AvailablePlanEntry? FindAvailable(Guid? planId) {
        return planId == null
            ? null
            : _planEntries.OfType<AvailablePlanEntry>().SingleOrDefault(entry => entry.PlanId == planId);
    }

    private void RemoveDraft(AvailablePlanEntry entry) {
        _planEntries.Remove(entry);

        if (SelectedPlanId == entry.PlanId) {
            SelectedPlanId = FindAvailable(_persistedSelectedPlanId)?.PlanId;
        }
    }

    private void SelectFallbackAfterRemoval(Guid removedPlanId) {
        if (SelectedPlanId != removedPlanId) {
            return;
        }

        var persistedSelection = FindAvailable(_persistedSelectedPlanId);
        var fallback = persistedSelection ?? _planEntries.OfType<AvailablePlanEntry>().FirstOrDefault();

        SelectedPlanId = fallback?.PlanId;

        _persistedSelectedPlanId = fallback is { Session.IsDraft: false }
            ? fallback.PlanId
            : null;
    }

    private void PersistManifest() {
        var viewports = _planEntries
            .Where(entry => entry is not AvailablePlanEntry { Session.IsDraft: true })
            .Select(entry => entry.Viewport)
            .ToArray();

        _repository.SaveManifest(Workspace, Definition, _persistedSelectedPlanId, viewports);
    }

    private IReadOnlyList<PlanSession> ImportPlans(IReadOnlyList<Plan> sourcePlans) {
        var importedPlans = sourcePlans.Select(CloneWithNewPlanId).ToArray();
        var importedEntries = importedPlans.Select(plan => new AvailablePlanEntry(new PlanSession(
            plan,
            CreateDefaultViewport(plan.Id),
            false
        ))).ToArray();

        var previousSelectedPlanId = SelectedPlanId;
        var previousPersistedSelectedPlanId = _persistedSelectedPlanId;
        var addedEntries = new List<AvailablePlanEntry>(importedEntries.Length);

        try {
            foreach (var plan in importedPlans) {
                _repository.SavePlan(plan);
            }

            foreach (var entry in importedEntries) {
                Workspace.AddPlan(entry.Session.Plan);
                _planEntries.Add(entry);
                addedEntries.Add(entry);
            }

            SelectedPlanId = importedEntries[0].PlanId;
            _persistedSelectedPlanId = importedEntries[0].PlanId;
            PersistManifest();

            return importedEntries.Select(entry => entry.Session).ToArray();
        } catch (Exception exception) {
            foreach (var entry in addedEntries.AsEnumerable().Reverse()) {
                _planEntries.Remove(entry);
                Workspace.RemovePlanReference(entry.PlanId);
            }

            SelectedPlanId = previousSelectedPlanId;
            _persistedSelectedPlanId = previousPersistedSelectedPlanId;

            var cleanupFailures = new List<Exception>();

            foreach (var plan in importedPlans) {
                try {
                    _repository.DeletePlan(plan.Id);
                } catch (Exception cleanupException) when (cleanupException is IOException or UnauthorizedAccessException) {
                    cleanupFailures.Add(cleanupException);
                }
            }

            if (cleanupFailures.Count > 0) {
                throw new AggregateException(
                    "Unable to remove imported plan files after the import failed.",
                    [exception, .. cleanupFailures]
                );
            }

            throw;
        }
    }

    private PlanImportPreview CreateImportPreview(Plan plan) {
        return new PlanImportPreview(
            plan.Id,
            plan.Name,
            plan.Game,
            IsPlanMismatched(plan)
        );
    }

    private void RequireSavedPlans() {
        if (_planEntries.OfType<AvailablePlanEntry>().Any(entry => entry.Session.State != PlanSessionState.Saved)) {
            throw new InvalidOperationException("Save every active plan before copying the factory.");
        }
    }

    private void ValidateImportGame(Plan plan, bool allowMismatch) {
        if (plan.Game.GameId != Workspace.Game.GameId) {
            throw new InvalidDataException("A plan from another game cannot be imported.");
        }

        if (IsPlanMismatched(plan) && !allowMismatch) {
            throw new InvalidOperationException(
                "Importing a plan from another version or variant requires confirmation."
            );
        }
    }

    private void ValidateFactoryGame(FactoryWorkspace sourceWorkspace) {
        if (sourceWorkspace.Game.GameId != Workspace.Game.GameId) {
            throw new InvalidDataException("A factory from another game cannot be imported.");
        }
    }

    private void ValidateInactiveSource(string sourcePath) {
        var fullSourcePath = Path.GetFullPath(sourcePath);
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

        if (comparer.Equals(fullSourcePath, RootPath)) {
            throw new InvalidOperationException("Choose an inactive source factory.");
        }
    }

    private static Plan CloneWithNewPlanId(Plan source) {
        var document = PlanDocumentSerializer.ToDocument(source) with { Id = Guid.NewGuid() };

        return PlanDocumentSerializer.FromDocument(document);
    }

    private static PlanViewportState CreateDefaultViewport(Guid planId) {
        return new PlanViewportState {
            PlanId = planId,
            PanX = 0,
            PanY = 0,
            Zoom = DefaultZoom
        };
    }
}
