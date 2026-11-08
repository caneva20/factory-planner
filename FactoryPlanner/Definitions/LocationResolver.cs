namespace FactoryPlanner.Definitions;

public static class LocationResolver {
    /// <summary>Turns a user-supplied URL or local path into an absolute URI.</summary>
    public static Uri FromUserInput(string location) {
        RequireText(location);

        if (location.Contains("://", StringComparison.Ordinal)) {
            return Uri.TryCreate(location, UriKind.Absolute, out var absolute)
                ? absolute
                : throw new InvalidDataException($"'{location}' is not a valid location.");
        }

        return new Uri(Path.GetFullPath(location));
    }

    /// <summary>
    /// Resolves a location written in a repository file. Relative locations resolve against
    /// <paramref name="containingFile"/> and must stay inside <paramref name="root"/>.
    /// </summary>
    public static Uri Resolve(Uri containingFile, string location, Uri root) {
        RequireText(location);

        if (location.Contains("://", StringComparison.Ordinal)) {
            return FromUserInput(location);
        }

        if (!Uri.TryCreate(containingFile, location, out var resolved)) {
            throw new InvalidDataException($"'{location}' is not a valid location.");
        }

        return resolved.AbsoluteUri.StartsWith(root.AbsoluteUri, StringComparison.Ordinal)
            ? resolved
            : throw new InvalidDataException($"'{location}' leaves the repository root.");
    }

    public static Uri RootOf(Uri indexLocation) => new(indexLocation, ".");

    private static void RequireText(string location) {
        if (location.AsSpan().Trim().Length == 0) {
            throw new InvalidDataException("A location is required.");
        }
    }
}
