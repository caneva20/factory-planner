using System.IO.Compression;
using System.Security.Cryptography;
using FactoryPlanner.Definitions;
using FactoryPlanner.Sources;

namespace FactoryPlanner.Installation;

public enum StopReason {
    /// <summary>The game folder or the installed files differ from what the user reviewed.</summary>
    Changed,

    /// <summary>The download or the target cannot be used. Reviewing again does not help.</summary>
    Blocked,

    /// <summary>A file to replace or delete is open in another program, usually the running game.</summary>
    InUse,

    /// <summary>Files the app did not install are where the extractor goes. The user reviews replacing them.</summary>
    Conflict
}

/// <summary>The run stopped before it changed anything. The user reviews again.</summary>
public sealed class InstallStoppedException(StopReason reason, string message, IReadOnlyList<string>? files = null) : Exception(message) {
    public StopReason Reason { get; } = reason;

    /// <summary>For <see cref="StopReason.Conflict"/>: the files in the way, relative to the game folder.</summary>
    public IReadOnlyList<string> Files { get; } = files ?? [];
}

/// <summary>Runs exactly the approved plan. Every check happens before the game folder is touched.</summary>
public sealed class InstallExecutor(IContentReader reader) {
    private const int MaxArchiveBytes = 64 * 1024 * 1024;

    /// <summary>Returns the install record for Install and Update, and null for Remove.</summary>
    /// <exception cref="InstallStoppedException">The run differs from the review; nothing was changed.</exception>
    public async Task<InstallRecord?> RunAsync(PlanApproval approval, CancellationToken cancellationToken) {
        var plan = approval.Consume();
        EnsureUnchanged(plan);

        if (plan.Action == InstallAction.Remove) {
            EnsureUnlocked(plan.GameFolder, plan.RecordedFiles);
            Delete(plan.GameFolder, plan.RecordedFiles);
            return null;
        }

        var recipe = plan.Recipe!;
        var archive = await reader.ReadAsync(new Uri(recipe.ArchiveUrl), MaxArchiveBytes, cancellationToken);
        if (Convert.ToHexStringLower(SHA256.HashData(archive)) != recipe.ArchiveSha256) {
            throw new InstallStoppedException(StopReason.Blocked, "The download does not match the published file.");
        }

        using var zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read);
        var entries = Targets(plan, recipe, zip);
        var files = entries.Select(entry => entry.Relative).ToArray();
        EnsureNoForeignFiles(plan, files);
        EnsureUnlocked(plan.GameFolder, plan.TrackedFiles.Concat(files).Where(file => File.Exists(Path.Combine(plan.GameFolder, file))));

        Replace(plan, entries);
        return new InstallRecord { GameId = plan.GameId, Version = plan.Version, GameFolder = plan.GameFolder, Files = files };
    }

    private static void EnsureUnchanged(InstallPlan plan) {
        if (!Directory.Exists(plan.GameFolder) || Fingerprints.Of(plan.GameFolder, plan.TrackedFiles) != plan.Fingerprint) {
            throw new InstallStoppedException(StopReason.Changed, "The game folder changed.");
        }
    }

    private static List<(string Relative, ZipArchiveEntry Entry)> Targets(InstallPlan plan, InstallRecipe recipe, ZipArchive zip) {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(plan.GameFolder)) + Path.DirectorySeparatorChar;
        var targets = new List<(string, ZipArchiveEntry)>();
        foreach (var entry in zip.Entries.Where(entry => entry.Name.Length > 0)) {
            if (!InstallRecipes.TryNormalizeRelative($"{recipe.ExtractTo}/{entry.FullName}", out var relative)
                || !Path.GetFullPath(Path.Combine(plan.GameFolder, relative)).StartsWith(root, StringComparison.Ordinal)) {
                throw new InstallStoppedException(StopReason.Blocked, "The download contains a file outside the game folder.");
            }
            targets.Add((relative, entry));
        }
        if (targets.Count == 0 || targets.Select(target => target.Item1).Distinct().Count() != targets.Count) {
            throw new InstallStoppedException(StopReason.Blocked, "The download has no usable files.");
        }
        return targets;
    }

    private static void EnsureNoForeignFiles(InstallPlan plan, IEnumerable<string> files) {
        var approved = plan.TrackedFiles.ToHashSet();
        var inTheWay = files.Where(file => !approved.Contains(file) && File.Exists(Path.Combine(plan.GameFolder, file))).ToArray();
        if (inTheWay.Length > 0) {
            throw new InstallStoppedException(StopReason.Conflict, "Files the app did not install are in the way.", inTheWay);
        }
    }

    private static void EnsureUnlocked(string gameFolder, IEnumerable<string> files) {
        foreach (var file in files) {
            var path = Path.Combine(gameFolder, file);
            if (!File.Exists(path)) continue;
            try {
                using var _ = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            } catch (IOException) {
                throw new InstallStoppedException(StopReason.InUse, $"{Path.GetFileName(path)} is in use.");
            }
        }
    }

    // Moves the old files aside and the new ones in, and puts the old ones back if anything fails.
    private static void Replace(InstallPlan plan, List<(string Relative, ZipArchiveEntry Entry)> entries) {
        var staging = Path.Combine(plan.GameFolder, $".factoryplanner-{Guid.NewGuid():N}");
        var backup = Path.Combine(staging, "old");
        var moved = new List<string>();
        var backedUp = new List<string>();
        try {
            foreach (var (relative, entry) in entries) {
                var staged = Path.Combine(staging, "new", relative);
                Directory.CreateDirectory(Path.GetDirectoryName(staged)!);
                entry.ExtractToFile(staged);
            }
            foreach (var file in plan.TrackedFiles.Where(file => File.Exists(Path.Combine(plan.GameFolder, file)))) {
                var saved = Path.Combine(backup, file);
                Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
                File.Move(Path.Combine(plan.GameFolder, file), saved);
                backedUp.Add(file);
            }
            foreach (var (relative, _) in entries) {
                var target = Path.Combine(plan.GameFolder, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Move(Path.Combine(staging, "new", relative), target);
                moved.Add(relative);
            }
        } catch {
            foreach (var file in moved) File.Delete(Path.Combine(plan.GameFolder, file));
            foreach (var file in backedUp) {
                var target = Path.Combine(plan.GameFolder, file);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Move(Path.Combine(backup, file), target, overwrite: true);
            }
            throw;
        } finally {
            Directory.Delete(staging, recursive: true);
        }
        PruneEmptyFolders(plan.GameFolder, plan.RecordedFiles.Except(moved));
    }

    private static void Delete(string gameFolder, IReadOnlyList<string> files) {
        foreach (var file in files.Select(file => Path.Combine(gameFolder, file)).Where(File.Exists)) File.Delete(file);
        PruneEmptyFolders(gameFolder, files);
    }

    // Removes folders the deleted files left empty. A top-level folder such as Mods stays.
    private static void PruneEmptyFolders(string gameFolder, IEnumerable<string> files) {
        foreach (var file in files) {
            var folder = Path.GetDirectoryName(file);
            while (!string.IsNullOrEmpty(folder) && Path.GetDirectoryName(folder) is { Length: > 0 }) {
                var path = Path.Combine(gameFolder, folder);
                if (!Directory.Exists(path) || Directory.EnumerateFileSystemEntries(path).Any()) break;
                Directory.Delete(path);
                folder = Path.GetDirectoryName(folder);
            }
        }
    }
}
