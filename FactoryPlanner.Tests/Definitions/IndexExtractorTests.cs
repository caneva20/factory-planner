using FactoryPlanner.Definitions;

namespace FactoryPlanner.Tests.Definitions;

public sealed class IndexExtractorTests {
    private static string Index(string extractors) =>
        $$"""{"schemaVersion":1,"id":"repo","name":"Repo","extractors":[{{extractors}}]}""";

    private static string Extractor(
        string gameId = "game",
        string sourceId = "game-extractor",
        string version = "1.2.3",
        string download = "https://example.org/a.zip",
        string guide = "https://example.org/guide",
        string extra = ""
    ) =>
        $$"""{{{extra}}"gameId":"{{gameId}}","name":"Game","sourceId":"{{sourceId}}","version":"{{version}}","download":"{{download}}","guide":"{{guide}}"}""";

    [Fact]
    public void ParsesExtractorsAndAllowsAnIndexWithNoOtherOffering() {
        var index = RepositoryIndexParser.Parse(Index(Extractor()));

        var extractor = Assert.Single(index.Extractors);
        Assert.Equal("game", extractor.GameId);
        Assert.Equal("game-extractor", extractor.SourceId);
        Assert.Equal("1.2.3", extractor.Version);
    }

    [Fact]
    public void ShippedDefaultSourceListsFoundry() {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(directory.FullName, "default-source"))) directory = directory.Parent!;

        var index = RepositoryIndexParser.Parse(File.ReadAllText(Path.Combine(directory.FullName, "default-source", "index.json")));

        var extractor = Assert.Single(index.Extractors);
        Assert.Equal("foundry", extractor.GameId);
    }

    [Fact]
    public void IgnoresUnknownExtractorFields() {
        var index = RepositoryIndexParser.Parse(Index(Extractor(extra: "\"install\":[{\"requires\":9}],")));

        Assert.Single(index.Extractors);
    }

    [Fact]
    public void RejectsDuplicateAndInvalidIds() {
        Assert.Throws<InvalidDataException>(() => RepositoryIndexParser.Parse(Index(Extractor() + "," + Extractor())));
        Assert.Throws<InvalidDataException>(() => RepositoryIndexParser.Parse(Index(Extractor(gameId: "Bad Id"))));
        Assert.Throws<InvalidDataException>(() => RepositoryIndexParser.Parse(Index(Extractor(sourceId: "Bad Id"))));
    }

    [Fact]
    public void RejectsAnEmptyVersion() {
        Assert.Throws<InvalidDataException>(() => RepositoryIndexParser.Parse(Index(Extractor(version: ""))));
    }

    [Theory]
    [InlineData("http://example.org/a.zip")]
    [InlineData("file:///tmp/a.zip")]
    [InlineData("a.zip")]
    [InlineData("")]
    public void RejectsLinksThatAreNotAbsoluteHttps(string url) {
        Assert.Throws<InvalidDataException>(() => RepositoryIndexParser.Parse(Index(Extractor(download: url))));
        Assert.Throws<InvalidDataException>(() => RepositoryIndexParser.Parse(Index(Extractor(guide: url))));
        Assert.Throws<InvalidDataException>(() => RepositoryIndexParser.Parse(Index(Extractor(extra: $"\"art\":\"{url}\","))));
    }

    [Fact]
    public void ArtIsOptional() {
        Assert.Null(Assert.Single(RepositoryIndexParser.Parse(Index(Extractor())).Extractors).Art);
        var withArt = RepositoryIndexParser.Parse(Index(Extractor(extra: "\"art\":\"https://example.org/art.png\",")));
        Assert.Equal("https://example.org/art.png", Assert.Single(withArt.Extractors).Art);
    }

    [Fact]
    public void ReadsTheVersionAnExportDeclares() {
        var index = RepositoryIndexParser.Parse(
            """{"schemaVersion":1,"id":"repo","name":"Repo","extractor":{"version":"0.1.0"},"games":[]}""");

        Assert.Equal("0.1.0", index.Extractor!.Version);
    }

    [Fact]
    public void RejectsAnEmptyDeclaredVersion() {
        Assert.Throws<InvalidDataException>(() => RepositoryIndexParser.Parse(
            """{"schemaVersion":1,"id":"repo","name":"Repo","extractor":{"version":" "},"games":[]}"""));
    }

    [Theory]
    [InlineData("0.2.0", "0.1.0", true)]
    [InlineData("1.10.0", "1.9.0", true)]
    [InlineData("0.1.0", "0.1.0", false)]
    [InlineData("0.1.0", "0.2.0", false)]
    [InlineData("0.2.0", "nightly", false)]
    [InlineData("latest", "0.1.0", false)]
    public void ComparesVersionsAsDottedNumbers(string catalog, string installed, bool newer) {
        Assert.Equal(newer, ExtractorVersions.IsNewer(catalog, installed));
    }
}
