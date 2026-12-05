using FactoryPlanner.Installation;
using FactoryPlanner.Tests.Support;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class HomeInteractionTests : IDisposable {
    private readonly string _temporaryPath = Path.Combine(
        Path.GetTempPath(),
        $"factory-planner-home-tests-{Guid.NewGuid():N}"
    );

    [AvaloniaFact]
    public async Task NewFactoryCreatesAFolderNamedAfterTheFactoryAndOpensIt() {
        var parentPath = Path.Combine(_temporaryPath, "factories");
        var settings = new SettingsService(Path.Combine(_temporaryPath, "settings"));
        var errors = new List<string>();
        var viewModel = new HomeViewModel(
            new WorkspaceApplication(TestDefinitions.Source),
            settings,
            _ => Task.FromResult<string?>(parentPath),
            (title, _) => {
                errors.Add(title);

                return Task.CompletedTask;
            },
            _ => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null),
            async form => {
                CreateFactoryOutcome? outcome = null;
                form.Completed += completed => outcome = completed;
                await form.ChangeLocationCommand.ExecuteAsync(null);
                form.FactoryName = "Main: Base";
                form.SelectedVersion = form.VersionChoices.Single(version => version.Id == TestDefinitions.NextVersion.VersionId);
                await form.CreateCommand.ExecuteAsync(null);

                return outcome;
            }
        );
        WorkspaceSession? opened = null;
        viewModel.WorkspaceOpened += workspace => opened = workspace;

        await viewModel.BeginCreateFactory();

        var factoryPath = Path.Combine(parentPath, "Main- Base");
        Assert.Empty(errors);
        Assert.Equal("Main: Base", opened?.Workspace.Name);
        Assert.Equal(TestDefinitions.NextVersion, opened?.Workspace.Game);
        Assert.True(Directory.Exists(factoryPath));
        Assert.Equal(parentPath, settings.FactoryParentFolder);
        Assert.Equal(opened?.Workspace.Game, settings.LastFactoryGame);
        Assert.Equal(
            TestDefinitions.Offerings.Single(offering => offering.Game == TestDefinitions.NextVersion).RepositoryId,
            settings.LastFactoryRepositoryId
        );

        viewModel.Activate();

        Assert.Equal(factoryPath, viewModel.Continue?.Path);
        Assert.Empty(viewModel.Recents);
        Assert.False(viewModel.Continue!.HasPreview);
        Assert.False(viewModel.Continue.HasPlanNames);
    }

    [AvaloniaFact]
    public async Task NewFactoryOffersTheLastCreatedGameAndFolder() {
        var settings = new SettingsService(Path.Combine(_temporaryPath, "settings"));
        var lastOffering = TestDefinitions.Offerings.Single(offering => offering.Game == TestDefinitions.Experimental);
        var parentPath = Path.Combine(_temporaryPath, "factories");
        settings.RecordCreatedFactory(Path.Combine(parentPath, "Old"), "Old", lastOffering);
        CreateFactoryViewModel? shown = null;
        var viewModel = new HomeViewModel(
            new WorkspaceApplication(TestDefinitions.Source),
            settings,
            _ => Task.FromResult<string?>(null),
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null),
            form => {
                shown = form;

                return Task.FromResult<CreateFactoryOutcome?>(null);
            }
        );

        await viewModel.BeginCreateFactory();

        Assert.Equal(lastOffering, shown?.SelectedVariant?.Offering);
        Assert.Equal(parentPath, shown?.ParentFolder);
        Assert.True(viewModel.IsShowingActions);
    }

    [AvaloniaFact]
    public async Task GetMoreGamesFromNewFactoryOpensTheGamesScreen() {
        var viewModel = new HomeViewModel(
            new WorkspaceApplication(TestDefinitions.Source),
            new SettingsService(Path.Combine(_temporaryPath, "settings")),
            _ => Task.FromResult<string?>(null),
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null),
            form => {
                CreateFactoryOutcome? outcome = null;
                form.Completed += completed => outcome = completed;
                form.GetMoreGamesCommand.Execute(null);

                return Task.FromResult(outcome);
            }
        );

        await viewModel.BeginCreateFactory();

        Assert.True(viewModel.IsShowingGames);
    }

    [AvaloniaFact]
    public async Task RecentsSplitTheLatestFactoryFromTheFilterableList() {
        var settings = new SettingsService(Path.Combine(_temporaryPath, "settings"));
        var application = new WorkspaceApplication(TestDefinitions.Source);
        var game = TestDefinitions.Games[0].Game;
        var shown = new List<string>();
        var viewModel = new HomeViewModel(
            application,
            settings,
            _ => Task.FromResult<string?>(null),
            (_, _) => Task.CompletedTask,
            path => {
                shown.Add(path);

                return Task.CompletedTask;
            },
            _ => Task.CompletedTask,
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null),
            _ => Task.FromResult<CreateFactoryOutcome?>(null)
        );

        foreach (var name in new[] { "Alpha", "Beta", "Gamma" }) {
            var path = Path.Combine(_temporaryPath, name);
            application.CreateFactory(path, name, game).SaveAll();
            application.CloseFactory(UnsavedChangesChoice.Discard);
            settings.RecordRecentFactory(path, name);
        }

        viewModel.Activate();

        Assert.Equal("Gamma", viewModel.Continue?.Name);
        Assert.Equal(["Beta", "Alpha"], viewModel.Recents.Select(item => item.Name));

        viewModel.FilterText = "alp";

        Assert.Equal("Alpha", Assert.Single(viewModel.Recents).Name);

        viewModel.FilterText = "zzz";

        Assert.True(viewModel.HasNoMatches);

        viewModel.FilterText = "";
        await viewModel.Continue!.ShowInFolderCommand.ExecuteAsync(null);

        Assert.Equal(Path.Combine(_temporaryPath, "Gamma"), Assert.Single(shown));

        viewModel.Recents[0].ForgetCommand.Execute(null);

        Assert.Equal(["Alpha"], viewModel.Recents.Select(item => item.Name));
    }

    [AvaloniaFact]
    public void MissingFactoriesStayInTheListWithTheirReason() {
        var settings = new SettingsService(Path.Combine(_temporaryPath, "settings"));
        settings.RecordRecentFactory(Path.Combine(_temporaryPath, "gone"), "Gone");
        var viewModel = new HomeViewModel(
            new WorkspaceApplication(TestDefinitions.Source),
            settings,
            _ => Task.FromResult<string?>(null),
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null),
            _ => Task.FromResult<CreateFactoryOutcome?>(null)
        );

        Assert.Null(viewModel.Continue);
        Assert.False(viewModel.HasNoRecents);
        Assert.Equal("The factory folder is missing.", Assert.Single(viewModel.Recents).UnavailableReason);
    }

    [AvaloniaFact]
    public async Task UnreachableRepositoriesShowAProblemAndRetryOpensTheForm() {
        var source = new ToggleableSource(TestDefinitions.Source) { Reachable = false };
        CreateFactoryViewModel? shown = null;
        var viewModel = new HomeViewModel(
            new WorkspaceApplication(source),
            new SettingsService(Path.Combine(_temporaryPath, "settings")),
            _ => Task.FromResult<string?>(null),
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null),
            form => {
                shown = form;

                return Task.FromResult<CreateFactoryOutcome?>(null);
            }
        );

        await viewModel.BeginCreateFactory();

        Assert.True(viewModel.HasRepositoryProblem);
        Assert.Contains("down.example", viewModel.RepositoryProblem);
        Assert.False(viewModel.IsShowingActions);
        Assert.Null(shown);

        source.Reachable = true;
        await viewModel.RetryRepositoriesCommand.ExecuteAsync(null);

        Assert.False(viewModel.HasRepositoryProblem);
        Assert.NotNull(shown);
    }

    [AvaloniaFact]
    public async Task BackFromTheProblemReturnsToTheActions() {
        var viewModel = new HomeViewModel(
            new WorkspaceApplication(new ToggleableSource(TestDefinitions.Source) { Reachable = false }),
            new SettingsService(Path.Combine(_temporaryPath, "settings")),
            _ => Task.FromResult<string?>(null),
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null),
            _ => Task.FromResult<CreateFactoryOutcome?>(null)
        );
        await viewModel.BeginCreateFactory();

        viewModel.DismissRepositoryProblemCommand.Execute(null);

        Assert.False(viewModel.HasRepositoryProblem);
        Assert.True(viewModel.IsShowingActions);
    }

    [AvaloniaFact]
    public async Task APartiallyUnreachableListingStillOpensTheFormWithANotice() {
        CreateFactoryViewModel? shown = null;
        var viewModel = new HomeViewModel(
            new WorkspaceApplication(new ToggleableSource(TestDefinitions.Source) { Reachable = true, ExtraFailure = true }),
            new SettingsService(Path.Combine(_temporaryPath, "settings")),
            _ => Task.FromResult<string?>(null),
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null),
            form => {
                shown = form;

                return Task.FromResult<CreateFactoryOutcome?>(null);
            }
        );

        await viewModel.BeginCreateFactory();

        Assert.False(viewModel.HasRepositoryProblem);
        Assert.True(shown?.HasRepositoryNotice);
        Assert.Contains("down.example", shown!.RepositoryNotice);
    }

    private sealed class ToggleableSource(IGameDefinitionSource inner) : IGameDefinitionSource {
        public bool Reachable { get; set; }
        public bool ExtraFailure { get; set; }

        public async Task<GameListing> ListGamesAsync(CancellationToken cancellationToken = default) {
            var down = new RepositoryListing { Location = "https://down.example/index.json", Error = "Unreachable." };

            if (!Reachable) {
                return new GameListing([down]);
            }

            var listing = await inner.ListGamesAsync(cancellationToken);

            return ExtraFailure ? new GameListing([.. listing.Repositories, down]) : listing;
        }

        public Task<DownloadedDefinition> DownloadAsync(string repositoryLocation, GameReference game, CancellationToken cancellationToken = default) =>
            inner.DownloadAsync(repositoryLocation, game, cancellationToken);
    }

    public void Dispose() {
        if (Directory.Exists(_temporaryPath)) {
            Directory.Delete(_temporaryPath, true);
        }
    }
}
