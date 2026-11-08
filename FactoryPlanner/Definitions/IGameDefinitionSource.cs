using FactoryPlanner.Models;

namespace FactoryPlanner.Definitions;

public interface IGameDefinitionSource {
    /// <summary>Lists every configured repository. A repository that cannot be read is reported in the listing, not thrown.</summary>
    Task<GameListing> ListGamesAsync(CancellationToken cancellationToken = default);

    /// <exception cref="RepositoryUnreachableException">The repository cannot be read.</exception>
    /// <exception cref="NotSupportedException">The repository does not offer the game.</exception>
    Task<DownloadedDefinition> DownloadAsync(
        string repositoryLocation,
        GameReference game,
        CancellationToken cancellationToken = default
    );
}
