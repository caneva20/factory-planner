using FactoryPlanner.Models;

namespace FactoryPlanner.Definitions;

public interface IGameDefinitionSource {
    /// <exception cref="RepositoryUnreachableException">The repository cannot be read.</exception>
    Task<IReadOnlyList<SupportedGameMetadata>> ListGamesAsync(CancellationToken cancellationToken = default);

    /// <exception cref="RepositoryUnreachableException">The repository cannot be read.</exception>
    /// <exception cref="NotSupportedException">The repository does not offer the game.</exception>
    Task<DownloadedDefinition> DownloadAsync(GameReference game, CancellationToken cancellationToken = default);
}
