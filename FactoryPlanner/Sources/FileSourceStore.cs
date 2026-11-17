using System.Text;
using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;
using FactoryPlanner.Serialization;

namespace FactoryPlanner.Sources;

public sealed class FileSourceStore(string path) {
    private const int MaxBytes = 32 * 1024 * 1024;

    public IReadOnlyList<SourceRegistration> Load(IReadOnlyList<string> defaults) {
        if (!File.Exists(path)) {
            return defaults.Select(location => new SourceRegistration {
                Location = LocationResolver.FromUserInput(location).AbsoluteUri
            }).ToArray();
        }
        using var stream = File.OpenRead(path);
        if (stream.Length > MaxBytes) throw new InvalidDataException("The source registry is too large.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var registrations = JsonSerialization.Deserialize<SourceRegistration[]>(reader.ReadToEnd());
        if (registrations.Any(source => source is null)) throw new InvalidDataException("Invalid source registration.");
        DefinitionRules.RequireUnique(registrations.Select(source => source.Location), "source location");
        foreach (var source in registrations) {
            var location = IconPackLocations.Manifest(source.Location);
            if (location.AbsoluteUri != source.Location) throw new InvalidDataException("Invalid source location.");
            if (source.Index is { } index) RepositoryIndexParser.Parse(JsonSerialization.Serialize(index));
            if (source.IconPacks.Any(pack => pack is null)) throw new InvalidDataException("Invalid cached pack reference.");
            foreach (var pack in source.IconPacks) {
                IconPackLocations.Manifest(pack.Location);
                DefinitionRules.RequireSha256(pack.SnapshotId, "Icon pack snapshot");
            }
        }
        return registrations;
    }

    public void Save(IReadOnlyList<SourceRegistration> sources) {
        var bytes = Encoding.UTF8.GetBytes(JsonSerialization.Serialize(sources));
        if (bytes.Length > MaxBytes) throw new InvalidDataException("The source registry is too large.");
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))
            ?? throw new InvalidDataException("The source registry requires a containing directory.");
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        try {
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, path, overwrite: true);
        } finally {
            File.Delete(temporary);
        }
    }
}
