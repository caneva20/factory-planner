using System.IO.Compression;
using System.Security.Cryptography;
using FactoryPlanner.Definitions;
using FactoryPlanner.Installation;
using FactoryPlanner.Sources;

namespace FactoryPlanner.Tests.Installation;

public sealed class InstallExecutorTests : IDisposable {
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"install-executor-{Guid.NewGuid():N}");
    private readonly string _game;

    public InstallExecutorTests() {
        _game = Path.Combine(_root, "game");
        Directory.CreateDirectory(_game);
    }

    private static byte[] Zip(params (string Name, string Content)[] files) {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true)) {
            foreach (var (name, content) in files) {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(content);
            }
        }
        return stream.ToArray();
    }

    private static InstallRecipe Recipe(byte[] archive, string? sha256 = null) => new() {
        Requires = 1,
        SteamAppId = 1,
        ArchiveUrl = "https://example.org/a.zip",
        ArchiveSha256 = sha256 ?? Convert.ToHexStringLower(SHA256.HashData(archive)),
        ExtractTo = "Mods"
    };

    private static CatalogExtractor Catalog(string version) => new(
        new IndexExtractorDocument {
            GameId = "game", Name = "Game", SourceId = "game-x", Version = version,
            Download = "https://example.org/a.zip", Guide = "https://example.org/g"
        },
        new SourceRegistration { Location = "https://example.org/index.json" },
        IsDefault: true);

    private static InstallExecutor Executor(byte[] archive) => new(new FakeReader(archive));

    private string InGame(string relative) => Path.Combine(_game, relative);

    private async Task<InstallRecord> InstallAsync(params (string Name, string Content)[] files) {
        var archive = Zip(files);
        var plan = InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive), _game, null);
        return (await Executor(archive).RunAsync(new PlanApproval(plan), default))!;
    }

    [Fact]
    public async Task InstallExtractsIntoTheTargetFolderAndReturnsTheRecord() {
        var record = await InstallAsync(("Sample/a.txt", "a"), ("Sample/sub/b.txt", "b"));

        Assert.Equal("a", File.ReadAllText(InGame("Mods/Sample/a.txt")));
        Assert.Equal("b", File.ReadAllText(InGame("Mods/Sample/sub/b.txt")));
        Assert.Equal("game", record.GameId);
        Assert.Equal("1.0.0", record.Version);
        Assert.Equal(_game, record.GameFolder);
        Assert.Equal(["Mods/Sample/a.txt", "Mods/Sample/sub/b.txt"], record.Files.Order());
        Assert.DoesNotContain(Directory.GetDirectories(_game), folder => Path.GetFileName(folder).StartsWith(".factoryplanner-"));
    }

    [Fact]
    public async Task AGameFolderWithATrailingSeparatorInstallsNormally() {
        var archive = Zip(("Sample/a.txt", "a"));
        var folder = _game + Path.DirectorySeparatorChar;
        var plan = InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive), folder, null);

        await Executor(archive).RunAsync(new PlanApproval(plan), default);

        Assert.Equal("a", File.ReadAllText(InGame("Mods/Sample/a.txt")));
    }

    [Fact]
    public async Task ADownloadThatDoesNotMatchTheHashChangesNothing() {
        var archive = Zip(("Sample/a.txt", "a"));
        var plan = InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive, new string('0', 64)), _game, null);

        var stop = await Assert.ThrowsAsync<InstallStoppedException>(
            () => Executor(archive).RunAsync(new PlanApproval(plan), default));

        Assert.Equal(StopReason.Blocked, stop.Reason);
        Assert.Empty(Directory.GetFileSystemEntries(_game));
    }

    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("Sample/../../evil.txt")]
    public async Task AnEntryOutsideTheGameFolderChangesNothing(string entry) {
        var archive = Zip((entry, "x"));
        var plan = InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive), _game, null);

        var stop = await Assert.ThrowsAsync<InstallStoppedException>(
            () => Executor(archive).RunAsync(new PlanApproval(plan), default));

        Assert.Equal(StopReason.Blocked, stop.Reason);
        Assert.Empty(Directory.GetFileSystemEntries(_game));
        Assert.False(File.Exists(Path.Combine(_root, "evil.txt")));
    }

    [Fact]
    public async Task AnEmptyArchiveIsBlocked() {
        var archive = Zip();
        var plan = InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive), _game, null);

        var stop = await Assert.ThrowsAsync<InstallStoppedException>(
            () => Executor(archive).RunAsync(new PlanApproval(plan), default));

        Assert.Equal(StopReason.Blocked, stop.Reason);
    }

    [Fact]
    public async Task FilesTheAppDidNotInstallAreNeverOverwritten() {
        Directory.CreateDirectory(InGame("Mods/Sample"));
        File.WriteAllText(InGame("Mods/Sample/a.txt"), "by hand");
        var archive = Zip(("Sample/a.txt", "a"));
        var plan = InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive), _game, null);

        var stop = await Assert.ThrowsAsync<InstallStoppedException>(
            () => Executor(archive).RunAsync(new PlanApproval(plan), default));

        Assert.Equal(StopReason.Conflict, stop.Reason);
        Assert.Equal(["Mods/Sample/a.txt"], stop.Files);
        Assert.Equal("by hand", File.ReadAllText(InGame("Mods/Sample/a.txt")));
    }

    [Fact]
    public async Task ApprovedReplacementsOverwriteFilesTheAppDidNotInstall() {
        Directory.CreateDirectory(InGame("Mods/Sample"));
        File.WriteAllText(InGame("Mods/Sample/a.txt"), "by hand");
        var archive = Zip(("Sample/a.txt", "a"), ("Sample/b.txt", "b"));
        var plan = InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive), _game, null, ["Mods/Sample/a.txt"]);

        var record = await Executor(archive).RunAsync(new PlanApproval(plan), default);

        Assert.Equal("a", File.ReadAllText(InGame("Mods/Sample/a.txt")));
        Assert.Equal(["Mods/Sample/a.txt", "Mods/Sample/b.txt"], record!.Files.Order());
        Assert.Equal(["Download", "Replace"], plan.Rows.Select(row => row.Action));
    }

    [Fact]
    public async Task OnlyTheApprovedFilesMayBeReplaced() {
        Directory.CreateDirectory(InGame("Mods/Sample"));
        File.WriteAllText(InGame("Mods/Sample/a.txt"), "by hand a");
        File.WriteAllText(InGame("Mods/Sample/b.txt"), "by hand b");
        var archive = Zip(("Sample/a.txt", "a"), ("Sample/b.txt", "b"));
        var plan = InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive), _game, null, ["Mods/Sample/a.txt"]);

        var stop = await Assert.ThrowsAsync<InstallStoppedException>(
            () => Executor(archive).RunAsync(new PlanApproval(plan), default));

        Assert.Equal(StopReason.Conflict, stop.Reason);
        Assert.Equal(["Mods/Sample/b.txt"], stop.Files);
        Assert.Equal("by hand a", File.ReadAllText(InGame("Mods/Sample/a.txt")));
    }

    [Fact]
    public async Task AReplacedFileChangedAfterReviewStopsTheRun() {
        Directory.CreateDirectory(InGame("Mods/Sample"));
        File.WriteAllText(InGame("Mods/Sample/a.txt"), "by hand");
        var archive = Zip(("Sample/a.txt", "a"));
        var plan = InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive), _game, null, ["Mods/Sample/a.txt"]);
        File.WriteAllText(InGame("Mods/Sample/a.txt"), "edited after review");

        var stop = await Assert.ThrowsAsync<InstallStoppedException>(
            () => Executor(archive).RunAsync(new PlanApproval(plan), default));

        Assert.Equal(StopReason.Changed, stop.Reason);
        Assert.Equal("edited after review", File.ReadAllText(InGame("Mods/Sample/a.txt")));
    }

    [Fact]
    public async Task ReinstallRestoresRecordedFilesAtTheSameVersion() {
        var record = await InstallAsync(("Sample/a.txt", "a"));
        File.WriteAllText(InGame("Mods/Sample/a.txt"), "broken");
        var archive = Zip(("Sample/a.txt", "a"));
        var plan = InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive), _game, record, reinstall: true);

        await Executor(archive).RunAsync(new PlanApproval(plan), default);

        Assert.Equal(InstallAction.Reinstall, plan.Action);
        Assert.Equal("a", File.ReadAllText(InGame("Mods/Sample/a.txt")));
    }

    [Fact]
    public async Task AnApprovalRunsOnlyOnce() {
        var archive = Zip(("Sample/a.txt", "a"));
        var approval = new PlanApproval(InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive), _game, null));
        var executor = Executor(archive);

        await executor.RunAsync(approval, default);

        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.RunAsync(approval, default));
    }

    [Fact]
    public async Task AnApprovalIsSpentEvenWhenTheRunStops() {
        var archive = Zip(("Sample/a.txt", "a"));
        var approval = new PlanApproval(InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive, new string('0', 64)), _game, null));
        var executor = Executor(archive);

        await Assert.ThrowsAsync<InstallStoppedException>(() => executor.RunAsync(approval, default));

        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.RunAsync(approval, default));
    }

    [Fact]
    public async Task UpdateReplacesRecordedFilesAndDropsOnesTheNewVersionLacks() {
        var record = await InstallAsync(("Sample/a.txt", "old"), ("Sample/b.txt", "gone"));
        var archive = Zip(("Sample/a.txt", "new"), ("Sample/c.txt", "added"));
        var plan = InstallPlan.ForInstall(Catalog("2.0.0"), Recipe(archive), _game, record);

        var updated = await Executor(archive).RunAsync(new PlanApproval(plan), default);

        Assert.Equal(InstallAction.Update, plan.Action);
        Assert.Equal("new", File.ReadAllText(InGame("Mods/Sample/a.txt")));
        Assert.Equal("added", File.ReadAllText(InGame("Mods/Sample/c.txt")));
        Assert.False(File.Exists(InGame("Mods/Sample/b.txt")));
        Assert.Equal("2.0.0", updated!.Version);
        Assert.Equal(["Mods/Sample/a.txt", "Mods/Sample/c.txt"], updated.Files.Order());
    }

    [Fact]
    public async Task ARecordedFileChangedAfterReviewStopsTheRunWithoutChangingAnything() {
        var record = await InstallAsync(("Sample/a.txt", "old"));
        var archive = Zip(("Sample/a.txt", "new"));
        var plan = InstallPlan.ForInstall(Catalog("2.0.0"), Recipe(archive), _game, record);
        File.WriteAllText(InGame("Mods/Sample/a.txt"), "edited after review");

        var stop = await Assert.ThrowsAsync<InstallStoppedException>(
            () => Executor(archive).RunAsync(new PlanApproval(plan), default));

        Assert.Equal(StopReason.Changed, stop.Reason);
        Assert.Equal("edited after review", File.ReadAllText(InGame("Mods/Sample/a.txt")));
    }

    [Fact]
    public async Task ARecordedFileDeletedAfterReviewStopsTheRun() {
        var record = await InstallAsync(("Sample/a.txt", "old"));
        var archive = Zip(("Sample/a.txt", "new"));
        var plan = InstallPlan.ForInstall(Catalog("2.0.0"), Recipe(archive), _game, record);
        File.Delete(InGame("Mods/Sample/a.txt"));

        var stop = await Assert.ThrowsAsync<InstallStoppedException>(
            () => Executor(archive).RunAsync(new PlanApproval(plan), default));

        Assert.Equal(StopReason.Changed, stop.Reason);
        Assert.False(File.Exists(InGame("Mods/Sample/a.txt")));
    }

    [Fact]
    public async Task AGameFolderThatVanishedStopsTheRun() {
        var archive = Zip(("Sample/a.txt", "a"));
        var plan = InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive), _game, null);
        Directory.Delete(_game);

        var stop = await Assert.ThrowsAsync<InstallStoppedException>(
            () => Executor(archive).RunAsync(new PlanApproval(plan), default));

        Assert.Equal(StopReason.Changed, stop.Reason);
    }

    [Fact]
    public async Task AFileInUseStopsTheRunWithoutChangingAnything() {
        var record = await InstallAsync(("Sample/a.txt", "old"));
        var archive = Zip(("Sample/a.txt", "new"));
        var plan = InstallPlan.ForInstall(Catalog("2.0.0"), Recipe(archive), _game, record);

        using (new FileStream(InGame("Mods/Sample/a.txt"), FileMode.Open, FileAccess.Read, FileShare.Read)) {
            var stop = await Assert.ThrowsAsync<InstallStoppedException>(
                () => Executor(archive).RunAsync(new PlanApproval(plan), default));

            Assert.Equal(StopReason.InUse, stop.Reason);
        }

        Assert.Equal("old", File.ReadAllText(InGame("Mods/Sample/a.txt")));
    }

    [Fact]
    public async Task RemoveDeletesOnlyRecordedFilesAndTheFoldersTheyLeaveEmpty() {
        var record = await InstallAsync(("Sample/a.txt", "a"), ("Sample/sub/b.txt", "b"));
        File.WriteAllText(InGame("Mods/Other.txt"), "someone else's");
        var plan = InstallPlan.ForRemove(Catalog("1.0.0").Extractor, record);

        var result = await Executor([]).RunAsync(new PlanApproval(plan), default);

        Assert.Null(result);
        Assert.False(Directory.Exists(InGame("Mods/Sample")));
        Assert.True(File.Exists(InGame("Mods/Other.txt")));
        Assert.True(Directory.Exists(InGame("Mods")));
    }

    [Fact]
    public async Task RemoveKeepsTheTopLevelFolderEvenWhenItEndsUpEmpty() {
        var record = await InstallAsync(("Sample/a.txt", "a"));
        var plan = InstallPlan.ForRemove(Catalog("1.0.0").Extractor, record);

        await Executor([]).RunAsync(new PlanApproval(plan), default);

        Assert.True(Directory.Exists(InGame("Mods")));
        Assert.False(Directory.Exists(InGame("Mods/Sample")));
    }

    [Fact]
    public async Task RemoveToleratesFilesAndFoldersDeletedByHand() {
        var record = await InstallAsync(("Sample/a.txt", "a"), ("Sample/sub/b.txt", "b"));
        File.Delete(InGame("Mods/Sample/a.txt"));
        Directory.Delete(InGame("Mods/Sample/sub"), recursive: true);
        var plan = InstallPlan.ForRemove(Catalog("1.0.0").Extractor, record);

        await Executor([]).RunAsync(new PlanApproval(plan), default);

        Assert.False(Directory.Exists(InGame("Mods/Sample")));
    }

    [Fact]
    public async Task RemoveToleratesAFolderDeletedByHand() {
        var record = await InstallAsync(("Sample/a.txt", "a"));
        Directory.Delete(InGame("Mods/Sample"), recursive: true);
        var plan = InstallPlan.ForRemove(Catalog("1.0.0").Extractor, record);

        var result = await Executor([]).RunAsync(new PlanApproval(plan), default);

        Assert.Null(result);
    }

    [Fact]
    public async Task ARecordHasFilesOnDiskUntilTheyAreAllDeleted() {
        var record = await InstallAsync(("Sample/a.txt", "a"), ("Sample/b.txt", "b"));
        Assert.True(record.HasFilesOnDisk());

        File.Delete(InGame("Mods/Sample/a.txt"));
        Assert.True(record.HasFilesOnDisk());

        Directory.Delete(_game, recursive: true);
        Assert.False(record.HasFilesOnDisk());
    }

    [Fact]
    public async Task RemoveStopsWhenARecordedFileChanged() {
        var record = await InstallAsync(("Sample/a.txt", "a"));
        var plan = InstallPlan.ForRemove(Catalog("1.0.0").Extractor, record);
        File.WriteAllText(InGame("Mods/Sample/a.txt"), "edited");

        var stop = await Assert.ThrowsAsync<InstallStoppedException>(
            () => Executor([]).RunAsync(new PlanApproval(plan), default));

        Assert.Equal(StopReason.Changed, stop.Reason);
        Assert.True(File.Exists(InGame("Mods/Sample/a.txt")));
    }

    [Fact]
    public async Task ThePlanListsPlainActions() {
        var archive = Zip(("Sample/a.txt", "a"));
        var install = InstallPlan.ForInstall(Catalog("1.0.0"), Recipe(archive), _game, null);

        Assert.Equal(InstallAction.Install, install.Action);
        Assert.Equal(["Download", "Add"], install.Rows.Select(row => row.Action));
        Assert.Contains("example.org", install.Rows[0].What);
        Assert.Null(install.SourceName);

        var record = await InstallAsync(("Sample/a.txt", "a"));
        var update = InstallPlan.ForInstall(Catalog("2.0.0"), Recipe(archive), _game, record);
        var remove = InstallPlan.ForRemove(Catalog("2.0.0").Extractor, record);

        Assert.Equal(["Download", "Replace"], update.Rows.Select(row => row.Action));
        Assert.Equal(["Delete"], remove.Rows.Select(row => row.Action));
    }

    [Fact]
    public void ALocalArchiveIsDescribedAsALocalFile() {
        var recipe = Recipe(Zip(("a", "a"))) with { ArchiveUrl = "file:///tmp/dev/a.zip" };

        var plan = InstallPlan.ForInstall(Catalog("1.0.0"), recipe, _game, null);

        Assert.Contains("a local file", plan.Rows[0].What);
    }

    public void Dispose() {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private sealed class FakeReader(byte[] content) : IContentReader {
        public Task<byte[]> ReadAsync(Uri location, int maxBytes, CancellationToken cancellationToken) =>
            Task.FromResult(content);
    }
}
