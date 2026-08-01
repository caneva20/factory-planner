using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;

namespace FactoryPlanner.Sessions;

public sealed class WorkspaceApplication {
    private readonly GameCatalog _gameCatalog;

    public WorkspaceSession? ActiveWorkspace { get; private set; }

    public WorkspaceApplication(GameCatalog gameCatalog) {
        _gameCatalog = gameCatalog;
    }

    public void ValidateFactoryLocation(string path) {
        new WorkspaceRepository(path, _gameCatalog).ValidateCreateLocation();
    }

    public WorkspaceSession CreateFactory(string path, string name, GameReference game) {
        if (!_gameCatalog.Supports(game)) {
            throw new NotSupportedException("The selected game context is not supported.");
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
}
