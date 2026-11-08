namespace FactoryPlanner.Definitions;

public interface IContentReader {
    /// <exception cref="RepositoryUnreachableException">The location cannot be read.</exception>
    /// <exception cref="InvalidDataException">The content exceeds <paramref name="maxBytes"/>.</exception>
    Task<byte[]> ReadAsync(Uri location, int maxBytes, CancellationToken cancellationToken);
}
