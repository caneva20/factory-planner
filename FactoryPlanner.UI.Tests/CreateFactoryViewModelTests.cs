using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI.Tests;

public sealed class CreateFactoryViewModelTests {
    private static readonly SupportedGameMetadata Standard =
        new(new GameReference("sample-game", "1.0", "standard"), "Sample Game", "1.0", "Standard");

    private static readonly SupportedGameMetadata Experimental =
        new(new GameReference("sample-game", "1.0", "experimental"), "Sample Game", "1.0", "Experimental");

    private static readonly SupportedGameMetadata NextVersion =
        new(new GameReference("sample-game", "2.0", "standard"), "Sample Game", "2.0", "Standard");

    private static GameOffering Offer(SupportedGameMetadata metadata, string repository = "Official") =>
        new(metadata, repository.ToLowerInvariant(), repository, $"file:///{repository.ToLowerInvariant()}.json");

    [Fact]
    public void SelectsOnlyChoicesAndResetsDependentSelections() {
        var viewModel = CreateViewModel([Offer(Standard), Offer(Experimental), Offer(NextVersion)], _ => Task.CompletedTask);

        Assert.Equal("sample-game", viewModel.SelectedGame?.Id);
        Assert.True(viewModel.IsVersionEnabled);
        Assert.Null(viewModel.SelectedVersion);
        Assert.False(viewModel.IsVariantEnabled);

        viewModel.SelectedVersion = viewModel.VersionChoices.Single(version => version.Id == "2.0");

        Assert.Equal(NextVersion, viewModel.SelectedVariant?.Offering.Metadata);

        viewModel.SelectedVersion = viewModel.VersionChoices.Single(version => version.Id == "1.0");

        Assert.Equal(2, viewModel.VariantChoices.Count);
        Assert.Null(viewModel.SelectedVariant);
    }

    [Fact]
    public async Task CreateValidatesFieldsInOrderBeforeCreating() {
        CreateFactoryResult? created = null;
        var viewModel = CreateViewModel([Offer(Standard), Offer(Experimental)], result => {
            created = result;

            return Task.CompletedTask;
        });

        await viewModel.CreateCommand.ExecuteAsync(null);

        Assert.Equal("Enter a factory name.", viewModel.FactoryNameError);

        viewModel.FactoryName = "  Main Base  ";
        await viewModel.CreateCommand.ExecuteAsync(null);

        Assert.Empty(viewModel.FactoryNameError);
        Assert.Equal("Select a variant.", viewModel.VariantError);

        viewModel.SelectedVariant = viewModel.VariantChoices.Single(variant => variant.Offering.Metadata == Experimental);
        await viewModel.CreateCommand.ExecuteAsync(null);

        Assert.Empty(viewModel.VariantError);
        Assert.Equal(new CreateFactoryResult("/factories/main", "Main Base", Offer(Experimental)), created);
    }

    [Fact]
    public void LabelsVariantsWithTheirRepositoryOnlyWhenARepositoryDuplicatesThem() {
        var viewModel = CreateViewModel(
            [Offer(Standard, "Official"), Offer(Standard, "Community"), Offer(Experimental, "Official")],
            _ => Task.CompletedTask
        );

        viewModel.SelectedVersion = viewModel.VersionChoices.Single();

        Assert.Equal(
            ["Standard (Official)", "Standard (Community)", "Experimental"],
            viewModel.VariantChoices.Select(variant => variant.DisplayName)
        );
    }

    [Fact]
    public async Task CreateReportsTheRepositoryTheUserPicked() {
        CreateFactoryResult? created = null;
        var viewModel = CreateViewModel([Offer(Standard, "Official"), Offer(Standard, "Community")], result => {
            created = result;

            return Task.CompletedTask;
        });
        viewModel.FactoryName = "Main";
        viewModel.SelectedVersion = viewModel.VersionChoices.Single();
        viewModel.SelectedVariant = viewModel.VariantChoices.Single(variant => variant.Offering.RepositoryName == "Community");

        await viewModel.CreateCommand.ExecuteAsync(null);

        Assert.Equal("Community", created?.Offering.RepositoryName);
    }

    private static CreateFactoryViewModel CreateViewModel(
        IReadOnlyList<GameOffering> games,
        Func<CreateFactoryResult, Task> create
    ) {
        return new CreateFactoryViewModel("/factories/main", games, string.Empty, create, () => { }, () => { });
    }
}
