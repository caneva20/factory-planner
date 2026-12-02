using FactoryPlanner.Definitions;
using FactoryPlanner.UI.Services;

namespace FactoryPlanner.UI.Tests;

public sealed class InstalledExtractorTests : IDisposable {
    private readonly string _root = Path.Combine("/tmp/opencode", $"installed-extractors-{Guid.NewGuid():N}");

    private SettingsService CreateSettings() => new(Path.Combine(_root, "settings"));

    private void SeedCatalog() {
        Directory.CreateDirectory(Path.Combine(_root, "settings"));
        const string a = """{"gameId":"a","name":"A","sourceId":"a-export","version":"1","download":"https://example.org/a.zip","guide":"https://example.org/a","watch":{"windows":["C:/a"],"linux":["/opt/a"]}}""";
        const string b = """{"gameId":"b","name":"B","sourceId":"b-export","version":"1","download":"https://example.org/b.zip","guide":"https://example.org/b","watch":{"windows":["C:/b"],"linux":["/opt/b"]}}""";
        File.WriteAllText(
            Path.Combine(_root, "settings", "sources.json"),
            $$$"""[{"location":"{{{DefaultRepository.IndexLocation}}}","index":{"schemaVersion":1,"id":"factory-planner","name":"Factory Planner","extractors":[{{{a}}},{{{b}}}]}}]"""
        );
    }

    [Fact]
    public void OnlyTheDropFolderIsWatchedUntilSomethingIsInstalled() {
        SeedCatalog();
        var settings = CreateSettings();

        Assert.Equal([settings.LocalSourcesDirectory], settings.DiscoveryFolders);
    }

    [Fact]
    public async Task InstalledExtractorsAddTheirWatchFoldersAndPersist() {
        SeedCatalog();
        var settings = CreateSettings();
        var changes = 0;
        settings.InstallsChanged += () => changes++;

        await settings.InstallExtractorAsync("b");
        await settings.InstallExtractorAsync("b");

        Assert.Equal(1, changes);
        var folder = OperatingSystem.IsWindows() ? "C:/b" : "/opt/b";
        Assert.Equal([settings.LocalSourcesDirectory, folder], CreateSettings().DiscoveryFolders);
    }

    [Fact]
    public async Task RemovingStopsWatchingTheFolders() {
        SeedCatalog();
        var settings = CreateSettings();
        await settings.InstallExtractorAsync("a");

        await settings.RemoveExtractorAsync("a");

        Assert.Equal([settings.LocalSourcesDirectory], CreateSettings().DiscoveryFolders);
        Assert.False(CreateSettings().IsInstallRecorded("a"));
    }

    [Fact]
    public async Task AnInstallWhoseCatalogEntryIsGoneWatchesNothing() {
        SeedCatalog();
        var settings = CreateSettings();
        await settings.InstallExtractorAsync("gone");

        Assert.Equal([settings.LocalSourcesDirectory], settings.DiscoveryFolders);
    }

    public void Dispose() {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
