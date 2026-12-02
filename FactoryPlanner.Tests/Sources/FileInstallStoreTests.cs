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
