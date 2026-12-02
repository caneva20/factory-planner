using FactoryPlanner.Definitions;
using FactoryPlanner.Serialization;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI.Tests;

public sealed class SourcesSettingsTests : IDisposable {
    private readonly string _root = Path.Combine("/tmp/opencode", $"sources-settings-{Guid.NewGuid():N}");
    private SettingsService CreateSettings() => new(Path.Combine(_root, "settings"));

    [Fact]
    public void FreshSettingsUseTheDefaultSource() {
        Assert.Equal([DefaultRepository.IndexLocation], CreateSettings().Sources.Locations);
    }

    [Fact]
    public async Task TheDefaultSourceCannotBeRemoved() {
        var settings = CreateSettings();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            settings.Sources.RemoveAsync(DefaultRepository.IndexLocation, TestContext.Current.CancellationToken));
        Assert.Equal([DefaultRepository.IndexLocation], settings.Sources.Locations);
    }

    [Fact]
    public void ARegistryWithoutTheDefaultSourceGetsItBack() {
        Directory.CreateDirectory(Path.Combine(_root, "settings"));
        File.WriteAllText(Path.Combine(_root, "settings", "sources.json"), "[]");
        Assert.Equal([DefaultRepository.IndexLocation], CreateSettings().Sources.Locations);
    }

    [Fact]
    public async Task AddReportsInvalidAndDuplicateLocationsAndPersistsSources() {
        var settings = CreateSettings();
        using var viewModel = new SourcesSettingsViewModel(settings.Sources, settings.ReloadSourcesAsync);
        await viewModel.AddCommand.ExecuteAsync(null);
        Assert.NotEmpty(viewModel.Error);

        viewModel.NewLocation = DefaultRepository.IndexLocation;
        await viewModel.AddCommand.ExecuteAsync(null);
        Assert.Equal("That source is already registered.", viewModel.Error);

        Directory.CreateDirectory(_root);
        var path = Path.Combine(_root, "index.json");
        File.WriteAllText(path, JsonSerialization.Serialize(new RepositoryIndexDocument {
            SchemaVersion = 1, Id = "test-source", Name = "Test source",
            Games = [new IndexGameDocument { Id = "game", Name = "Game", Versions = [] }]
        }));
        viewModel.NewLocation = path;
        await viewModel.AddCommand.ExecuteAsync(null);
        Assert.Empty(viewModel.Error);
        Assert.Empty(viewModel.NewLocation);
        Assert.Equal(2, CreateSettings().Sources.Locations.Count);
        Assert.Contains(viewModel.Sources, source => source.Name == "Test source");
    }

    public void Dispose() {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }
}
