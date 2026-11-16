using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;
using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Serialization;
using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;

namespace FactoryPlanner.Tests.IconPacks;

public sealed class IconPackLibraryTests : IDisposable {
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 1];
    private static readonly byte[] Replacement = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 2];
    private readonly string _root = Path.Combine(Path.GetTempPath(), "icon packs %", Guid.NewGuid().ToString("N"));
    private readonly HttpClient _http = new();

    public IconPackLibraryTests() => Directory.CreateDirectory(_root);

    public void Dispose() {
        _http.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    private FileIconPackStore Store => new(Path.Combine(_root, "cache"));
    private IconPackLibrary Library => new(new IconPackClient(new ContentReader(_http)), Store);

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
        var path = Path.Combine(directory, "index.json");
        File.WriteAllText(path, JsonSerialization.Serialize(document));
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
        var added = await Library.AddAsync(path);
        Assert.Equal(new Uri(path).AbsoluteUri, added.Location);
        File.Delete(path);
        File.Delete(Path.Combine(_root, "pack", "plate.png"));

        var restarted = Library;
        var listing = restarted.ListSources();
        Assert.Equal(added, Assert.Single(listing.Sources));
        Assert.Empty(listing.Warnings);
        Assert.Equal("Original", restarted.TryLoad(added)?.Document.Name);
        await Assert.ThrowsAsync<InvalidOperationException>(() => restarted.AddAsync(added.Location));
    }

    [Fact]
    public async Task RefreshPreservesPinnedSelectionsUntilExplicitlySelected() {
        var library = Library;
        var original = await library.AddAsync(WritePack());
        var factory = CreateFactory("factory");
        using var icons = new FactoryIconService(factory, library);
        icons.Select(original);
        var updated = await library.RefreshAsync(WritePack("Updated"));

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
        var original = await library.AddAsync(path);
        var factory = CreateFactory("factory");
        using var icons = new FactoryIconService(factory, library);
        icons.Select(original);
        File.WriteAllText(path, "not JSON");

        await Assert.ThrowsAsync<InvalidDataException>(() => library.RefreshAsync(path));
        Assert.Equal(original, Assert.Single(library.ListSources().Sources));
        Assert.Equal("Original", icons.SelectedPack?.Document.Name);

        WritePack("Cancelled");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => library.RefreshAsync(path, cancellation.Token));
        Assert.Equal(original, Assert.Single(library.ListSources().Sources));
        Assert.Equal("Original", icons.SelectedPack?.Document.Name);
    }

    [Fact]
    public async Task FactoriesWithIdenticalDefinitionsHaveIndependentSelectionsAndFallbacks() {
        var library = Library;
        var source = await library.AddAsync(WritePack());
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
        using var reopened = new FactoryIconService(WorkspaceSession.Open(new WorkspaceRepository(first.RootPath)), Library);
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
        var original = await library.AddAsync(WritePack());
        var other = await library.AddAsync(WritePack("Other", "other-pack"));
        var first = CreateFactory("first");
        var second = CreateFactory("second");
        var third = CreateFactory("third");
        using var firstIcons = new FactoryIconService(first, library);
        using var secondIcons = new FactoryIconService(second, library);
        using var thirdIcons = new FactoryIconService(third, library);
        firstIcons.Select(original);
        thirdIcons.Select(other);
        var refreshed = await library.RefreshAsync(WritePack("New"));
        secondIcons.Select(refreshed);

        library.Remove(original.Location);

        Assert.Null(firstIcons.SelectedPack);
        Assert.Null(secondIcons.SelectedPack);
        Assert.Equal(Png, firstIcons.Resolve(IconEntityKind.Item, "plate")?.Content);
        Assert.Equal("Other", thirdIcons.SelectedPack?.Document.Name);
        Assert.Equal(other, Assert.Single(library.ListSources().Sources));
        Assert.NotNull(Store.TryLoad(original.SnapshotId));
        library.Remove(original.Location);
    }

    [Fact]
    public async Task InvalidSourceMetadataProducesWarningWithoutHidingValidSources() {
        var source = await Library.AddAsync(WritePack());
        File.WriteAllText(Path.Combine(_root, "cache", "sources", "broken.json"), "{}");
        var listing = Library.ListSources();

        Assert.Equal(source, Assert.Single(listing.Sources));
        Assert.Single(listing.Warnings);
    }

    [Fact]
    public async Task MissingSnapshotKeepsSourceAvailableForRefresh() {
        var path = WritePack();
        var source = await Library.AddAsync(path);
        File.Delete(Path.Combine(_root, "cache", "packs", $"{source.SnapshotId}.json"));

        Assert.Null(Library.TryLoad(source));
        Assert.Equal(source, Assert.Single(Library.ListSources().Sources));
        var refreshed = await Library.RefreshAsync(path);
        Assert.NotNull(Library.TryLoad(refreshed));
    }

    [Fact]
    public async Task MissingSourceAndEmptyFactoryIdentityAreRejected() {
        var library = Library;
        await Assert.ThrowsAsync<InvalidOperationException>(() => library.RefreshAsync(Path.Combine(_root, "missing.json")));
        Assert.Throws<ArgumentException>(() => Store.ClearSelection(Guid.Empty));
        Assert.Throws<ArgumentException>(() =>
            Store.TryLoadSelected(Guid.Empty, TestDefinitions.For(TestDefinitions.Standard).Source));
        library.Remove(Path.Combine(_root, "missing.json"));
        Assert.Empty(library.ListSources().Sources);
    }

    [Fact]
    public async Task DefinitionSourceChangeRechecksCompatibilityAndNotifiesConsumers() {
        var library = Library;
        var source = await library.AddAsync(WritePack());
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
