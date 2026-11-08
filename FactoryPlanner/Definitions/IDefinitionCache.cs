namespace FactoryPlanner.Definitions;

/// <summary>Stores definition files by the SHA-256 the index advertises for them.</summary>
public interface IDefinitionCache {
    byte[]? TryGet(string sha256);

    void Store(string sha256, byte[] content);
}
