using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;
using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Serialization;
using FactoryPlanner.Sessions;
using FactoryPlanner.Sources;
using FactoryPlanner.Tests.Support;

namespace FactoryPlanner.Tests.IconPacks;

public sealed class IconPackLibraryTests : IDisposable {
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 1];
    private static readonly byte[] Replacement = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 2];
    private readonly string _root = Path.Combine(Path.GetTempPath(), "icon packs %", Guid.NewGuid().ToString("N"));
    private readonly HttpClient _http = new();
    private SourceLibrary? _sources;

    public IconPackLibraryTests() => Directory.CreateDirectory(_root);

    public void Dispose() {
        _http.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    private FileIconPackStore Store => new(Path.Combine(_root, "cache"));
    private SourceLibrary Sources => _sources ??= CreateSources();
    private SourceLibrary CreateSources() => new(
        new ContentReader(_http), new FileSourceStore(Path.Combine(_root, "sources.json")), Store, []);
    private IconPackLibrary Library => Sources.IconPacks;

    private async Task<IconPackSource> AddPack(string path) {
        await Sources.AddAsync(path, _ => Task.FromResult(true));
        return Sources.ListSources().Single(source => source.Location == new Uri(path).AbsoluteUri).IconPacks.Single();
    }

    private async Task<IconPackSource> RefreshPack(string path, CancellationToken cancellationToken = default) {
        await Sources.RefreshAsync(path, cancellationToken);
        return Sources.ListSources().Single(source => source.Location == new Uri(path).AbsoluteUri).IconPacks.Single();
    }

    private string WritePack(string name = "Original", string folder = "pack") {
        var directory = Path.Combine(_root, folder);
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, "plate.png"), Replacement);
        var document = new IconPackDocument {
            SchemaVersion = 1,
            Id = "local-icons",
            Name = name,
            Icons = new Dictionary<string, string> { ["metal"] = "plate.png" },
            Mappings = [
                new IconPackMapping {
                    Target = new IconPackTarget {
                        Source = "file:///test/index.json",
                        Game = TestDefinitions.Standard.GameId,
                        Version = TestDefinitions.Standard.VersionId,
                        Variant = TestDefinitions.Standard.VariantId
                    },
                    Items = new Dictionary<string, string> { ["plate"] = "metal", ["unused"] = "metal" }
                }
            ]
        };
        File.WriteAllText(Path.Combine(directory, "pack.json"), JsonSerialization.Serialize(document));
        var path = Path.Combine(directory, "index.json");
        File.WriteAllText(path, JsonSerialization.Serialize(new RepositoryIndexDocument {
            SchemaVersion = 1, Id = "test-icons", Name = name,
            IconPacks = [new IndexIconPackDocument { Url = "pack.json" }]
        }));
        return path;
    }

    private WorkspaceSession CreateFactory(string folder) {
        var definition = TestDefinitions.For(TestDefinitions.Standard);
        var document = definition.Bundle.Definition with {
            Items = definition.Bundle.Definition.Items.Select(item => item with { Icon = "fallback.png" }).ToArray()
        };
        definition = TestDefinitions.FromJson(
            TestDefinitions.Standard, JsonSerialization.Serialize(document),
            icons: new Dictionary<string, DefinitionIcon> { ["fallback.png"] = new(IconFormat.Png, Png) }
        );
        var repository = new WorkspaceRepository(Path.Combine(_root, folder));
        repository.Create(new FactoryWorkspace(Guid.NewGuid(), folder, TestDefinitions.Standard), definition);
        return WorkspaceSession.Open(repository);
    }

    [Fact]
    public async Task SourcesSurviveRestartAndCanBeListedOffline() {
        var path = WritePack();
        var added = await AddPack(path);
        Assert.Equal(new Uri(Path.Combine(_root, "pack", "pack.json")).AbsoluteUri, added.Location);
        File.Delete(path);
        File.Delete(Path.Combine(_root, "pack", "plate.png"));

        var restarted = CreateSources().IconPacks;
        var listing = restarted.ListSources();
        Assert.Equal(added, Assert.Single(listing.Sources));
        Assert.Empty(listing.Warnings);
        Assert.Equal("Original", restarted.TryLoad(added)?.Document.Name);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Sources.AddAsync(path, _ => Task.FromResult(true)));
    }

    [Fact]
    public async Task RefreshPreservesPinnedSelectionsUntilExplicitlySelected() {
        var library = Library;
        var original = await AddPack(WritePack());
        var factory = CreateFactory("factory");
        using var icons = new FactoryIconService(factory, library);
        icons.Select(original);
        var updated = await RefreshPack(WritePack("Updated"));

        Assert.NotEqual(original.SnapshotId, updated.SnapshotId);
        var registered = Assert.Single(library.ListSources().Sources);
        Assert.Equal("Updated", library.TryLoad(registered)?.Document.Name);
        Assert.Equal("Original", icons.SelectedPack?.Document.Name);
        Assert.Throws<InvalidOperationException>(() => icons.Select(original));
        icons.Select(updated);
        Assert.Equal("Updated", icons.SelectedPack?.Document.Name);
    }

    [Fact]
    public async Task FailedAndCancelledRefreshKeepRegistrationAndFactorySelection() {
        var library = Library;
        var path = WritePack();
        var original = await AddPack(path);
        var factory = CreateFactory("factory");
        using var icons = new FactoryIconService(factory, library);
        icons.Select(original);
        File.WriteAllText(path, "not JSON");

        await Assert.ThrowsAsync<InvalidDataException>(() => RefreshPack(path));
        Assert.Equal(original, Assert.Single(library.ListSources().Sources));
        Assert.Equal("Original", icons.SelectedPack?.Document.Name);

        WritePack("Cancelled");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RefreshPack(path, cancellation.Token));
        Assert.Equal(original, Assert.Single(library.ListSources().Sources));
        Assert.Equal("Original", icons.SelectedPack?.Document.Name);
    }

    [Fact]
    public async Task FactoriesWithIdenticalDefinitionsHaveIndependentSelectionsAndFallbacks() {
        var library = Library;
        var source = await AddPack(WritePack());
        var first = CreateFactory("first");
        var second = CreateFactory("second");
        var definitionPath = Path.Combine(first.RootPath, WorkspaceRepository.DefinitionFileName);
        var manifestPath = Path.Combine(first.RootPath, WorkspaceRepository.ManifestFileName);
        var definitionBytes = File.ReadAllBytes(definitionPath);
        var manifestBytes = File.ReadAllBytes(manifestPath);
        using var firstIcons = new FactoryIconService(first, library);
        using var secondIcons = new FactoryIconService(second, library);
        var changes = 0;
        firstIcons.Changed += () => changes++;

        firstIcons.Select(source);

        Assert.Equal(Replacement, firstIcons.Resolve(IconEntityKind.Item, "plate")?.Content);
        Assert.Equal(Png, firstIcons.Resolve(IconEntityKind.Item, "ore")?.Content);
        Assert.Equal(Png, secondIcons.Resolve(IconEntityKind.Item, "plate")?.Content);
        Assert.Null(firstIcons.Resolve(IconEntityKind.Item, "unused"));
        Assert.Null(firstIcons.Resolve(IconEntityKind.Machine, "plate"));
        using var reopened = new FactoryIconService(WorkspaceSession.Open(new WorkspaceRepository(first.RootPath)), CreateSources().IconPacks);
        Assert.Equal(Replacement, reopened.Resolve(IconEntityKind.Item, "plate")?.Content);

        firstIcons.ClearSelection();

        Assert.Equal(Png, firstIcons.Resolve(IconEntityKind.Item, "plate")?.Content);
        Assert.Null(firstIcons.SelectedPack);
        Assert.Equal(2, changes);
        Assert.Equal(definitionBytes, File.ReadAllBytes(definitionPath));
        Assert.Equal(manifestBytes, File.ReadAllBytes(manifestPath));
    }

    [Fact]
    public async Task RemovingSourceClearsItsOldAndNewSelectionsButNotOtherSources() {
        var library = Library;
        var original = await AddPack(WritePack());
        var other = await AddPack(WritePack("Other", "other-pack"));
        var first = CreateFactory("first");
        var second = CreateFactory("second");
        var third = CreateFactory("third");
        using var firstIcons = new FactoryIconService(first, library);
        using var secondIcons = new FactoryIconService(second, library);
        using var thirdIcons = new FactoryIconService(third, library);
        firstIcons.Select(original);
        thirdIcons.Select(other);
        var refreshed = await RefreshPack(WritePack("New"));
        secondIcons.Select(refreshed);

        await Sources.RemoveAsync(Path.Combine(_root, "pack", "index.json"));

        Assert.Null(firstIcons.SelectedPack);
        Assert.Null(secondIcons.SelectedPack);
        Assert.Equal(Png, firstIcons.Resolve(IconEntityKind.Item, "plate")?.Content);
        Assert.Equal("Other", thirdIcons.SelectedPack?.Document.Name);
        Assert.Equal(other, Assert.Single(library.ListSources().Sources));
        Assert.NotNull(Store.TryLoad(original.SnapshotId));
        await Sources.RemoveAsync(Path.Combine(_root, "pack", "index.json"));
    }

    [Fact]
    public async Task InvalidSourceMetadataIsReportedWithoutReplacingTheRegistry() {
        await AddPack(WritePack());
        var path = Path.Combine(_root, "sources.json");
        File.WriteAllText(path, "{}");
        var restarted = CreateSources();
        Assert.NotNull(restarted.LoadError);
        await Assert.ThrowsAsync<InvalidDataException>(() => restarted.AddAsync(WritePack(), _ => Task.FromResult(true)));
        Assert.Equal("{}", File.ReadAllText(path));
    }

    [Fact]
    public async Task MissingSnapshotKeepsSourceAvailableForRefresh() {
        var path = WritePack();
        var source = await AddPack(path);
        File.Delete(Path.Combine(_root, "cache", "packs", $"{source.SnapshotId}.json"));

        Assert.Null(Library.TryLoad(source));
        Assert.Equal(source, Assert.Single(Library.ListSources().Sources));
        var refreshed = await RefreshPack(path);
        Assert.NotNull(Library.TryLoad(refreshed));
    }

    [Fact]
    public async Task MissingSourceAndEmptyFactoryIdentityAreRejected() {
        var library = Library;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Sources.RefreshAsync(Path.Combine(_root, "missing.json")));
        Assert.Throws<ArgumentException>(() => Store.ClearSelection(Guid.Empty));
        Assert.Throws<ArgumentException>(() =>
            Store.TryLoadSelected(Guid.Empty, TestDefinitions.For(TestDefinitions.Standard).Source));
        await Sources.RemoveAsync(Path.Combine(_root, "missing.json"));
        Assert.Empty(library.ListSources().Sources);
    }

    [Fact]
    public async Task DefinitionSourceChangeRechecksCompatibilityAndNotifiesConsumers() {
        var library = Library;
        var source = await AddPack(WritePack());
        var factory = CreateFactory("factory");
        using var icons = new FactoryIconService(factory, library);
        icons.Select(source);
        var changes = 0;
        icons.Changed += () => changes++;
        var updated = TestDefinitions.For(TestDefinitions.Standard, revision: 2);
        updated = updated with {
            Source = updated.Source with { RepositoryUrl = "https://other.example/index.json" }
        };
        var update = Assert.IsType<DefinitionUpdate>(factory.PrepareDefinitionUpdate(updated));

        factory.ApplyDefinitionUpdate(update);

        Assert.Null(icons.SelectedPack);
        Assert.Null(icons.Resolve(IconEntityKind.Item, "plate"));
        Assert.Equal(1, changes);
    }
}
