using FactoryPlanner.Sources;

namespace FactoryPlanner.Tests.Sources;

public sealed class FileInstallStoreTests : IDisposable {
    private readonly string _root = Path.Combine("/tmp/opencode", $"install-store-{Guid.NewGuid():N}");

    private FileInstallStore Store() => new(Path.Combine(_root, "installs.json"));

    [Fact]
    public void ALackingFileHasNoRecords() {
        Assert.Empty(Store().Load());
    }

    [Fact]
    public void RecordsRoundTrip() {
        Store().Save([new InstallRecord { GameId = "foundry" }]);

        Assert.Equal("foundry", Assert.Single(Store().Load()).GameId);
    }

    [Fact]
    public void RecordsKeepTheirVersionFolderAndFiles() {
        Store().Save([new InstallRecord {
            GameId = "foundry", Version = "0.1.0", GameFolder = "/games/foundry", Files = ["Mods/X/a.dll", "Mods/X/b.json"]
        }]);

        var record = Assert.Single(Store().Load());
        Assert.Equal("0.1.0", record.Version);
        Assert.Equal("/games/foundry", record.GameFolder);
        Assert.Equal(["Mods/X/a.dll", "Mods/X/b.json"], record.Files);
        Assert.True(record.HasFiles);
    }

    [Fact]
    public void ARecordWithoutFilesIsALegacyMarker() {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "installs.json"), """[{"gameId":"foundry"}]""");

        var record = Assert.Single(Store().Load());

        Assert.False(record.HasFiles);
        Assert.Null(record.Version);
        Assert.Empty(record.Files);
    }

    [Theory]
    [InlineData("""[{"gameId":"Bad Id"}]""")]
    [InlineData("""[{"gameId":"a"},{"gameId":"a"}]""")]
    [InlineData("[null]")]
    public void RejectsInvalidRecords(string json) {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "installs.json"), json);

        Assert.ThrowsAny<Exception>(() => Store().Load());
    }

    public void Dispose() {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
