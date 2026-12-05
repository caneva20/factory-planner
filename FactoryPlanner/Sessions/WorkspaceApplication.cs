using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Persistence;

namespace FactoryPlanner.Sessions;

public abstract record FactoryLocationInspection;

public sealed record AvailableFactoryLocation(string Name, SupportedGameMetadata Metadata, int PlanCount)
    : FactoryLocationInspection;

public sealed record UnavailableFactoryLocation(string Reason) : FactoryLocationInspection;

public sealed class WorkspaceApplication {
    private readonly IGameDefinitionSource _definitions;

    public WorkspaceSession? ActiveWorkspace { get; private set; }

    public WorkspaceApplication(IGameDefinitionSource definitions) {
        _definitions = definitions;
    }

    public Task<GameListing> ListGamesAsync(CancellationToken cancellationToken = default) {
        return _definitions.ListGamesAsync(cancellationToken);
    }

    public Task<DownloadedDefinition> DownloadDefinitionAsync(
        GameOffering offering,
        CancellationToken cancellationToken = default
    ) {
        return _definitions.DownloadAsync(offering.RepositoryLocation, offering.Game, cancellationToken);
    }

    /// <summary>Returns the newer revision the factory's recorded repository offers, or null when it is current.</summary>
    /// <exception cref="RepositoryUnreachableException">The recorded repository cannot be read.</exception>
    public async Task<DefinitionUpdate?> CheckDefinitionUpdateAsync(
        WorkspaceSession workspace,
        CancellationToken cancellationToken = default
    ) {
        var latest = await _definitions.DownloadAsync(
            workspace.Definition.RepositoryUrl,
            workspace.Workspace.Game,
            cancellationToken
        );

        return workspace.PrepareDefinitionUpdate(latest);
    }

    /// <returns>False when <paramref name="path"/> is a non-empty folder. An unreadable location counts as available so that creation reports the actual error.</returns>
    public bool IsFactoryLocationAvailable(string path) {
        try {
            return new WorkspaceRepository(path).IsCreateLocationAvailable;
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return true;
        }
    }

    public FactoryLocationInspection InspectFactory(string path) {
        if (!Directory.Exists(path)) {
            return new UnavailableFactoryLocation("The factory folder is missing.");
        }

        try {
            var manifest = new WorkspaceRepository(path).LoadManifest();

            var workspace = manifest.Workspace;

            return new AvailableFactoryLocation(
                workspace.Name,
                manifest.Definition.Metadata,
                workspace.ReferencedPlanIds.Count
            );
        } catch (FileNotFoundException) {
            return new UnavailableFactoryLocation("The factory manifest is missing.");
        } catch (Exception exception) when (IsInspectionFailure(exception)) {
            return new UnavailableFactoryLocation(exception.Message);
        }
    }

    public FactoryPreview LoadFactoryPreview(string path) {
        try {
            var repository = new WorkspaceRepository(path);
            var manifest = repository.LoadManifest();
            var plans = manifest.Workspace.ReferencedPlanIds
                .Select(planId => repository.LoadPlan(planId, manifest.Workspace.Game))
                .OfType<LoadedPlanResult>()
                .Select(result => result.Plan)
                .ToArray();
            var selected = plans.FirstOrDefault(plan => plan.Id == manifest.SelectedPlanId)
                           ?? plans.FirstOrDefault();

            return new FactoryPreview(
                plans.Select(plan => plan.Name).ToArray(),
                selected == null ? null : PlanPreview.From(selected)
            );
        } catch (Exception exception) when (exception is FileNotFoundException || IsInspectionFailure(exception)) {
            return FactoryPreview.Empty;
        }
    }

    public async Task<WorkspaceSession> CreateFactoryAsync(
        string path,
        string name,
        GameOffering offering,
        CancellationToken cancellationToken = default
    ) {
        var repository = new WorkspaceRepository(path);
        repository.ValidateCreateLocation();

        if (ActiveWorkspace != null) {
            throw new InvalidOperationException("Close the active factory before creating another one.");
        }

        var definition = await DownloadDefinitionAsync(offering, cancellationToken);

        repository.Create(new FactoryWorkspace(Guid.NewGuid(), name, offering.Game), definition);

        return ActiveWorkspace = WorkspaceSession.Open(repository);
    }

    public async Task<WorkspaceSession> OpenFactoryAsync(string path) {
        var workspace = await Task.Run(() => OpenWorkspace(path));

        if (ActiveWorkspace != null) {
            throw new InvalidOperationException("Use Switch Factory while another factory is active.");
        }

        return ActiveWorkspace = workspace;
    }

    public async Task<WorkspaceSession?> SwitchFactoryAsync(string path, UnsavedChangesChoice choice) {
        if (!Enum.IsDefined(choice)) {
            throw new ArgumentOutOfRangeException(nameof(choice), choice, null);
        }

        if (choice == UnsavedChangesChoice.Cancel) {
            return null;
        }

        var repository = new WorkspaceRepository(path);

        if (ActiveWorkspace != null && PathsEqual(ActiveWorkspace.RootPath, repository.RootPath)) {
            ApplyUnsavedChoice(ActiveWorkspace, choice);

            return ActiveWorkspace;
        }

        // Load the replacement before the unsaved choice lands: a failed load keeps the active
        // workspace exactly as it was.
        var replacement = await Task.Run(() => WorkspaceSession.Open(repository));
        ApplyUnsavedChoice(ActiveWorkspace, choice);

        return ActiveWorkspace = replacement;
    }

    private WorkspaceSession OpenWorkspace(string path) {
        var repository = new WorkspaceRepository(path);

        return WorkspaceSession.Open(repository);
    }

    public void CloseFactory(UnsavedChangesChoice choice) {
        if (!Enum.IsDefined(choice)) {
            throw new ArgumentOutOfRangeException(nameof(choice), choice, null);
        }

        if (choice == UnsavedChangesChoice.Cancel) {
            return;
        }

        if (ActiveWorkspace == null) {
            return;
        }

        ApplyUnsavedChoice(ActiveWorkspace, choice);

        ActiveWorkspace = null;
    }

    private static void ApplyUnsavedChoice(
        WorkspaceSession? workspace,
        UnsavedChangesChoice choice
    ) {
        if (workspace?.HasUnsavedChanges != true) {
            return;
        }

        switch (choice) {
            case UnsavedChangesChoice.Save:
                workspace.SaveAll();
                break;
            case UnsavedChangesChoice.Discard:
                workspace.DiscardAll();
                break;
        }
    }

    private static bool PathsEqual(string left, string right) {
        return (OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            .Equals(left, right);
    }

    private static bool IsInspectionFailure(Exception exception) {
        return exception is IOException
            or UnauthorizedAccessException
            or System.Text.Json.JsonException
            or InvalidDataException
            or NotSupportedException
            or ArgumentException;
    }
}
