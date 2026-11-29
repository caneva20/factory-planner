using FactoryPlanner.Definitions;

namespace FactoryPlanner.Tests.Definitions;

public sealed class IndexIntegrationTests {
    private static string Index(string integrations) =>
        $$"""{"schemaVersion":1,"id":"repo","name":"Repo","integrations":[{{integrations}}]}""";

    private static string Integration(string folders, string gameId = "game") =>
        $$"""{"gameId":"{{gameId}}","windowsFolders":[{{folders}}],"linuxFolders":[{{folders}}]}""";

    [Fact]
    public void ParsesIntegrationsAndAllowsAnIndexWithNoOtherOffering() {
        var index = RepositoryIndexParser.Parse(Index(Integration("\"~/out\",\"/opt/out\",\"C:/out\",\"%APPDATA%/out\"")));

        var integration = Assert.Single(index.Integrations);
        Assert.Equal("game", integration.GameId);
        Assert.Equal(4, integration.LinuxFolders.Count);
    }

    [Fact]
    public void ShippedDefaultSourceIsValid() {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(directory.FullName, "default-source"))) directory = directory.Parent!;

        var index = RepositoryIndexParser.Parse(File.ReadAllText(Path.Combine(directory.FullName, "default-source", "index.json")));

        Assert.Equal("factory-planner", index.Id);
    }

    [Theory]
    [InlineData("\"out\"")]
    [InlineData("\"../out\"")]
    [InlineData("\"//host/share\"")]
    [InlineData("\"\\\\\\\\host\\\\share\"")]
    [InlineData("\"\"")]
    public void RejectsFoldersThatAreNotAbsoluteLocalPaths(string folder) {
        Assert.Throws<InvalidDataException>(() => RepositoryIndexParser.Parse(Index(Integration(folder))));
    }

    [Fact]
    public void RejectsDuplicateAndInvalidGameIds() {
        Assert.Throws<InvalidDataException>(() =>
            RepositoryIndexParser.Parse(Index(Integration("\"/a\"") + "," + Integration("\"/b\""))));
        Assert.Throws<InvalidDataException>(() =>
            RepositoryIndexParser.Parse(Index(Integration("\"/a\"", gameId: "Bad Id"))));
    }

    [Fact]
    public void FoldersFollowTheOperatingSystem() {
        var integration = new IndexIntegrationDocument {
            GameId = "game", WindowsFolders = ["C:/Games/Extractor"], LinuxFolders = ["/opt/a", "/opt/b"]
        };

        Assert.Equal(["C:/Games/Extractor"], integration.FoldersFor(windows: true));
        Assert.Equal(["/opt/a", "/opt/b"], integration.FoldersFor(windows: false));
    }

    [Fact]
    public void HomeShorthandAndEnvironmentVariablesExpand() {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Environment.SetEnvironmentVariable("FP_TEST_ROOT", "/data");
        var integration = new IndexIntegrationDocument {
            GameId = "game", LinuxFolders = ["~/.steam/Extractor", "%FP_TEST_ROOT%/out"]
        };

        Assert.Equal([home + "/.steam/Extractor", "/data/out"], integration.FoldersFor(windows: false));
    }
}
