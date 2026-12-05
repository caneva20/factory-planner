using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI.Tests;

public sealed class CreateFactoryViewModelTests : IDisposable {
    private static readonly SupportedGameMetadata Standard =
        new(new GameReference("sample-game", "1.0", "standard"), "Sample Game", "1.0", "Standard");

    private static readonly SupportedGameMetadata Experimental =
        new(new GameReference("sample-game", "1.0", "experimental"), "Sample Game", "1.0", "Experimental");

    private readonly string _parentPath = Path.Combine(
        Path.GetTempPath(),
        $"factory-planner-create-tests-{Guid.NewGuid():N}"
    );

    private static GameOffering Offer(SupportedGameMetadata metadata, string repository = "Official") =>
        new(metadata, repository.ToLowerInvariant(), repository, $"file:///{repository.ToLowerInvariant()}.json");

    private static readonly SupportedGameMetadata NextVersion =
        new(new GameReference("sample-game", "2.0", "standard"), "Sample Game", "2.0", "Standard");

    [Fact]
    public void SelectsOnlyChoicesAndResetsDependentSelections() {
        var viewModel = CreateViewModel([Offer(Standard), Offer(Experimental), Offer(NextVersion)]);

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
    public void PreselectsTheLastCreatedOfferingFromTheSameRepository() {
        var viewModel = CreateViewModel(
            [Offer(Standard, "Official"), Offer(Standard, "Community"), Offer(Experimental)],
            lastGame: Standard.Game,
            lastRepositoryId: "community"
        );

        Assert.Equal("Community", viewModel.SelectedVariant?.Offering.RepositoryName);

        var unknown = CreateViewModel([Offer(Standard), Offer(Experimental)], lastGame: new GameReference("other", "1.0", "standard"));

        Assert.Null(unknown.SelectedVariant);
    }

    [Fact]
    public void LabelsVariantsWithTheirRepositoryOnlyWhenARepositoryDuplicatesThem() {
        var viewModel = CreateViewModel([Offer(Standard, "Official"), Offer(Standard, "Community"), Offer(Experimental)]);

        viewModel.SelectedVersion = viewModel.VersionChoices.Single();

        Assert.Equal(
            ["Standard (Official)", "Standard (Community)", "Experimental"],
            viewModel.VariantChoices.Select(variant => variant.DisplayName)
        );
    }

    [Fact]
    public async Task FolderPathFollowsTheNameAndRejectsANonEmptyFolder() {
        var occupied = Path.Combine(_parentPath, "Main Base");
        Directory.CreateDirectory(occupied);
        File.WriteAllText(Path.Combine(occupied, "notes.txt"), "content");
        var otherParent = Path.Combine(_parentPath, "other");
        var viewModel = CreateViewModel([Offer(Standard)], selectFolder: _ => Task.FromResult<string?>(otherParent));

        viewModel.FactoryName = " Main Base ";

        Assert.Equal(occupied, viewModel.FolderPath);
        Assert.Equal("This folder already exists and is not empty.", viewModel.LocationError);

        await viewModel.ChangeLocationCommand.ExecuteAsync(null);

        Assert.Equal(Path.Combine(otherParent, "Main Base"), viewModel.FolderPath);
        Assert.Empty(viewModel.LocationError);
    }

    [Fact]
    public async Task CancellingTheFolderPickerKeepsTheLocation() {
        var viewModel = CreateViewModel([Offer(Standard)], selectFolder: _ => Task.FromResult<string?>(null));

        await viewModel.ChangeLocationCommand.ExecuteAsync(null);

        Assert.Equal(_parentPath, viewModel.ParentFolder);
    }

    [Fact]
    public async Task CreateValidatesTheNameAndGameBeforeCreating() {
        CreateFactoryResult? requested = null;
        CreateFactoryOutcome? outcome = null;
        var viewModel = CreateViewModel([Offer(Standard), Offer(Experimental)], request => {
            requested = request;

            return new WorkspaceApplication(TestDefinitions.Source)
                .CreateFactoryAsync(request.Path, request.Name, TestDefinitions.Offerings[0]);
        });
        viewModel.Completed += completed => outcome = completed;

        await viewModel.CreateCommand.ExecuteAsync(null);

        Assert.Equal("Enter a factory name.", viewModel.FactoryNameError);

        viewModel.FactoryName = "...";
        await viewModel.CreateCommand.ExecuteAsync(null);

        Assert.Equal("This name can't be used as a folder name.", viewModel.FactoryNameError);
        Assert.Equal("Select a variant.", viewModel.VariantError);
        Assert.Null(requested);

        viewModel.SelectedVariant = viewModel.VariantChoices.Single(variant => variant.Offering.Metadata == Experimental);

        viewModel.FactoryName = "  Main Base  ";
        await viewModel.CreateCommand.ExecuteAsync(null);

        var expected = new CreateFactoryResult(Path.Combine(_parentPath, "Main Base"), "Main Base", Offer(Experimental));
        Assert.Equal(expected, requested);
        Assert.Equal(expected, Assert.IsType<FactoryCreated>(outcome).Request);
    }

    [Fact]
    public async Task ACreateFailureStaysInTheFormWithTheReason() {
        CreateFactoryOutcome? outcome = null;
        var viewModel = CreateViewModel(
            [Offer(Standard)],
            _ => Task.FromException<WorkspaceSession>(new InvalidOperationException("The definition could not be downloaded."))
        );
        viewModel.Completed += completed => outcome = completed;
        viewModel.FactoryName = "Main";

        await viewModel.CreateCommand.ExecuteAsync(null);

        Assert.Null(outcome);
        Assert.True(viewModel.HasCreateError);
        Assert.Equal("The definition could not be downloaded.", viewModel.CreateError);
    }

    [Fact]
    public void GetMoreGamesCompletesWithTheRequest() {
        CreateFactoryOutcome? outcome = null;
        var viewModel = CreateViewModel([Offer(Standard)]);
        viewModel.Completed += completed => outcome = completed;

        viewModel.GetMoreGamesCommand.Execute(null);

        Assert.IsType<MoreGamesRequested>(outcome);
    }

    private CreateFactoryViewModel CreateViewModel(
        IReadOnlyList<GameOffering> games,
        Func<CreateFactoryResult, Task<WorkspaceSession>>? create = null,
        GameReference? lastGame = null,
        string? lastRepositoryId = null,
        Func<string, Task<string?>>? selectFolder = null
    ) {
        return new CreateFactoryViewModel(
            games,
            _parentPath,
            lastGame,
            lastRepositoryId,
            string.Empty,
            create ?? (_ => throw new InvalidOperationException("Creation was not expected.")),
            selectFolder ?? (_ => Task.FromResult<string?>(null)),
            new WorkspaceApplication(TestDefinitions.Source).IsFactoryLocationAvailable
        );
    }

    public void Dispose() {
        if (Directory.Exists(_parentPath)) {
            Directory.Delete(_parentPath, true);
        }
    }
}
