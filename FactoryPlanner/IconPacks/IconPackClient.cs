using System.Text;
using FactoryPlanner.Definitions;

namespace FactoryPlanner.IconPacks;

public sealed class IconPackClient(IContentReader reader) {
    public const int MaxManifestBytes = 1024 * 1024;
    public const int MaxIcons = 4096;
    public const int MaxTotalIconBytes = 32 * 1024 * 1024;

    public async Task<IconPackBundle> LoadAsync(string location, CancellationToken cancellationToken = default) {
        var uri = IconPackLocations.Manifest(location);
        var content = await reader.ReadAsync(uri, MaxManifestBytes, cancellationToken);
        var document = IconPackParser.Parse(Encoding.UTF8.GetString(content));
        var icons = new Dictionary<string, DefinitionIcon>(StringComparer.Ordinal);
        var skipped = new List<string>();
        var totalBytes = 0;

        foreach (var (id, iconLocation) in document.Icons) {
            cancellationToken.ThrowIfCancellationRequested();
            var icon = await TryLoadIconAsync(uri, iconLocation, cancellationToken);
            if (icon is null) {
                skipped.Add(id);
                continue;
            }

            totalBytes += icon.Content.Length;
            if (totalBytes > MaxTotalIconBytes) {
                throw new InvalidDataException("The icon pack exceeds the total image size limit.");
            }

            icons.Add(id, icon);
        }

        return new IconPackBundle {
            Location = uri.AbsoluteUri,
            Document = document,
            Icons = icons,
            SkippedIcons = skipped
        };
    }

    private async Task<DefinitionIcon?> TryLoadIconAsync(
        Uri manifest, string location, CancellationToken cancellationToken
    ) {
        try {
            var uri = IconPackLocations.Icon(manifest, location);
            var bytes = await reader.ReadAsync(uri, IconFiles.MaxBytes, cancellationToken);
            return IconFiles.Detect(bytes) is { } format ? new DefinitionIcon(format, bytes) : null;
        } catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException) {
            return null;
        }
    }
}
