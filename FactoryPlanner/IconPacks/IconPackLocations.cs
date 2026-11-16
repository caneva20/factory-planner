using FactoryPlanner.Definitions;

namespace FactoryPlanner.IconPacks;

internal static class IconPackLocations {
    public static Uri Manifest(string location) {
        var uri = LocationResolver.FromUserInput(location);
        RequireSupported(uri);
        return uri;
    }

    public static Uri Icon(Uri manifest, string location) {
        if (!Uri.TryCreate(manifest, location, out var resolved)) {
            throw new InvalidDataException($"Invalid icon location '{location}'.");
        }

        if (resolved.Scheme == Uri.UriSchemeHttps) {
            RequireSupported(resolved);
            return resolved;
        }

        if (!manifest.IsFile || !resolved.IsFile || Uri.TryCreate(location, UriKind.Absolute, out _)
            || location.StartsWith('/') || location.StartsWith('\\')) {
            throw new InvalidDataException("Icons must use HTTPS URLs or relative paths inside a local pack.");
        }

        var root = Path.GetDirectoryName(manifest.LocalPath)
            ?? throw new InvalidDataException("The manifest must have a containing directory.");
        var path = Path.GetFullPath(resolved.LocalPath);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        if (!path.StartsWith(prefix, comparison)) {
            throw new InvalidDataException($"Icon '{location}' leaves the pack directory.");
        }

        FileSystemInfo current = new FileInfo(path);
        while (!current.FullName.Equals(root, comparison)) {
            if (current.LinkTarget is not null) {
                throw new InvalidDataException($"Icon '{location}' traverses a symbolic link.");
            }

            current = current switch {
                FileInfo file => file.Directory
                    ?? throw new InvalidDataException("The icon must have a containing directory."),
                DirectoryInfo directory => directory.Parent
                    ?? throw new InvalidDataException("The icon must remain inside the pack directory."),
                _ => throw new InvalidDataException("Invalid icon path.")
            };
        }

        return resolved;
    }

    private static void RequireSupported(Uri uri) {
        if ((!uri.IsFile && uri.Scheme != Uri.UriSchemeHttps) || uri.IsUnc
            || uri.UserInfo.Length > 0 || uri.Fragment.Length > 0) {
            throw new InvalidDataException("An icon pack location must be a local file or an HTTPS URL.");
        }
    }
}
