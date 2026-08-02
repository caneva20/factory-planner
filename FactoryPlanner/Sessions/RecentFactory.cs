namespace FactoryPlanner.Sessions;

public sealed record RecentFactory {
    public required string Path { get; init; }
    public required string Name { get; init; }
    public required DateTimeOffset OpenedAtUtc { get; init; }
}

public static class RecentFactoryHistory {
    public static IReadOnlyList<RecentFactory> Record(
        IReadOnlyList<RecentFactory> history,
        string path,
        string name,
        DateTimeOffset openedAtUtc
    ) {
        var normalizedPath = NormalizePath(path);
        var normalizedName = NormalizeName(name);

        return [
            new RecentFactory {
                Path = normalizedPath,
                Name = normalizedName,
                OpenedAtUtc = openedAtUtc
            },
            .. Normalize(history)
                .Where(recent => !PathComparer.Equals(recent.Path, normalizedPath))
        ];
    }

    public static IReadOnlyList<RecentFactory> Forget(
        IReadOnlyList<RecentFactory> history,
        string path
    ) {
        var normalizedPath = NormalizePath(path);

        return Normalize(history)
            .Where(recent => !PathComparer.Equals(recent.Path, normalizedPath))
            .ToArray();
    }

    public static IReadOnlyList<RecentFactory> Normalize(IReadOnlyList<RecentFactory> history) {
        return history
            .OrderByDescending(recent => recent.OpenedAtUtc)
            .Select(recent => recent with {
                Path = NormalizePath(recent.Path),
                Name = NormalizeName(recent.Name)
            })
            .DistinctBy(recent => recent.Path, PathComparer)
            .ToArray();
    }

    public static string NormalizePath(string path) {
        if (string.IsNullOrWhiteSpace(path)) {
            throw new ArgumentException("A recent factory path is required.", nameof(path));
        }

        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    private static string NormalizeName(string name) {
        return !string.IsNullOrWhiteSpace(name)
            ? name.Trim()
            : throw new ArgumentException("A recent factory name is required.", nameof(name));
    }

    private static StringComparer PathComparer { get; } = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;
}
