using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;
using FactoryPlanner.Serialization;
using FactoryPlanner.Sources;
using FactoryPlanner.Tests.Support;

namespace FactoryPlanner.Tests.Sources;

public sealed class SourceLibraryTests : IDisposable {
    private readonly string _root = Path.Combine("/tmp/opencode", $"source-library-{Guid.NewGuid():N}");
    private readonly HttpClient _http = new();
    private readonly DefinitionSource _definition = TestDefinitions.For(TestDefinitions.Standard).Source;

    public SourceLibraryTests() => Directory.CreateDirectory(_root);

    private SourceLibrary CreateLibrary() => new(
        new ContentReader(_http), new FileSourceStore(Path.Combine(_root, "registry.json")),
        new FileIconPackStore(Path.Combine(_root, "cache")), []);

    private string WritePack(string file, string name = "Original") {
        var pack = new IconPackDocument {
            SchemaVersion = 1, Id = "test-pack", Name = name,
            Icons = new Dictionary<string, string> { ["plate"] = "plate.svg" },
            Mappings = [new IconPackMapping {
                Target = new IconPackTarget {
                    Source = _definition.RepositoryUrl,
                    Game = _definition.Metadata.Game.GameId,
                    Version = _definition.Metadata.Game.VersionId,
                    Variant = _definition.Metadata.Game.VariantId
                },
                Items = new Dictionary<string, string> { ["plate"] = "plate" }
            }]
        };
        File.WriteAllText(Path.Combine(_root, "plate.svg"),
            """<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16"><rect width="16" height="16" fill="red"/></svg>""");
        var path = Path.Combine(_root, file);
        File.WriteAllText(path, JsonSerialization.Serialize(pack));
        return path;
    }

    private string WriteIndex(string file, string[] packs, bool definitions = false) {
        var index = new RepositoryIndexDocument {
            SchemaVersion = 1, Id = "test-source", Name = "Test source",
            Games = definitions ? [new IndexGameDocument {
                Id = "game", Name = "Game",
                Versions = [new IndexVersionDocument {
                    Id = "1", Name = "1", Variants = [new IndexVariantDocument {
                        Id = "standard", Name = "Standard",
                        Definition = new IndexDefinitionDocument { Url = "game.json", Revision = 1, Sha256 = new string('0', 64) }
                    }]
                }]
            }] : [],
            IconPacks = packs.Select(url => new IndexIconPackDocument { Url = url }).ToArray()
        };
        var path = Path.Combine(_root, file);
        File.WriteAllText(path, JsonSerialization.Serialize(index));
        return path;
    }

    [Fact]
    public async Task MultiplePacksAndIndexesRemainAvailableOfflineAfterRestart() {
        WritePack("one.json");
        WritePack("two.json", "Second");
        var path = WriteIndex("index.json", ["one.json", "two.json"]);
        var library = CreateLibrary();
        await library.AddAsync(path);
        File.Delete(path);
        File.Delete(Path.Combine(_root, "one.json"));
        File.Delete(Path.Combine(_root, "two.json"));
        File.Delete(Path.Combine(_root, "plate.svg"));

        var restarted = CreateLibrary();
        var source = Assert.Single(restarted.ListSources());
        Assert.Equal("Test source", source.Index?.Name);
        Assert.Equal(2, restarted.IconPacks.ListSources().Sources.Count);
        Assert.All(source.IconPacks, pack => Assert.NotNull(restarted.IconPacks.TryLoad(pack)));
        Assert.Empty((await restarted.LoadIndexAsync(path, default)).Document.Games);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DefinitionsOnlyAndMixedIndexesFeedDefinitionDiscovery(bool mixed) {
        if (mixed) WritePack("pack.json");
        var path = WriteIndex("index.json", mixed ? ["pack.json"] : [], definitions: true);
        var library = CreateLibrary();
        await library.AddAsync(path);
        var reader = new ContentReader(_http);
        var games = new RepositoryGameSource(
            new DefinitionRepositoryClient(reader, new FileDefinitionCache(Path.Combine(_root, "definitions")), new IconService(reader)),
            () => library.Locations, new Version(1, 0), library.LoadIndexAsync);
        File.Delete(path);
        var listing = await games.ListGamesAsync();
        Assert.Single(Assert.Single(listing.Repositories).Offerings);
        Assert.Equal(mixed ? 1 : 0, library.IconPacks.ListSources().Sources.Count);
    }

    [Fact]
    public async Task FailedRefreshAndCancellationKeepTheWholeSourceAndPinnedSelection() {
        WritePack("pack.json");
        var path = WriteIndex("index.json", ["pack.json"]);
        var library = CreateLibrary();
        await library.AddAsync(path);
        var original = Assert.Single(library.IconPacks.ListSources().Sources);
        var factory = Guid.NewGuid();
        library.IconPacks.Select(factory, _definition, original);

        WritePack("pack.json", "Updated");
        WriteIndex("index.json", ["pack.json", "missing.json"]);
        await Assert.ThrowsAnyAsync<IOException>(() => library.RefreshAsync(path));
        Assert.Equal(original, Assert.Single(library.IconPacks.ListSources().Sources));
        Assert.Equal("Original", library.IconPacks.TryLoadSelected(factory, _definition)?.Document.Name);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => library.RefreshAsync(path, cancellation.Token));
        Assert.Equal(original, Assert.Single(CreateLibrary().IconPacks.ListSources().Sources));
    }

    [Fact]
    public async Task SharedPacksRefreshTogetherAndRemainUntilTheirLastSourceIsRemoved() {
        WritePack("pack.json");
        var first = WriteIndex("first.json", ["pack.json"]);
        var second = WriteIndex("second.json", ["pack.json"]);
        var library = CreateLibrary();
        await library.AddAsync(first);
        await library.AddAsync(second);
        var original = Assert.Single(library.IconPacks.ListSources().Sources);
        var factory = Guid.NewGuid();
        library.IconPacks.Select(factory, _definition, original);

        WritePack("pack.json", "Updated");
        await library.RefreshAsync(second);
        var updated = Assert.Single(library.IconPacks.ListSources().Sources);
        Assert.NotEqual(original.SnapshotId, updated.SnapshotId);
        Assert.All(library.ListSources(), source => Assert.Equal(updated, Assert.Single(source.IconPacks)));
        Assert.Equal("Original", library.IconPacks.TryLoadSelected(factory, _definition)?.Document.Name);
        library.IconPacks.Select(factory, _definition, updated);
        await library.RemoveAsync(first);
        Assert.NotNull(library.IconPacks.TryLoadSelected(factory, _definition));
        await library.RemoveAsync(second);
        Assert.Empty(library.IconPacks.ListSources().Sources);
        Assert.Null(library.IconPacks.TryGetSelection(factory));
        Assert.NotNull(library.IconPacks.TryLoad(original));
    }

    [Fact]
    public async Task RemovingAPackFromAnIndexClearsItsSelectionWithoutDeletingSnapshots() {
        WritePack("pack.json");
        var path = WriteIndex("index.json", ["pack.json"]);
        var library = CreateLibrary();
        await library.AddAsync(path);
        var pack = Assert.Single(library.IconPacks.ListSources().Sources);
        var factory = Guid.NewGuid();
        library.IconPacks.Select(factory, _definition, pack);
        WriteIndex("index.json", [], definitions: true);
        await library.RefreshAsync(path);
        Assert.Empty(library.IconPacks.ListSources().Sources);
        Assert.Null(library.IconPacks.TryGetSelection(factory));
        Assert.NotNull(library.IconPacks.TryLoad(pack));
    }

    [Fact]
    public async Task RejectsDirectManifestsDuplicatesAndUnsafeReferencesWithoutRegistration() {
        var library = CreateLibrary();
        await Assert.ThrowsAsync<InvalidDataException>(() => library.AddAsync(WritePack("pack.json")));
        foreach (var reference in new[] { "../outside.json", "http://example.org/pack.json", "file:///outside.json" }) {
            await Assert.ThrowsAsync<InvalidDataException>(() => library.AddAsync(WriteIndex("index.json", [reference])));
        }
        var path = WriteIndex("index.json", ["pack.json", "./pack.json"]);
        await Assert.ThrowsAsync<InvalidDataException>(() => library.AddAsync(path));
        Assert.Empty(library.ListSources());
        path = WriteIndex("index.json", ["pack.json"]);
        await library.AddAsync(path);
        await Assert.ThrowsAsync<InvalidOperationException>(() => library.AddAsync(new Uri(path).AbsoluteUri));
    }

    private string LocalSources => Path.Combine(_root, "local-sources");

    private string WriteLocalIndex(string folder) {
        Directory.CreateDirectory(Path.Combine(LocalSources, folder));
        var path = WriteIndex(Path.Combine("local-sources", folder, "index.json"), [], definitions: true);
        return path;
    }

    [Fact]
    public async Task DiscoveryRegistersIndexesAndKeepsThemAfterRestart() {
        var path = WriteLocalIndex("foundry");
        var library = CreateLibrary();
        await library.DiscoverAsync([LocalSources]);

        var source = Assert.Single(library.ListSources());
        Assert.True(source.Discovered);
        Assert.NotNull(source.LoadedAt);
        Assert.Equal(new Uri(path).AbsoluteUri, source.Location);
        Assert.Equal(source.LoadedAt, Assert.Single(CreateLibrary().ListSources()).LoadedAt);
    }

    [Fact]
    public async Task IntegrationFoldersComeOnlyFromTheRequestedRegisteredSource() {
        var trusted = Path.Combine(_root, "trusted.json");
        var other = Path.Combine(_root, "other.json");
        File.WriteAllText(trusted, """{"schemaVersion":1,"id":"trusted","name":"T","integrations":[{"gameId":"a","linuxFolders":["/opt/a"]}]}""");
        File.WriteAllText(other, """{"schemaVersion":1,"id":"other","name":"O","integrations":[{"gameId":"b","linuxFolders":["/opt/b"]}]}""");
        var library = CreateLibrary();

        Assert.Empty(library.IntegrationFolders(trusted, windows: false));
        await library.AddAsync(trusted);
        await library.AddAsync(other);

        Assert.Equal(["/opt/a"], library.IntegrationFolders(trusted, windows: false));
        Assert.Empty(library.IntegrationFolders(trusted, windows: true));
    }

    [Fact]
    public async Task ExtractorsComeOnlyFromTheRequestedRegisteredSource() {
        const string entry = """{"gameId":"a","name":"A","sourceId":"a-x","version":"1","download":"https://e.org/a.zip","guide":"https://e.org/a"}""";
        var trusted = Path.Combine(_root, "trusted.json");
        var other = Path.Combine(_root, "other.json");
        File.WriteAllText(trusted, $$"""{"schemaVersion":1,"id":"trusted","name":"T","extractors":[{{entry}}]}""");
        File.WriteAllText(other, $$"""{"schemaVersion":1,"id":"other","name":"O","extractors":[{{entry.Replace("\"a\"", "\"b\"")}}]}""");
        var library = CreateLibrary();

        Assert.Empty(library.Extractors(trusted));
        await library.AddAsync(trusted);
        await library.AddAsync(other);

        Assert.Equal("a", Assert.Single(library.Extractors(trusted)).GameId);
    }

    [Fact]
    public async Task DiscoveryScansEveryFolderLikeTheLocalSourcesFolder() {
        WriteLocalIndex("foundry");
        var integration = Path.Combine(_root, "game", "extractor");
        Directory.CreateDirectory(Path.Combine(integration, "mod"));
        WriteIndex(Path.Combine("game", "extractor", "mod", "index.json"), [], definitions: true);
        var library = CreateLibrary();
        await library.DiscoverAsync([LocalSources, integration, Path.Combine(_root, "absent")]);

        Assert.Equal(2, library.ListSources().Count);
        Assert.All(library.ListSources(), source => Assert.True(source.Discovered));
    }

    [Fact]
    public async Task DiscoveryIgnoresMissingFoldersAndFilesWithoutAnIndex() {
        Directory.CreateDirectory(Path.Combine(LocalSources, "empty"));
        var library = CreateLibrary();
        await library.DiscoverAsync([LocalSources, Path.Combine(_root, "absent")]);
        Assert.Empty(library.ListSources());
    }

    [Fact]
    public async Task FailedDiscoveryKeepsThePreviousRegistrationAndReportsTheError() {
        var path = WriteLocalIndex("foundry");
        var library = CreateLibrary();
        await library.DiscoverAsync([LocalSources]);
        var loaded = Assert.Single(library.ListSources());
        File.WriteAllText(path, "not json");

        await library.DiscoverAsync([LocalSources]);

        var source = Assert.Single(library.ListSources());
        Assert.Equal(loaded, source);
        Assert.Contains(source.Location, library.DiscoveryErrors.Keys);
    }

    [Fact]
    public async Task InvalidIndexWithoutPreviousRegistrationIsListedWithAnError() {
        var path = WriteLocalIndex("foundry");
        File.WriteAllText(path, "not json");
        var library = CreateLibrary();

        await library.DiscoverAsync([LocalSources]);

        var source = Assert.Single(library.ListSources());
        Assert.Null(source.Index);
        Assert.True(source.Discovered);
        Assert.Contains(source.Location, library.DiscoveryErrors.Keys);
    }

    [Fact]
    public async Task DeletedFolderStopsBeingOfferedOnTheNextDiscovery() {
        WriteLocalIndex("foundry");
        var library = CreateLibrary();
        await library.DiscoverAsync([LocalSources]);
        Directory.Delete(Path.Combine(LocalSources, "foundry"), true);

        await library.DiscoverAsync([LocalSources]);

        Assert.Empty(library.ListSources());
    }

    [Fact]
    public async Task ManualRegistrationStaysManualWhenItsFolderIsDiscovered() {
        var path = WriteLocalIndex("foundry");
        var library = CreateLibrary();
        await library.AddAsync(path);

        await library.DiscoverAsync([LocalSources]);

        var source = Assert.Single(library.ListSources());
        Assert.False(source.Discovered);
        Assert.Null(source.LoadedAt);
        await library.RemoveAsync(path);
        Assert.Empty(library.ListSources());
    }

    [Fact]
    public async Task DiscoveredSourcesCannotBeRemoved() {
        var path = WriteLocalIndex("foundry");
        var library = CreateLibrary();
        await library.DiscoverAsync([LocalSources]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => library.RemoveAsync(path));
        Assert.Single(library.ListSources());
    }

    public void Dispose() {
        _http.Dispose();
        Directory.Delete(_root, true);
    }
}
