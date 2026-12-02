using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;
using FactoryPlanner.Sources;

namespace FactoryPlanner.Tests.Sources;

public sealed class ExtractorCatalogTests : IDisposable {
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"extractor-catalog-{Guid.NewGuid():N}");
    private readonly HttpClient _http = new();

    public ExtractorCatalogTests() => Directory.CreateDirectory(_root);

    private SourceLibrary CreateLibrary(params string[] defaults) => new(
        new ContentReader(_http), new FileSourceStore(Path.Combine(_root, "registry.json")),
        new FileIconPackStore(Path.Combine(_root, "cache")), defaults);

    private string WriteIndex(string file, string id, string name, params string[] gameIds) {
        var hash = new string('a', 64);
        var entries = string.Join(",", gameIds.Select(gameId => $$$"""
            {"gameId":"{{{gameId}}}","name":"{{{gameId}}}","sourceId":"{{{gameId}}}-x","version":"1.0.0",
             "download":"https://example.org/{{{gameId}}}.zip","guide":"https://example.org/g",
             "install":[{"requires":1,"locate":{"steam":{"appId":1}},
               "archive":{"url":"{{{id}}}.zip","sha256":"{{{hash}}}"},"extractTo":"Mods"}]}
            """));
        var path = Path.Combine(_root, file);
        File.WriteAllText(path, $$"""{"schemaVersion":1,"id":"{{id}}","name":"{{name}}","extractors":[{{entries}}]}""");
        return path;
    }

    private static Task<bool> Approve(RepositoryIndexDocument _) => Task.FromResult(true);

    [Fact]
    public async Task ADeclinedSourceIsNotRegisteredAndOffersNothing() {
        var path = WriteIndex("extra.json", "extra", "Extra", "game");
        var library = CreateLibrary();

        var added = await library.AddAsync(path, _ => Task.FromResult(false));

        Assert.False(added);
        Assert.Empty(library.ListSources());
        Assert.Empty(library.ExtractorCatalog());
    }

    [Fact]
    public async Task AnApprovedSourceOffersItsExtractorsWithItsName() {
        var path = WriteIndex("extra.json", "extra", "Extra source", "game");
        var library = CreateLibrary();

        Assert.True(await library.AddAsync(path, Approve));

        var entry = Assert.Single(library.ExtractorCatalog());
        Assert.Equal("game", entry.Extractor.GameId);
        Assert.False(entry.IsDefault);
        Assert.Equal("Extra source", entry.SourceName);
    }

    [Fact]
    public async Task AnApprovedLocalSourceResolvesItsArchiveBesideTheIndex() {
        var path = WriteIndex("extra.json", "extra", "Extra", "game");
        var library = CreateLibrary();
        await library.AddAsync(path, Approve);

        var recipe = Assert.Single(library.ExtractorCatalog()).Recipe;

        Assert.NotNull(recipe);
        Assert.Equal(new Uri(Path.Combine(_root, "extra.zip")).AbsoluteUri, recipe.ArchiveUrl);
    }

    [Fact]
    public async Task ASourceWithoutExtractorsIsAddedWithoutAsking() {
        var path = Path.Combine(_root, "plain.json");
        File.WriteAllText(path, """{"schemaVersion":1,"id":"plain","name":"Plain","games":[]}""");
        var library = CreateLibrary();
        var asked = false;

        var added = await library.AddAsync(path, _ => {
            asked = true;
            return Task.FromResult(false);
        });

        Assert.True(added);
        Assert.False(asked);
        Assert.Single(library.ListSources());
    }

    [Fact]
    public async Task ASourceThatLaterStartsListingExtractorsStaysUnapprovedAfterRefresh() {
        var path = Path.Combine(_root, "grows.json");
        File.WriteAllText(path, """{"schemaVersion":1,"id":"grows","name":"Grows","games":[]}""");
        var library = CreateLibrary();
        await library.AddAsync(path, Approve);

        WriteIndex("grows.json", "grows", "Grows", "game");
        await library.RefreshAsync(path);

        Assert.Single(library.ListSources().Single().Index!.Extractors);
        Assert.Empty(library.ExtractorCatalog());
    }

    [Fact]
    public async Task AnApprovalSurvivesARefreshAndARestart() {
        var path = WriteIndex("extra.json", "extra", "Extra", "game");
        var library = CreateLibrary();
        await library.AddAsync(path, Approve);

        await library.RefreshAsync(path);

        Assert.Single(library.ExtractorCatalog());
        Assert.Single(CreateLibrary().ExtractorCatalog());
    }

    [Fact]
    public async Task TheDefaultSourceWinsWhenTwoSourcesListTheSameGame() {
        var added = WriteIndex("added.json", "added", "Added", "game", "other");
        var defaultPath = WriteIndex("default.json", "default", "Default", "game");
        var library = CreateLibrary(defaultPath);
        await library.RefreshAsync(defaultPath);
        await library.AddAsync(added, Approve);

        var catalog = library.ExtractorCatalog();

        Assert.Equal(["game", "other"], catalog.Select(entry => entry.Extractor.GameId).Order());
        Assert.True(catalog.Single(entry => entry.Extractor.GameId == "game").IsDefault);
        Assert.Null(catalog.Single(entry => entry.Extractor.GameId == "game").SourceName);
        Assert.Equal("Added", catalog.Single(entry => entry.Extractor.GameId == "other").SourceName);
    }

    [Fact]
    public async Task TheDefaultSourceNeedsNoApproval() {
        var defaultPath = WriteIndex("default.json", "default", "Default", "game");
        var library = CreateLibrary(defaultPath);

        await library.RefreshAsync(defaultPath);

        Assert.Single(library.ExtractorCatalog());
    }

    [Fact]
    public async Task RemovingASourceRemovesItsEntries() {
        var path = WriteIndex("extra.json", "extra", "Extra", "game");
        var library = CreateLibrary();
        await library.AddAsync(path, Approve);

        await library.RemoveAsync(path);

        Assert.Empty(library.ExtractorCatalog());
    }

    [Fact]
    public async Task DiscoveredExportsNeverContributeACatalog() {
        var folder = Path.Combine(_root, "local-sources", "exported");
        Directory.CreateDirectory(folder);
        WriteIndex(Path.Combine("local-sources", "exported", "index.json"), "exported", "Exported", "game");
        var library = CreateLibrary();

        await library.DiscoverAsync([Path.Combine(_root, "local-sources")]);

        Assert.Single(library.ListSources());
        Assert.Empty(library.ExtractorCatalog());
    }

    public void Dispose() {
        _http.Dispose();
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
