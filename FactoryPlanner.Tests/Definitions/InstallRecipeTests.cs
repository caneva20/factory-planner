using System.Text.Json;
using FactoryPlanner.Definitions;

namespace FactoryPlanner.Tests.Definitions;

public sealed class InstallRecipeTests {
    private static readonly Uri Remote = new("https://example.org/index.json");
    private static readonly Uri Local = new("file:///tmp/dev/index.json");
    private static readonly string Hash = new('a', 64);

    private static JsonElement Recipe(
        int requires = 1,
        string archiveUrl = "https://example.org/a.zip",
        string? sha256 = null,
        string extractTo = "Mods",
        string extra = "",
        string locate = """{"steam":{"appId":983870}}""",
        string? launch = """{"steam":{"appId":983870}}"""
    ) {
        var launchPart = launch is null ? "" : $",\"launch\":{launch}";
        var json = $$"""
            {"requires":{{requires}},"locate":{{locate}},
             "archive":{"url":"{{archiveUrl}}","sha256":"{{sha256 ?? Hash}}"},
             "extractTo":"{{extractTo}}"{{launchPart}}{{extra}}}
            """;
        return JsonDocument.Parse(json).RootElement.Clone();
    }

    private static JsonElement Raw(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public void ParsesAValidRecipe() {
        var recipe = InstallRecipes.TryParse(Recipe(), Remote);

        Assert.NotNull(recipe);
        Assert.Equal(1, recipe.Requires);
        Assert.Equal(983870, recipe.SteamAppId);
        Assert.Equal(983870, recipe.LaunchSteamAppId);
        Assert.Equal("https://example.org/a.zip", recipe.ArchiveUrl);
        Assert.Equal(Hash, recipe.ArchiveSha256);
        Assert.Equal("Mods", recipe.ExtractTo);
    }

    [Fact]
    public void LaunchIsOptional() {
        var recipe = InstallRecipes.TryParse(Recipe(launch: null), Remote);

        Assert.NotNull(recipe);
        Assert.Null(recipe.LaunchSteamAppId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void ARecipeNeedingAnotherVocabularyIsUnsupported(int requires) {
        Assert.Null(InstallRecipes.TryParse(Recipe(requires: requires), Remote));
    }

    [Fact]
    public void AnUnknownFieldMakesTheWholeRecipeUnsupported() {
        Assert.Null(InstallRecipes.TryParse(Recipe(extra: ",\"postInstall\":\"run\""), Remote));
    }

    [Fact]
    public void AnUnknownLocatorIsUnsupported() {
        Assert.Null(InstallRecipes.TryParse(Recipe(locate: """{"gog":{"appId":1}}"""), Remote));
        Assert.Null(InstallRecipes.TryParse(Recipe(locate: """{"steam":{"appId":1,"branch":"beta"}}"""), Remote));
    }

    [Theory]
    [InlineData("http://example.org/a.zip")]
    [InlineData("ftp://example.org/a.zip")]
    [InlineData("a.zip")]
    public void ARemoteIndexNeedsAnAbsoluteHttpsArchive(string url) {
        Assert.Null(InstallRecipes.TryParse(Recipe(archiveUrl: url), Remote));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ABCDEF")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaZ")]
    public void ABadHashIsUnsupported(string sha256) {
        Assert.Null(InstallRecipes.TryParse(Recipe(sha256: sha256), Remote));
    }

    [Theory]
    [InlineData("../Mods")]
    [InlineData("Mods/../../x")]
    [InlineData("/Mods")]
    [InlineData("C:/Mods")]
    [InlineData("Mods\\\\x")]
    [InlineData("")]
    public void AnExtractPathMustStayInsideTheGameFolder(string extractTo) {
        Assert.Null(InstallRecipes.TryParse(Recipe(extractTo: extractTo), Remote));
    }

    [Fact]
    public void ALocalIndexMayPointToAFileBesideIt() {
        var recipe = InstallRecipes.TryParse(Recipe(archiveUrl: "sample/Sample.zip"), Local);

        Assert.NotNull(recipe);
        Assert.Equal("file:///tmp/dev/sample/Sample.zip", recipe.ArchiveUrl);
    }

    [Theory]
    [InlineData("../Sample.zip")]
    [InlineData("/etc/passwd")]
    public void ALocalRelativeArchiveCannotEscapeTheIndexFolder(string url) {
        Assert.Null(InstallRecipes.TryParse(Recipe(archiveUrl: url), Local));
    }

    [Theory]
    [InlineData("Mods//Sample/", "Mods/Sample")]
    [InlineData("Mods", "Mods")]
    public void NormalizesRelativePaths(string path, string expected) {
        Assert.True(InstallRecipes.TryNormalizeRelative(path, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Fact]
    public void SelectSkipsUnsupportedRecipes() {
        var selected = InstallRecipes.Select([Recipe(requires: 5), Recipe(archiveUrl: "http://x/a.zip"), Recipe()], Remote);

        Assert.NotNull(selected);
        Assert.Equal(1, selected.Requires);
    }

    [Fact]
    public void SelectReturnsNullWhenNothingIsSupported() {
        Assert.Null(InstallRecipes.Select([Recipe(requires: 2)], Remote));
        Assert.Null(InstallRecipes.Select([], Remote));
        Assert.Null(InstallRecipes.Select([Raw("42"), Raw("null")], Remote));
    }

    [Fact]
    public void AnIndexWithABrokenRecipeStillParses() {
        var index = RepositoryIndexParser.Parse("""
            {"schemaVersion":1,"id":"r","name":"R","extractors":[{
              "gameId":"game","name":"Game","sourceId":"game-x","version":"1.0.0",
              "download":"https://example.org/a.zip","guide":"https://example.org/g",
              "install":[{"requires":9,"surprise":true}]}]}
            """);

        var extractor = Assert.Single(index.Extractors);
        Assert.Single(extractor.Install);
        Assert.Null(InstallRecipes.Select(extractor.Install, Remote));
    }
}
