namespace FactoryPlanner.Persistence;

/// <summary>Derives a factory folder name that Windows, macOS and Linux all accept.</summary>
public static class FactoryFolderName {
    private const char Replacement = '-';

    private static readonly HashSet<char> InvalidCharacters = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase) {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    /// <returns>The folder name, or an empty string when <paramref name="factoryName"/> has nothing usable.</returns>
    public static string From(string factoryName) {
        var replaced = new string(factoryName
            .Select(character => char.IsControl(character) || InvalidCharacters.Contains(character) ? Replacement : character)
            .ToArray());
        var folderName = replaced.Trim().TrimEnd('.', ' ');
        var stem = folderName.Split('.')[0];

        // Windows reserves device names with any extension, so the suffix goes before the first dot.
        return ReservedNames.Contains(stem.TrimEnd(' ')) ? folderName.Insert(stem.Length, "_") : folderName;
    }
}
