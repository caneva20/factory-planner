using System.Security.Cryptography;
using FactoryPlanner.Definitions;
using FactoryPlanner.Sources;

namespace FactoryPlanner.Installation;

public enum InstallAction {
    Install,
    Update,
    Reinstall,
    Remove
}

/// <summary>One line of the review: a major action in plain words.</summary>
public sealed record PlanRow(string Action, string What);

/// <summary>
/// What the user reviews and the executor runs. The executor works from this object and does not re-derive steps
/// from the recipe.
/// </summary>
public sealed record InstallPlan {
    public required InstallAction Action { get; init; }
    public required string GameId { get; init; }
    public required string GameName { get; init; }
    public required string Version { get; init; }
    public required string GameFolder { get; init; }

    /// <summary>Name of the source that offers the extractor. Null for the default source.</summary>
    public string? SourceName { get; init; }

    /// <summary>Null for Remove.</summary>
    public InstallRecipe? Recipe { get; init; }

    /// <summary>Files from the install record, relative to the game folder. Update replaces them; Remove deletes them.</summary>
    public IReadOnlyList<string> RecordedFiles { get; init; } = [];

    /// <summary>
    /// Files the app did not install that the user approved replacing, relative to the game folder.
    /// The run overwrites exactly these and stops on any other unrecorded file.
    /// </summary>
    public IReadOnlyList<string> ReplaceFiles { get; init; } = [];

    /// <summary>Recorded files plus the approved replacements: everything the run may touch that already exists.</summary>
    public IEnumerable<string> TrackedFiles => RecordedFiles.Concat(ReplaceFiles);

    /// <summary>State of the tracked files when the plan was built. A different state at run time stops the run.</summary>
    public required string Fingerprint { get; init; }

    public required IReadOnlyList<PlanRow> Rows { get; init; }

    public static InstallPlan ForInstall(
        CatalogExtractor catalog,
        InstallRecipe recipe,
        string gameFolder,
        InstallRecord? existing,
        IReadOnlyList<string>? replace = null,
        bool reinstall = false
    ) {
        var replaced = replace ?? [];
        var extractor = catalog.Extractor;
        var update = existing is { HasFiles: true };
        var files = update ? existing!.Files : [];
        var archive = new Uri(recipe.ArchiveUrl);
        var origin = archive.IsFile ? "a local file" : archive.Host;
        var download = new PlanRow("Download", $"{extractor.Name} extractor {extractor.Version} from {origin}");
        return new InstallPlan {
            Action = !update ? InstallAction.Install : reinstall ? InstallAction.Reinstall : InstallAction.Update,
            GameId = extractor.GameId,
            GameName = extractor.Name,
            Version = extractor.Version,
            GameFolder = gameFolder,
            SourceName = catalog.SourceName,
            Recipe = recipe,
            RecordedFiles = files,
            ReplaceFiles = replaced,
            Fingerprint = Fingerprints.Of(gameFolder, files.Concat(replaced)),
            Rows = [
                download,
                .. update
                    ? [new PlanRow("Replace", $"The installed extractor ({existing!.Version ?? "unknown version"}) in {recipe.ExtractTo}")]
                    : replaced.Count == 0 ? [new PlanRow("Add", $"The extractor to {recipe.ExtractTo}")] : (PlanRow[])[],
                .. replaced.Count == 0 ? (PlanRow[])[] : [new PlanRow("Replace", $"{replaced.Count} files that are already there")]
            ]
        };
    }

    public static InstallPlan ForRemove(IndexExtractorDocument extractor, InstallRecord record) => new() {
        Action = InstallAction.Remove,
        GameId = extractor.GameId,
        GameName = extractor.Name,
        Version = record.Version ?? extractor.Version,
        GameFolder = record.GameFolder!,
        RecordedFiles = record.Files,
        Fingerprint = Fingerprints.Of(record.GameFolder!, record.Files),
        Rows = [new PlanRow("Delete", "The files the extractor installed")]
    };
}

/// <summary>Approval of one plan. It can be used once.</summary>
public sealed class PlanApproval(InstallPlan plan) {
    private int _used;

    public InstallPlan Plan { get; } = plan;

    internal InstallPlan Consume() =>
        Interlocked.Exchange(ref _used, 1) == 0
            ? Plan
            : throw new InvalidOperationException("This approval was already used.");
}

internal static class Fingerprints {
    /// <summary>Hashes the path, size and modified time of each file; a missing file counts as its own state.</summary>
    public static string Of(string gameFolder, IEnumerable<string> files) {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in files.Order(StringComparer.Ordinal)) {
            var info = new FileInfo(Path.Combine(gameFolder, file));
            var state = info.Exists ? $"{file}|{info.Length}|{info.LastWriteTimeUtc.Ticks}" : $"{file}|missing";
            hash.AppendData(System.Text.Encoding.UTF8.GetBytes(state + "\n"));
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
