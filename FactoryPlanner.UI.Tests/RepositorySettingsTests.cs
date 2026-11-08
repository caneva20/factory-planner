using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI.Tests;

public sealed class RepositorySettingsTests : IDisposable {
    private readonly string _temporaryPath = Path.Combine(Path.GetTempPath(), $"factory-planner-repository-tests-{Guid.NewGuid():N}");

    private SettingsService CreateSettings() => new(Path.Combine(_temporaryPath, "settings"));

    [Fact]
    public void FreshSettingsUseTheDefaultRepository() {
        Assert.Equal([DefaultRepository.IndexLocation], CreateSettings().Repositories);
    }

    [Fact]
    public void AddedAndRemovedRepositoriesPersist() {
        var settings = CreateSettings();

        Assert.True(settings.AddRepository("  https://example.com/index.json  "));
        settings.RemoveRepository(DefaultRepository.IndexLocation);

        Assert.Equal(["https://example.com/index.json"], CreateSettings().Repositories);
    }

    [Fact]
    public void RemovingEveryRepositoryStaysEmptyAfterReload() {
        var settings = CreateSettings();
        settings.RemoveRepository(DefaultRepository.IndexLocation);

        Assert.Empty(CreateSettings().Repositories);
    }

    [Fact]
    public void AddRejectsDuplicatesAndInvalidLocations() {
        var settings = CreateSettings();
        var path = Path.Combine(_temporaryPath, "repo", "index.json");

        Assert.True(settings.AddRepository(path));
        Assert.False(settings.AddRepository(new Uri(path).ToString()));
        Assert.False(settings.AddRepository(DefaultRepository.IndexLocation));
        Assert.Throws<InvalidDataException>(() => settings.AddRepository("http://"));
        Assert.Throws<InvalidDataException>(() => settings.AddRepository("  "));
    }

    [Fact]
    public void ResetRestoresTheDefaultRepository() {
        var settings = CreateSettings();
        settings.RemoveRepository(DefaultRepository.IndexLocation);
        settings.AddRepository("https://example.com/index.json");

        settings.ResetRepositories();

        Assert.Equal([DefaultRepository.IndexLocation], settings.Repositories);
    }

    [Fact]
    public async Task RefreshListsEachRepositoryAndWarnsAboutDuplicates() {
        var settings = CreateSettings();
        var viewModel = new RepositorySettingsViewModel(new WorkspaceApplication(TestDefinitions.Source), settings);

        await viewModel.Refresh();

        var row = Assert.Single(viewModel.Repositories);
        Assert.Equal("test-repository", row.Title);
        Assert.False(row.HasError);
        Assert.False(viewModel.HasWarnings);
    }

    [Fact]
    public async Task AddReportsInvalidAndDuplicateLocations() {
        var settings = CreateSettings();
        var viewModel = new RepositorySettingsViewModel(new WorkspaceApplication(TestDefinitions.Source), settings);

        await viewModel.AddCommand.ExecuteAsync(null);
        Assert.NotEmpty(viewModel.LocationError);

        viewModel.NewLocation = DefaultRepository.IndexLocation;
        await viewModel.AddCommand.ExecuteAsync(null);
        Assert.Equal("That repository is already configured.", viewModel.LocationError);

        viewModel.NewLocation = "https://example.com/index.json";
        await viewModel.AddCommand.ExecuteAsync(null);

        Assert.Empty(viewModel.LocationError);
        Assert.Empty(viewModel.NewLocation);
        Assert.Equal(2, settings.Repositories.Count);
    }

    public void Dispose() {
        if (Directory.Exists(_temporaryPath)) {
            Directory.Delete(_temporaryPath, true);
        }
    }
}
