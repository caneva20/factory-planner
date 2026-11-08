namespace FactoryPlanner.Definitions;

public sealed class FileDefinitionCache(string directory) : IDefinitionCache {
    public byte[]? TryGet(string sha256) {
        var path = PathFor(sha256);

        try {
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        } catch (IOException) {
            return null;
        }
    }

    public void Store(string sha256, byte[] content) {
        var path = PathFor(sha256);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";

        Directory.CreateDirectory(directory);
        File.WriteAllBytes(temporary, content);
        File.Move(temporary, path, overwrite: true);
    }

    private string PathFor(string sha256) => Path.Combine(directory, $"{sha256}.json");
}
