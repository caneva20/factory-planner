using System.Security.Cryptography;
using FactoryPlanner.Definitions;
using FactoryPlanner.Sources;

namespace FactoryPlanner.Installation;

public enum InstallAction {
    Install,
    Update,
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

    /// <summary>State of the recorded files when the plan was built. A different state at run time stops the run.</summary>
    public required string Fingerprint { get; init; }

    public required IReadOnlyList<PlanRow> Rows { get; init; }

    public static InstallPlan ForInstall(CatalogExtractor catalog, InstallRecipe recipe, string gameFolder, InstallRecord? existing) {
        var extractor = catalog.Extractor;
        var update = existing is { HasFiles: true };
        var files = update ? existing!.Files : [];
        var archive = new Uri(recipe.ArchiveUrl);
        var origin = archive.IsFile ? "a local file" : archive.Host;
        var download = new PlanRow("Download", $"{extractor.Name} extractor {extractor.Version} from {origin}");
        return new InstallPlan {
            Action = update ? InstallAction.Update : InstallAction.Install,
            GameId = extractor.GameId,
            GameName = extractor.Name,
            Version = extractor.Version,
            GameFolder = gameFolder,
            SourceName = catalog.SourceName,
            Recipe = recipe,
            RecordedFiles = files,
            Fingerprint = Fingerprints.Of(gameFolder, files),
            Rows = update
                ? [download, new PlanRow("Replace", $"The installed extractor ({existing!.Version ?? "unknown version"}) in {recipe.ExtractTo}")]
                : [download, new PlanRow("Add", $"The extractor to {recipe.ExtractTo}")]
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
