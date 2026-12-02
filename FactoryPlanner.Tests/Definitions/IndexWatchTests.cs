using FactoryPlanner.Definitions;

namespace FactoryPlanner.Tests.Definitions;

public sealed class IndexWatchTests {
    private static string Index(string extractor) =>
        $$"""{"schemaVersion":1,"id":"repo","name":"Repo","extractors":[{{extractor}}]}""";

    private static string Extractor(string watch, string gameId = "game") =>
        $$"""{"gameId":"{{gameId}}","name":"Game","sourceId":"game-extractor","version":"1","download":"https://example.org/a.zip","guide":"https://example.org/g","watch":{{watch}}}""";

    private static string Folders(string folders) => $$"""{"windows":[{{folders}}],"linux":[{{folders}}]}""";

    [Fact]
    public void ParsesWatchFolders() {
        var index = RepositoryIndexParser.Parse(Index(Extractor(Folders("\"~/out\",\"/opt/out\",\"C:/out\",\"%APPDATA%/out\""))));

        Assert.Equal(4, Assert.Single(index.Extractors).Watch.Linux.Count);
    }

    [Fact]
    public void WatchDefaultsToEmpty() {
        var index = RepositoryIndexParser.Parse(Index("""{"gameId":"game","name":"Game","sourceId":"game-extractor","version":"1","download":"https://example.org/a.zip","guide":"https://example.org/g"}"""));

        Assert.Empty(Assert.Single(index.Extractors).Watch.FoldersFor(windows: false));
    }

    [Fact]
    public void IgnoresALegacyIntegrationsList() {
        var index = RepositoryIndexParser.Parse(
            """{"schemaVersion":1,"id":"repo","name":"Repo","integrations":[{"gameId":"a","linuxFolders":["/opt/a"]}],"extractors":[]}""");

        Assert.Empty(index.Extractors);
    }

    [Theory]
    [InlineData("\"out\"")]
    [InlineData("\"../out\"")]
    [InlineData("\"//host/share\"")]
    [InlineData("\"\\\\\\\\host\\\\share\"")]
    [InlineData("\"\"")]
    public void RejectsFoldersThatAreNotAbsoluteLocalPaths(string folder) {
        Assert.Throws<InvalidDataException>(() => RepositoryIndexParser.Parse(Index(Extractor(Folders(folder)))));
    }

    [Fact]
    public void FoldersFollowTheOperatingSystem() {
        var watch = new IndexWatchDocument { Windows = ["C:/Games/Extractor"], Linux = ["/opt/a", "/opt/b"] };

        Assert.Equal(["C:/Games/Extractor"], watch.FoldersFor(windows: true));
        Assert.Equal(["/opt/a", "/opt/b"], watch.FoldersFor(windows: false));
    }

    [Fact]
    public void HomeShorthandAndEnvironmentVariablesExpand() {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Environment.SetEnvironmentVariable("FP_TEST_ROOT", "/data");
        var watch = new IndexWatchDocument { Linux = ["~/.steam/Extractor", "%FP_TEST_ROOT%/out"] };

        Assert.Equal([home + "/.steam/Extractor", "/data/out"], watch.FoldersFor(windows: false));
    }

    [Fact]
    public void ShippedDefaultSourceIsValid() {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(directory.FullName, "default-source"))) directory = directory.Parent!;

        var index = RepositoryIndexParser.Parse(File.ReadAllText(Path.Combine(directory.FullName, "default-source", "index.json")));

        Assert.Equal("factory-planner", index.Id);
    }
}
