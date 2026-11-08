namespace FactoryPlanner.Definitions;

public sealed class RepositoryUnreachableException(Uri location, Exception innerException)
    : IOException($"'{location}' could not be reached.", innerException) {
    public Uri Location { get; } = location;
}
