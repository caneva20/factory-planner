using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace FactoryPlanner.Installation;

/// <summary>Finds an installed Steam game's folder through the Steam libraries, including Flatpak and Proton installs.</summary>
public sealed partial class SteamLocator(IEnumerable<string> steamRoots) {
    [GeneratedRegex("\"(?<key>[^\"]*)\"\\s+\"(?<value>(?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex KeyValuePattern();

    public static SteamLocator ForCurrentOs() => new(DefaultRoots());

    public string? FindGameFolder(int appId) {
        foreach (var library in Libraries()) {
            var manifest = Path.Combine(library, "steamapps", $"appmanifest_{appId}.acf");
            if (!File.Exists(manifest)) continue;
            var installDir = ReadValues(manifest, "installdir").FirstOrDefault();
            if (string.IsNullOrWhiteSpace(installDir)) continue;
            var folder = Path.Combine(library, "steamapps", "common", installDir);
            if (Directory.Exists(folder)) return folder;
        }
        return null;
    }

    private IEnumerable<string> Libraries() {
        var seen = new HashSet<string>();
        foreach (var root in steamRoots.Where(Directory.Exists)) {
            if (seen.Add(Path.GetFullPath(root))) yield return root;
            var index = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(index)) continue;
            foreach (var library in ReadValues(index, "path").Where(Directory.Exists)) {
                if (seen.Add(Path.GetFullPath(library))) yield return library;
            }
        }
    }

    private static IEnumerable<string> ReadValues(string file, string key) {
        string text;
        try {
            text = File.ReadAllText(file);
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return [];
        }
        return KeyValuePattern().Matches(text)
            .Where(match => match.Groups["key"].Value == key)
            .Select(match => match.Groups["value"].Value.Replace(@"\\", @"\"));
    }

    private static IEnumerable<string> DefaultRoots() {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!OperatingSystem.IsWindows()) {
            return [
                Path.Combine(home, ".steam", "steam"),
                Path.Combine(home, ".local", "share", "Steam"),
                Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam")
            ];
        }
        var roots = new List<string>();
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string registered) {
            roots.Add(registered);
        }
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
        return roots;
    }
}
