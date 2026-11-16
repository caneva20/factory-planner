using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FactoryPlanner.Definitions;
using FactoryPlanner.Serialization;

namespace FactoryPlanner.IconPacks;

public sealed class FileIconPackStore(string directory) {
    private const int MaxSnapshotBytes = 48 * 1024 * 1024;
    private const int MaxSelectionBytes = 4096;

    public string Store(IconPackBundle bundle) {
        Validate(bundle);
        var snapshot = new CachedPack {
            Location = bundle.Location,
            Document = bundle.Document,
            Icons = bundle.Icons.ToDictionary(
                entry => entry.Key,
                entry => new CachedIcon { Format = entry.Value.Format, Content = entry.Value.Content }
            ),
            SkippedIcons = bundle.SkippedIcons
        };
        var content = Encoding.UTF8.GetBytes(JsonSerialization.Serialize(snapshot));
        if (content.Length > MaxSnapshotBytes) throw new InvalidDataException("The cached icon pack is too large.");
        var id = Hash(content);
        WriteAtomic(SnapshotPath(id), content);
        return id;
    }

    public IconPackBundle? TryLoad(string snapshotId) {
        try {
            DefinitionRules.RequireSha256(snapshotId, "Icon pack snapshot");
            var bytes = ReadLimited(SnapshotPath(snapshotId), MaxSnapshotBytes);
            if (Hash(bytes) != snapshotId) return null;
            var snapshot = JsonSerialization.Deserialize<CachedPack>(Encoding.UTF8.GetString(bytes));
            if (snapshot.Icons.Values.Any(icon => icon is null)) {
                throw new InvalidDataException("The cached icon pack contains a null image.");
            }
            var bundle = new IconPackBundle {
                Location = snapshot.Location,
                Document = snapshot.Document,
                Icons = snapshot.Icons.ToDictionary(
                    entry => entry.Key,
                    entry => new DefinitionIcon(entry.Value.Format, entry.Value.Content)
                ),
                SkippedIcons = snapshot.SkippedIcons
            };
            Validate(bundle);
            return bundle;
        } catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException
                or JsonException or NotSupportedException
        ) {
            return null;
        }
    }

    public void Select(DefinitionSource source, string snapshotId) {
        var pack = TryLoad(snapshotId)
            ?? throw new InvalidDataException("The icon pack snapshot is missing or invalid.");
        if (!new IconPackResolver(pack, source).IsCompatible) {
            throw new InvalidDataException("The icon pack has no mapping for this definition source.");
        }

        WriteAtomic(SelectionPath(source), Encoding.UTF8.GetBytes(snapshotId));
    }

    public void ClearSelection(DefinitionSource source) {
        try {
            File.Delete(SelectionPath(source));
        } catch (DirectoryNotFoundException) {
            // A store without a selections directory has no selection to clear.
        }
    }

    public IconPackBundle? TryLoadSelected(DefinitionSource source) {
        try {
            var id = Encoding.UTF8.GetString(ReadLimited(SelectionPath(source), MaxSelectionBytes));
            var pack = TryLoad(id);
            return pack is not null && new IconPackResolver(pack, source).IsCompatible ? pack : null;
        } catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException
        ) {
            return null;
        }
    }

    private string SnapshotPath(string id) => Path.Combine(directory, "packs", $"{id}.json");

    private string SelectionPath(DefinitionSource source) {
        var key = IconPackTargets.Key(IconPackTargets.For(source));
        return Path.Combine(directory, "selections", $"{Hash(Encoding.UTF8.GetBytes(key))}.txt");
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static void WriteAtomic(string path, byte[] content) {
        var parent = Path.GetDirectoryName(path)
            ?? throw new InvalidDataException("The icon pack store must have a containing directory.");
        Directory.CreateDirectory(parent);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try {
            File.WriteAllBytes(temporary, content);
            File.Move(temporary, path, overwrite: true);
        } finally {
            File.Delete(temporary);
        }
    }

    private static byte[] ReadLimited(string path, int maxBytes) {
        using var stream = File.OpenRead(path);
        if (stream.Length > maxBytes) throw new InvalidDataException("The cached icon pack is too large.");
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = stream.Read(chunk)) > 0) {
            if (buffer.Length + read > maxBytes) throw new InvalidDataException("The cached icon pack is too large.");
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    private static void Validate(IconPackBundle bundle) {
        IconPackParser.Parse(JsonSerialization.Serialize(bundle.Document));
        IconPackLocations.Manifest(bundle.Location);
        var total = 0;
        foreach (var (id, icon) in bundle.Icons) {
            if (!bundle.Document.Icons.ContainsKey(id)
                || icon.Content.Length > IconFiles.MaxBytes || IconFiles.Detect(icon.Content) != icon.Format) {
                throw new InvalidDataException("The cached icon pack contains an invalid image.");
            }
            total += icon.Content.Length;
        }
        if (total > IconPackClient.MaxTotalIconBytes) {
            throw new InvalidDataException("The cached icon pack exceeds the total image size limit.");
        }
    }

    private sealed record CachedPack {
        public required string Location { get; init; }
        public required IconPackDocument Document { get; init; }
        public required IReadOnlyDictionary<string, CachedIcon> Icons { get; init; }
        public IReadOnlyList<string> SkippedIcons { get; init; } = [];
    }

    private sealed record CachedIcon {
        public required IconFormat Format { get; init; }
        public required byte[] Content { get; init; }
    }
}
