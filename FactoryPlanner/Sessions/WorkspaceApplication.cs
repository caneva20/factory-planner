using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;

namespace FactoryPlanner.Sessions;

public abstract record FactoryLocationInspection;

public sealed record AvailableFactoryLocation(string Name, GameReference Game, int PlanCount)
    : FactoryLocationInspection;

public sealed record UnavailableFactoryLocation(string Reason) : FactoryLocationInspection;

public sealed class WorkspaceApplication {
    private readonly GameCatalog _gameCatalog;

    public WorkspaceSession? ActiveWorkspace { get; private set; }

    public WorkspaceApplication(GameCatalog gameCatalog) {
        _gameCatalog = gameCatalog;
    }

    public void ValidateFactoryLocation(string path) {
        new WorkspaceRepository(path, _gameCatalog).ValidateCreateLocation();
    }

    public FactoryLocationInspection InspectFactory(string path) {
        if (!Directory.Exists(path)) {
            return new UnavailableFactoryLocation("The factory folder is missing.");
        }

        try {
            var manifest = new WorkspaceRepository(path, _gameCatalog).LoadManifest();

            var workspace = manifest.Workspace;

            return new AvailableFactoryLocation(
                workspace.Name,
                workspace.Game,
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
            var repository = new WorkspaceRepository(path, _gameCatalog);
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
                selected == null ? null : CreatePlanPreview(selected)
            );
        } catch (Exception exception) when (exception is FileNotFoundException || IsInspectionFailure(exception)) {
            return FactoryPreview.Empty;
        }
    }

    private static PlanPreview CreatePlanPreview(Plan plan) {
        var indexes = plan.Nodes
            .Select((node, index) => (node, index))
            .ToDictionary(entry => entry.node, entry => entry.index);

        return new PlanPreview(
            plan.Nodes.Select(node => new PreviewNode(node.Position.X, node.Position.Y)).ToArray(),
            plan.Connections
                .Where(connection => indexes.ContainsKey(connection.OutputNode) && indexes.ContainsKey(connection.InputNode))
                .Select(connection => new PreviewConnection(indexes[connection.OutputNode], indexes[connection.InputNode]))
                .ToArray()
        );
    }

    public WorkspaceSession CreateFactory(string path, string name, GameReference game) {
        if (!_gameCatalog.Supports(game)) {
            throw new NotSupportedException(
                $"Game {game.GameId}/{game.VersionId}/{game.VariantId} is not supported."
            );
        }

        var repository = new WorkspaceRepository(path, _gameCatalog);
        repository.ValidateCreateLocation();

        if (ActiveWorkspace != null) {
            throw new InvalidOperationException("Close the active factory before creating another one.");
        }

        repository.Create(new FactoryWorkspace(Guid.NewGuid(), name, game));

        return ActiveWorkspace = WorkspaceSession.Open(repository);
    }

    public WorkspaceSession OpenFactory(string path) {
        var workspace = OpenWorkspace(path);

        if (ActiveWorkspace != null) {
            throw new InvalidOperationException("Use Switch Factory while another factory is active.");
        }

        return ActiveWorkspace = workspace;
    }

    public WorkspaceSession? SwitchFactory(string path, UnsavedChangesChoice choice) {
        if (!Enum.IsDefined(choice)) {
            throw new ArgumentOutOfRangeException(nameof(choice), choice, null);
        }

        if (choice == UnsavedChangesChoice.Cancel) {
            return null;
        }

        var repository = new WorkspaceRepository(path, _gameCatalog);

        if (ActiveWorkspace != null && PathsEqual(ActiveWorkspace.RootPath, repository.RootPath)) {
            ApplyUnsavedChoice(ActiveWorkspace, choice);

            return ActiveWorkspace;
        }

        var replacement = WorkspaceSession.Open(repository);
        ApplyUnsavedChoice(ActiveWorkspace, choice);

        return ActiveWorkspace = replacement;
    }

    private WorkspaceSession OpenWorkspace(string path) {
        var repository = new WorkspaceRepository(path, _gameCatalog);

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
