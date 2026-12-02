using System.Text;
using FactoryPlanner.Definitions;
using FactoryPlanner.Serialization;

namespace FactoryPlanner.Sources;

/// <summary>An extractor the user installed from the catalog, keyed by the catalog's game id.</summary>
public sealed record InstallRecord {
    public required string GameId { get; init; }
}

public sealed class FileInstallStore(string path) {
    private const int MaxBytes = 1024 * 1024;

    public IReadOnlyList<InstallRecord> Load() {
        if (!File.Exists(path)) return [];
        using var stream = File.OpenRead(path);
        if (stream.Length > MaxBytes) throw new InvalidDataException("The install records are too large.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var records = JsonSerialization.Deserialize<InstallRecord[]>(reader.ReadToEnd());
        if (records.Any(record => record is null)) throw new InvalidDataException("Invalid install record.");
        DefinitionRules.RequireUnique(records.Select(record => record.GameId), "installed game");
        foreach (var record in records) DefinitionRules.RequireSlug(record.GameId, "Installed game id");
        return records;
    }

    public void Save(IReadOnlyList<InstallRecord> records) {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))
            ?? throw new InvalidDataException("The install records require a containing directory.");
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        try {
            File.WriteAllBytes(temporary, Encoding.UTF8.GetBytes(JsonSerialization.Serialize(records)));
            File.Move(temporary, path, overwrite: true);
        } finally {
            File.Delete(temporary);
        }
    }
}
