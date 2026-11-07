using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
            new WorkspaceApplication(GameCatalog.Default),
            settings,
            GameCatalog.Default.SupportedGames,
            _ => Task.FromResult<string?>(factoryPath),
            (title, _) => {
                errors.Add(title);

                return Task.CompletedTask;
            }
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

            Assert.Equal(factoryPath, Assert.Single(viewModel.Recents).Path);
        } finally {
            window.Close();
        }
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
