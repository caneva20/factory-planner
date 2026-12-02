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
    public async Task CreateFactoryShowsTheFormAndOpensTheCreatedWorkspace() {
        var factoryPath = Path.Combine(_temporaryPath, "factory");
        Directory.CreateDirectory(factoryPath);
        var settings = new SettingsService(Path.Combine(_temporaryPath, "settings"));
        var errors = new List<string>();
        var viewModel = new HomeViewModel(
            new WorkspaceApplication(TestDefinitions.Source),
            settings,
            _ => Task.FromResult<string?>(factoryPath),
            (title, _) => {
                errors.Add(title);

                return Task.CompletedTask;
            },
            _ => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null)
        );
        WorkspaceSession? opened = null;
        viewModel.WorkspaceOpened += workspace => opened = workspace;
        var view = new HomeView { DataContext = viewModel };
        var window = new Window { Content = view };
        window.Show();

        try {
            await viewModel.BeginCreateFactory();

            Assert.Same(viewModel.CreateFactoryForm, FindCreateFactoryPanel(view)?.DataContext);

            viewModel.CreateFactoryForm!.CancelCommand.Execute(null);

            Assert.Null(FindCreateFactoryPanel(view));
            Assert.True(viewModel.IsShowingActions);

            await viewModel.BeginCreateFactory();
            var form = viewModel.CreateFactoryForm!;
            form.FactoryName = "Main Base";
            form.SelectedVersion = form.VersionChoices.Single(version => version.Id == "2.0");
            await form.CreateCommand.ExecuteAsync(null);

            Assert.Empty(errors);
            Assert.Equal("Main Base", opened?.Workspace.Name);
            Assert.Null(viewModel.CreateFactoryForm);

            viewModel.Activate();

            Assert.Equal(factoryPath, viewModel.Continue?.Path);
            Assert.Empty(viewModel.Recents);
            Assert.False(viewModel.Continue!.HasPreview);
            Assert.False(viewModel.Continue.HasPlanNames);
        } finally {
            window.Close();
        }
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
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null)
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
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null)
        );

        Assert.Null(viewModel.Continue);
        Assert.False(viewModel.HasNoRecents);
        Assert.Equal("The factory folder is missing.", Assert.Single(viewModel.Recents).UnavailableReason);
    }

    [AvaloniaFact]
    public async Task UnreachableRepositoriesShowAProblemAndRetryOpensTheForm() {
        var factoryPath = Path.Combine(_temporaryPath, "factory");
        Directory.CreateDirectory(factoryPath);
        var source = new ToggleableSource(TestDefinitions.Source) { Reachable = false };
        var viewModel = new HomeViewModel(
            new WorkspaceApplication(source),
            new SettingsService(Path.Combine(_temporaryPath, "settings")),
            _ => Task.FromResult<string?>(factoryPath),
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null)
        );

        await viewModel.BeginCreateFactory();

        Assert.True(viewModel.HasRepositoryProblem);
        Assert.Contains("down.example", viewModel.RepositoryProblem);
        Assert.False(viewModel.IsShowingActions);
        Assert.Null(viewModel.CreateFactoryForm);

        source.Reachable = true;
        await viewModel.RetryRepositoriesCommand.ExecuteAsync(null);

        Assert.False(viewModel.HasRepositoryProblem);
        Assert.NotNull(viewModel.CreateFactoryForm);
    }

    [AvaloniaFact]
    public async Task BackFromTheProblemReturnsToTheActions() {
        var factoryPath = Path.Combine(_temporaryPath, "factory");
        Directory.CreateDirectory(factoryPath);
        var viewModel = new HomeViewModel(
            new WorkspaceApplication(new ToggleableSource(TestDefinitions.Source) { Reachable = false }),
            new SettingsService(Path.Combine(_temporaryPath, "settings")),
            _ => Task.FromResult<string?>(factoryPath),
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null)
        );
        await viewModel.BeginCreateFactory();

        viewModel.DismissRepositoryProblemCommand.Execute(null);

        Assert.False(viewModel.HasRepositoryProblem);
        Assert.True(viewModel.IsShowingActions);
    }

    [AvaloniaFact]
    public async Task APartiallyUnreachableListingStillOpensTheFormWithANotice() {
        var factoryPath = Path.Combine(_temporaryPath, "factory");
        Directory.CreateDirectory(factoryPath);
        var viewModel = new HomeViewModel(
            new WorkspaceApplication(new ToggleableSource(TestDefinitions.Source) { Reachable = true, ExtraFailure = true }),
            new SettingsService(Path.Combine(_temporaryPath, "settings")),
            _ => Task.FromResult<string?>(factoryPath),
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null)
        );

        await viewModel.BeginCreateFactory();

        Assert.False(viewModel.HasRepositoryProblem);
        Assert.True(viewModel.CreateFactoryForm?.HasRepositoryNotice);
        Assert.Contains("down.example", viewModel.CreateFactoryForm!.RepositoryNotice);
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

    private static CreateFactoryPanel? FindCreateFactoryPanel(HomeView view) {
        Dispatcher.UIThread.RunJobs();

        return view.GetVisualDescendants().OfType<CreateFactoryPanel>().FirstOrDefault();
    }

    public void Dispose() {
        if (Directory.Exists(_temporaryPath)) {
            Directory.Delete(_temporaryPath, true);
        }
    }
}
