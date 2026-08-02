using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;

namespace FactoryPlanner.Sessions;

public abstract record FactoryLocationInspection;

public sealed record AvailableFactoryLocation(string Name) : FactoryLocationInspection;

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

            return new AvailableFactoryLocation(manifest.Workspace.Name);
        } catch (FileNotFoundException) {
            return new UnavailableFactoryLocation("The factory manifest is missing.");
        } catch (Exception exception) when (IsInspectionFailure(exception)) {
            return new UnavailableFactoryLocation(exception.Message);
        }
    }

    public WorkspaceSession CreateFactory(string path, string name, GameReference game) {
        if (!_gameCatalog.Supports(game)) {
            throw new NotSupportedException(
                $"Game {game.GameId}/{game.VersionId}/{game.VariantId} is not supported."
            );
        }

        var repository = new WorkspaceRepository(path, _gameCatalog);
        repository.Create(new FactoryWorkspace(Guid.NewGuid(), name, game));

        return ActiveWorkspace = WorkspaceSession.Open(repository);
    }

    public WorkspaceSession OpenFactory(string path) {
        var repository = new WorkspaceRepository(path, _gameCatalog);

        return ActiveWorkspace = WorkspaceSession.Open(repository);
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

        if (ActiveWorkspace.HasUnsavedChanges) {
            switch (choice) {
                case UnsavedChangesChoice.Save:
                    ActiveWorkspace.SaveAll();

                    break;
                case UnsavedChangesChoice.Discard:
                    ActiveWorkspace.DiscardAll();

                    break;
            }
        }

        ActiveWorkspace = null;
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
