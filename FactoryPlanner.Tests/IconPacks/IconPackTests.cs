using System.Text;
using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;
using FactoryPlanner.Serialization;
using FactoryPlanner.Tests.Support;

namespace FactoryPlanner.Tests.IconPacks;

public sealed class IconPackTests : IDisposable {
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];
    private static readonly DefinitionIcon Fallback = new(IconFormat.Svg, Encoding.UTF8.GetBytes("<svg/>"));
    private readonly string _root = Path.Combine(Path.GetTempPath(), "icon-packs", Guid.NewGuid().ToString("N"));
    private readonly HttpClient _http = new();
    private readonly Guid _factoryId = Guid.NewGuid();

    public IconPackTests() => Directory.CreateDirectory(_root);

    public void Dispose() {
        _http.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    private static IconPackTarget Target => new() {
        Source = "file:///test/index.json",
        Game = "sample-game",
        Version = "1.0",
        Variant = "standard"
    };

    private static IconPackDocument Document(string location = "plate.png") => new() {
        SchemaVersion = 1,
        Id = "sample-icons",
        Name = "Sample Icons",
        Icons = new Dictionary<string, string> { ["metal"] = location },
        Mappings = [
            new IconPackMapping {
                Target = Target,
                Items = new Dictionary<string, string> { ["plate"] = "metal" },
                Machines = new Dictionary<string, string> { ["smelter"] = "metal" }
            }
        ]
    };

    private string WriteManifest(IconPackDocument document) {
        var path = Path.Combine(_root, "index.json");
        File.WriteAllText(path, JsonSerialization.Serialize(document));
        return path;
    }

    private IconPackClient Client => new(new ContentReader(_http));
    private FileIconPackStore Store => new(Path.Combine(_root, "cache"));
    private static DownloadedDefinition Definition => TestDefinitions.For(TestDefinitions.Standard);

    [Fact]
    public void ClearingSelectionOnFreshStoreIsANoOp() {
        Store.ClearSelection(_factoryId);
        Store.ClearSelection(_factoryId);

        Assert.Null(Store.TryLoadSelected(_factoryId, Definition.Source));
        Assert.False(Directory.Exists(Path.Combine(_root, "cache")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-snapshot")]
    [InlineData("../outside")]
    [InlineData("ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789")]
    public void InvalidSnapshotIdsReturnNull(string snapshotId) {
        Assert.Null(Store.TryLoad(snapshotId));
        Assert.False(Directory.Exists(Path.Combine(_root, "cache")));
    }

    [Fact]
    public async Task LoadsLocalPackAndResolvesByEntityKindWithoutChangingDefinition() {
        File.WriteAllBytes(Path.Combine(_root, "plate.png"), Png);
        var definition = Definition;
        var original = JsonSerialization.Serialize(definition.Bundle.Definition);
        var bundle = await Client.LoadAsync(WriteManifest(Document()));
        var resolver = new IconPackResolver(bundle, definition.Source);

        Assert.True(resolver.IsCompatible);
        Assert.Equal(Png, resolver.Resolve(IconEntityKind.Item, "plate")?.Content);
        Assert.Equal(Png, resolver.Resolve(IconEntityKind.Machine, "smelter")?.Content);
        Assert.Same(Fallback, resolver.Resolve(IconEntityKind.Recipe, "plate", Fallback));
        Assert.Same(Fallback, resolver.Resolve(IconEntityKind.Item, "unknown", Fallback));
        Assert.Null(resolver.Resolve(IconEntityKind.Item, "unknown"));
        Assert.Equal(new IconPackCoverage(2, 5), resolver.Coverage(definition.Bundle.Definition));
        Assert.Equal(original, JsonSerialization.Serialize(definition.Bundle.Definition));
        Assert.Equal(definition.Bundle.Sha256, definition.Source.Sha256);
    }

    [Fact]
    public async Task SupportsDifferentIdsForDifferentDefinitionSources() {
        File.WriteAllBytes(Path.Combine(_root, "plate.png"), Png);
        var document = Document();
        var other = Definition.Source with { RepositoryUrl = "https://other.example/index.json" };
        document = document with {
            Mappings = [
                .. document.Mappings,
                new IconPackMapping {
                    Target = Target with { Source = other.RepositoryUrl },
                    Items = new Dictionary<string, string> { ["iron-plate"] = "metal" }
                }
            ]
        };
        var bundle = await Client.LoadAsync(WriteManifest(document));
        var resolver = new IconPackResolver(bundle, other);

        Assert.Equal(Png, resolver.Resolve(IconEntityKind.Item, "iron-plate")?.Content);
        Assert.Null(resolver.Resolve(IconEntityKind.Item, "plate"));
        Assert.Null(new IconPackResolver(bundle, Definition.Source).Resolve(IconEntityKind.Item, "iron-plate"));
    }

    [Fact]
    public async Task LoadsRelativeAndAbsoluteHttpsIcons() {
        var document = Document("icons/plate.png") with {
            Icons = new Dictionary<string, string> {
                ["metal"] = "icons/plate.png", ["other"] = "https://cdn.example/other.svg"
            }
        };
        var reader = new MemoryReader(new() {
            ["https://packs.example/pack/index.json"] = Encoding.UTF8.GetBytes(JsonSerialization.Serialize(document)),
            ["https://packs.example/pack/icons/plate.png"] = Png,
            ["https://cdn.example/other.svg"] = Encoding.UTF8.GetBytes("<svg/>")
        });
        var bundle = await new IconPackClient(reader).LoadAsync("https://packs.example/pack/index.json");

        Assert.Equal(2, bundle.Icons.Count);
        Assert.Equal(IconFormat.Svg, bundle.Icons["other"].Format);
        Assert.Empty(bundle.SkippedIcons);
    }

    [Theory]
    [InlineData("../outside.png")]
    [InlineData("%2e%2e/outside.png")]
    [InlineData("file:///etc/passwd")]
    [InlineData("/etc/passwd")]
    [InlineData("http://example.org/icon.png")]
    [InlineData("data:image/png;base64,anything")]
    public async Task SkipsUnsafeLocalIconLocations(string location) {
        var bundle = await Client.LoadAsync(WriteManifest(Document(location)));
        Assert.Empty(bundle.Icons);
        Assert.Equal(["metal"], bundle.SkippedIcons);
    }

    [Theory]
    [InlineData("file:///etc/passwd")]
    [InlineData("http://example.org/icon.png")]
    [InlineData("data:image/png;base64,anything")]
    public async Task OnlinePackCannotReadLocalOrInsecureIcons(string location) {
        var uri = "https://packs.example/index.json";
        var reader = new MemoryReader(new() {
            [uri] = Encoding.UTF8.GetBytes(JsonSerialization.Serialize(Document(location)))
        });

        var bundle = await new IconPackClient(reader).LoadAsync(uri);
        Assert.Empty(bundle.Icons);
        Assert.Single(reader.Requests);
    }

    [Fact]
    public async Task SkipsSymlinksEscapingThePack() {
        if (OperatingSystem.IsWindows()) return;
        var packDirectory = Path.Combine(_root, "pack");
        Directory.CreateDirectory(packDirectory);
        File.WriteAllBytes(Path.Combine(_root, "outside.png"), Png);
        File.CreateSymbolicLink(Path.Combine(packDirectory, "plate.png"), Path.Combine(_root, "outside.png"));
        var manifest = Path.Combine(packDirectory, "index.json");
        File.WriteAllText(manifest, JsonSerialization.Serialize(Document()));

        var bundle = await Client.LoadAsync(manifest);
        Assert.Empty(bundle.Icons);
        Assert.Single(bundle.SkippedIcons);
    }

    [Fact]
    public async Task MissingOversizedAndUnrecognizedIconsFallBackIndividually() {
        File.WriteAllBytes(Path.Combine(_root, "plate.png"), Png);
        File.WriteAllBytes(Path.Combine(_root, "large.png"), new byte[65537]);
        File.WriteAllText(Path.Combine(_root, "text.png"), "not an image");
        var document = Document() with {
            Icons = new Dictionary<string, string> {
                ["metal"] = "plate.png", ["missing"] = "missing.png",
                ["large"] = "large.png", ["text"] = "text.png"
            }
        };

        var bundle = await Client.LoadAsync(WriteManifest(document));
        Assert.Single(bundle.Icons);
        Assert.Equal(3, bundle.SkippedIcons.Count);
    }

    [Fact]
    public async Task SelectionSurvivesRestartAndRemovalOfOriginalFiles() {
        var manifest = WriteManifest(Document());
        var image = Path.Combine(_root, "plate.png");
        File.WriteAllBytes(image, Png);
        var id = Store.Store(await Client.LoadAsync(manifest));
        Store.Select(_factoryId, Definition.Source, id);
        File.Delete(manifest);
        File.Delete(image);

        var selected = Assert.IsType<IconPackBundle>(Store.TryLoadSelected(_factoryId, Definition.Source));
        Assert.Equal(Png, selected.Icons["metal"].Content);
        Assert.Null(Store.TryLoadSelected(_factoryId, Definition.Source with { RepositoryUrl = "https://other.example/index.json" }));

        Store.ClearSelection(_factoryId);
        Assert.Null(Store.TryLoadSelected(_factoryId, Definition.Source));
        Assert.NotNull(Store.TryLoad(id));
    }

    [Fact]
    public async Task IncompatibleSelectionAndFailedRefreshPreservePreviousSelection() {
        File.WriteAllBytes(Path.Combine(_root, "plate.png"), Png);
        var manifest = WriteManifest(Document());
        var id = Store.Store(await Client.LoadAsync(manifest));
        Store.Select(_factoryId, Definition.Source, id);
        var incompatible = Definition.Source with { RepositoryUrl = "https://other.example/index.json" };
        Assert.Throws<InvalidDataException>(() => Store.Select(_factoryId, incompatible, id));
        File.WriteAllText(manifest, "invalid JSON");

        await Assert.ThrowsAsync<InvalidDataException>(() => Client.LoadAsync(manifest));
        Assert.NotNull(Store.TryLoadSelected(_factoryId, Definition.Source));
    }

    [Fact]
    public async Task SelectionReplacesOnePackWithoutAffectingOtherFactories() {
        File.WriteAllBytes(Path.Combine(_root, "plate.png"), Png);
        var first = Store.Store(await Client.LoadAsync(WriteManifest(Document())));
        var otherFactoryId = Guid.NewGuid();
        Store.Select(_factoryId, Definition.Source, first);
        Store.Select(otherFactoryId, Definition.Source, first);
        var second = Store.Store(await Client.LoadAsync(WriteManifest(Document() with { Name = "Replacement" })));
        Store.Select(_factoryId, Definition.Source, second);

        Assert.Equal("Replacement", Store.TryLoadSelected(_factoryId, Definition.Source)?.Document.Name);
        Assert.Equal("Sample Icons", Store.TryLoadSelected(otherFactoryId, Definition.Source)?.Document.Name);
        Assert.Equal("Sample Icons", Store.TryLoad(first)?.Document.Name);
        Assert.Null(Store.TryLoadSelected(_factoryId, TestDefinitions.For(TestDefinitions.Experimental).Source));
        Assert.Null(Store.TryLoadSelected(_factoryId, TestDefinitions.For(TestDefinitions.NextVersion).Source));
    }

    [Fact]
    public async Task TotalImageBudgetRejectsTheWholeLoad() {
        var image = new byte[65536];
        Png.CopyTo(image, 0);
        var document = Document() with {
            Icons = Enumerable.Range(0, 513).ToDictionary(id => $"icon-{id}", _ => "plate.png"),
            Mappings = []
        };
        var reader = new MemoryReader(new() {
            ["https://packs.example/index.json"] = Encoding.UTF8.GetBytes(JsonSerialization.Serialize(document)),
            ["https://packs.example/plate.png"] = image
        });

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new IconPackClient(reader).LoadAsync("https://packs.example/index.json"));
    }

    [Fact]
    public async Task CorruptCacheFallsBackAndCancellationDoesNotInstallAnything() {
        File.WriteAllBytes(Path.Combine(_root, "plate.png"), Png);
        var manifest = WriteManifest(Document());
        var id = Store.Store(await Client.LoadAsync(manifest));
        Store.Select(_factoryId, Definition.Source, id);
        File.WriteAllText(Path.Combine(_root, "cache", "packs", $"{id}.json"), "{}");
        Assert.Null(Store.TryLoadSelected(_factoryId, Definition.Source));

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client.LoadAsync(manifest, cancellation.Token));
    }

    [Theory]
    [InlineData("""{"schemaVersion":1,"id":"pack","name":"Pack","icons":{"a":null}}""")]
    [InlineData("""{"schemaVersion":1,"id":"pack","name":"Pack","icons":{"a":"a.png","a":"b.png"}}""")]
    [InlineData("""{"schemaVersion":1,"SchemaVersion":1,"id":"pack","name":"Pack","icons":{}}""")]
    [InlineData("""{"schemaVersion":1,"id":"pack","name":"Pack","icons":{},"mappings":[null]}""")]
    [InlineData("""{"schemaVersion":1,"id":"pack","icons":{}}""")]
    public void RejectsMalformedManifests(string json) =>
        Assert.Throws<InvalidDataException>(() => IconPackParser.Parse(json));

    [Fact]
    public void RejectsUnknownIconReferencesAndDuplicateTargets() {
        var document = Document();
        var unknown = document with { Icons = new Dictionary<string, string>() };
        Assert.Throws<InvalidDataException>(() => IconPackParser.Parse(JsonSerialization.Serialize(unknown)));
        var duplicate = document with { Mappings = [.. document.Mappings, .. document.Mappings] };
        Assert.Throws<InvalidDataException>(() => IconPackParser.Parse(JsonSerialization.Serialize(duplicate)));
    }

    [Fact]
    public void RejectsTooManyIconsAndRelativeDefinitionSources() {
        var oversized = Document() with {
            Icons = Enumerable.Range(0, IconPackClient.MaxIcons + 1).ToDictionary(id => $"icon-{id}", _ => "plate.png"),
            Mappings = []
        };
        Assert.Throws<InvalidDataException>(() => IconPackParser.Parse(JsonSerialization.Serialize(oversized)));
        var relative = Document() with {
            Mappings = [new IconPackMapping { Target = Target with { Source = "index.json" } }]
        };
        Assert.Throws<InvalidDataException>(() => IconPackParser.Parse(JsonSerialization.Serialize(relative)));
    }

    [Fact]
    public void RejectsUnsupportedSchema() =>
        Assert.Throws<NotSupportedException>(() =>
            IconPackParser.Parse(JsonSerialization.Serialize(Document() with { SchemaVersion = 2 })));

    private sealed class MemoryReader(Dictionary<string, byte[]> files) : IContentReader {
        public List<Uri> Requests { get; } = [];

        public Task<byte[]> ReadAsync(Uri location, int maxBytes, CancellationToken cancellationToken) {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(location);
            if (!files.TryGetValue(location.AbsoluteUri, out var content)) throw new IOException("Missing content.");
            if (content.Length > maxBytes) throw new InvalidDataException("Content too large.");
            return Task.FromResult(content);
        }
    }
}
