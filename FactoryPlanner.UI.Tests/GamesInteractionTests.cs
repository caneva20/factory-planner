using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.Definitions;
using FactoryPlanner.Installation;
using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class GamesInteractionTests : IDisposable {
    private const string Extractor =
        """{"gameId":"foundry","name":"FOUNDRY","sourceId":"foundry-export","version":"0.1.0","download":"https://example.org/a.zip","guide":"https://example.org/guide"}""";

    private const string Recipe =
        """{"gameId":"foundry","name":"FOUNDRY","sourceId":"foundry-export","version":"0.1.0","download":"https://example.org/a.zip","guide":"https://example.org/guide","install":[{"requires":1,"locate":{"steam":{"appId":1}},"archive":{"url":"https://example.org/a.zip","sha256":"0000000000000000000000000000000000000000000000000000000000000000"},"extractTo":"Mods"}]}""";

    private readonly string _temporaryPath = Path.Combine(
        Path.GetTempPath(),
        $"factory-planner-games-tests-{Guid.NewGuid():N}"
    );

    [AvaloniaFact]
    public void HomeLeadsWithTheCatalogWhileNoGameIsAvailable() {
        var (view, viewModel) = Mount(SeedSources(installed: false));

        Assert.True(viewModel.NeedsGame);
        Assert.False(viewModel.IsShowingFirstFactory);
        var card = Assert.Single(Cards(view));
        Assert.Contains("FOUNDRY", Texts(card));
        Assert.Contains("Not installed", Texts(card));
        Assert.True(Button(card, "Download").IsEffectivelyVisible);
        Assert.True(Button(card, "Guide").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void AnInstalledExtractorShowsInstalledWithoutDownload() {
        var (view, viewModel) = Mount(SeedSources(installed: true));

        viewModel.ShowGamesCommand.Execute(null);

        var card = Assert.Single(Cards(view));
        Assert.Contains("Installed", Texts(card));
        Assert.False(Button(card, "Download").IsEffectivelyVisible);
        Assert.True(Button(card, "Guide").IsEffectivelyVisible);
    }

    [AvaloniaTheory]
    [InlineData("0.0.9", "Update available")]
    [InlineData("0.1.0", "Installed")]
    [InlineData("0.2.0", "Installed")]
    [InlineData("nightly", "Installed")]
    [InlineData(null, "Installed")]
    public void TheCardComparesTheExportVersionWithTheCatalog(string? exportVersion, string status) {
        var (view, _) = Mount(SeedSources(installed: true, exportVersion));

        var card = Assert.Single(Cards(view));
        Assert.Contains(status, Texts(card));
    }

    [AvaloniaFact]
    public void AnExtractorWithoutARecipeOffersNoInstall() {
        var (view, _) = Mount(SeedSources(installed: false));

        var card = Assert.Single(Cards(view));
        Assert.False(Button(card, "Install").IsEffectivelyVisible);
        Assert.Contains("A newer Factory Planner adds Install.", Texts(card));
        Assert.True(Button(card, "Download").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task DecliningTheReviewLeavesTheCardNotInstalled() {
        var reviewed = new List<string>();
        var (view, _) = Mount(
            SeedSources(installed: false, withRecipe: true),
            folder: Path.Combine(_temporaryPath, "game"),
            review: plan => {
                reviewed.Add(plan.GameFolder);
                return Task.FromResult<FactoryPlanner.Installation.InstallStoppedException?>(null);
            }
        );
        var card = Assert.Single(Cards(view));
        Assert.True(Button(card, "Install").IsEffectivelyVisible);

        await ((IAsyncRelayCommand)Button(card, "Install").Command!).ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        card = Assert.Single(Cards(view));
        Assert.Single(reviewed);
        Assert.Contains("Not installed", Texts(card));
        Assert.False(File.Exists(Path.Combine(_temporaryPath, "settings", "installs.json")));
    }

    [AvaloniaFact]
    public async Task RemovingARecordOnlyInstallDeletesTheRecordWithoutReview() {
        var settings = SeedSources(installed: false, withRecipe: true);
        File.WriteAllText(Path.Combine(settings, "installs.json"), """[{"gameId":"foundry"}]""");
        var (view, _) = Mount(settings, review: _ => throw new InvalidOperationException("No review expected."));
        var card = Assert.Single(Cards(view));
        Assert.Contains("Installed · Start the game to export", Texts(card));

        await ((IAsyncRelayCommand)MenuItem(card, "Remove").Command!).ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        card = Assert.Single(Cards(view));
        Assert.Contains("Not installed", Texts(card));
    }

    [AvaloniaFact]
    public void AnExportWithoutAnInstallRecordStillOffersInstallWhenTheAppCanInstall() {
        var (view, _) = Mount(SeedSources(installed: true, withRecipe: true));

        var card = Assert.Single(Cards(view));
        Assert.Contains("Not installed", Texts(card));
        Assert.True(Button(card, "Install").IsEffectivelyVisible);
        Assert.Equal(["Download zip"], VisibleMenuItems(card));
    }

    [AvaloniaFact]
    public void AnInstallTheAppMadeOffersReinstallAndRemove() {
        var settings = SeedSources(installed: false, withRecipe: true);
        File.WriteAllText(Path.Combine(settings, "installs.json"), """[{"gameId":"foundry"}]""");
        var (view, _) = Mount(settings);

        var card = Assert.Single(Cards(view));
        Assert.Equal(["Reinstall", "Remove"], VisibleMenuItems(card));
        Assert.False(Button(card, "Install").IsEffectivelyVisible);
        Assert.True(Button(card, "Guide").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void AnAvailableUpdateTakesThePrimarySlotAndLeavesRemoveInTheMenu() {
        var settings = SeedSources(installed: true, exportVersion: "0.0.9", withRecipe: true);
        File.WriteAllText(Path.Combine(settings, "installs.json"), """[{"gameId":"foundry"}]""");
        var (view, _) = Mount(settings);

        var card = Assert.Single(Cards(view));
        Assert.Contains("Update available", Texts(card));
        Assert.True(Button(card, "Update").IsEffectivelyVisible);
        Assert.Equal(["Remove"], VisibleMenuItems(card));
    }

    [AvaloniaFact]
    public void AGameTheAppCannotInstallHasNoMoreMenu() {
        var (view, _) = Mount(SeedSources(installed: true));

        var card = Assert.Single(Cards(view));
        Assert.False(card.GetVisualDescendants().OfType<IconButton>().Single().IsEffectivelyVisible);
        Assert.True(Button(card, "Guide").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task RemovingAnInstallWhoseFilesWereDeletedByHandNeedsNoReview() {
        var settings = SeedSources(installed: false, withRecipe: true);
        var gone = Path.Combine(_temporaryPath, "deleted-game");
        File.WriteAllText(
            Path.Combine(settings, "installs.json"),
            $$"""[{"gameId":"foundry","version":"0.1.0","gameFolder":"{{gone}}","files":["Mods/X/a.dll"]}]""");
        var (view, _) = Mount(settings, review: _ => throw new InvalidOperationException("No review expected."));
        var card = Assert.Single(Cards(view));

        await ((IAsyncRelayCommand)MenuItem(card, "Remove").Command!).ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        card = Assert.Single(Cards(view));
        Assert.Contains("Not installed", Texts(card));
    }

    [AvaloniaFact]
    public void GamesScreenOpensFromHomeAndReturns() {
        var (_, viewModel) = Mount(SeedSources(installed: true));

        viewModel.ShowGamesCommand.Execute(null);

        Assert.True(viewModel.IsShowingGames);
        Assert.False(viewModel.IsShowingActions);

        viewModel.CloseGamesCommand.Execute(null);

        Assert.False(viewModel.IsShowingGames);
        Assert.True(viewModel.IsShowingActions);
    }

    [AvaloniaFact]
    public async Task GuideAndDownloadOpenTheCatalogLinks() {
        var opened = new List<string>();
        var (_, viewModel) = Mount(SeedSources(installed: false), openLink: url => {
            opened.Add(url);

            return Task.CompletedTask;
        });
        var card = Assert.Single(viewModel.Games.Cards);

        await card.DownloadCommand.ExecuteAsync(null);
        await card.OpenGuideCommand.ExecuteAsync(null);

        Assert.Equal(["https://example.org/a.zip", "https://example.org/guide"], opened);
    }

    [AvaloniaFact]
    public async Task NewFactoryOpensTheGamesScreenWhenNoGameIsOffered() {
        var factoryPath = Path.Combine(_temporaryPath, "factory");
        Directory.CreateDirectory(factoryPath);
        var (_, viewModel) = Mount(SeedSources(installed: false), new EmptySource(), factoryPath);

        await viewModel.BeginCreateFactory();

        Assert.True(viewModel.IsShowingGames);
        Assert.False(viewModel.HasRepositoryProblem);
    }

    private string SeedSources(bool installed, string? exportVersion = null, bool withRecipe = false) {
        var settings = Path.Combine(_temporaryPath, "settings");
        Directory.CreateDirectory(settings);
        var export = new Uri(Path.Combine(_temporaryPath, "export", "index.json")).AbsoluteUri;
        var declared = exportVersion is null ? "" : "\"extractor\":{\"version\":\"" + exportVersion + "\"},";
        var discovered = installed
            ? $$$""",{"location":"{{{export}}}","discovered":true,"index":{"schemaVersion":1,"id":"foundry-export","name":"Export",{{{declared}}}"games":[]}}"""
            : string.Empty;
        File.WriteAllText(
            Path.Combine(settings, "sources.json"),
            $$$"""[{"location":"{{{DefaultRepository.IndexLocation}}}","index":{"schemaVersion":1,"id":"factory-planner","name":"Factory Planner","extractors":[{{{(withRecipe ? Recipe : Extractor)}}}]}}{{{discovered}}}]"""
        );

        return settings;
    }

    private static (HomeView View, HomeViewModel ViewModel) Mount(
        string settingsDirectory,
        IGameDefinitionSource? source = null,
        string? folder = null,
        Func<string, Task>? openLink = null,
        Func<FactoryPlanner.Installation.InstallPlan, Task<FactoryPlanner.Installation.InstallStoppedException?>>? review = null
    ) {
        var viewModel = new HomeViewModel(
            new WorkspaceApplication(source ?? new EmptySource()),
            new SettingsService(settingsDirectory),
            _ => Task.FromResult(folder),
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            openLink ?? (_ => Task.CompletedTask),
            (plan, _, _) => review?.Invoke(plan) ?? Task.FromResult<InstallStoppedException?>(null),
            _ => Task.FromResult<CreateFactoryOutcome?>(null)
        );
        var view = new HomeView { DataContext = viewModel };
        new Window { Content = view }.Show();
        Dispatcher.UIThread.RunJobs();

        return (view, viewModel);
    }

    private static IReadOnlyList<GameCard> Cards(HomeView view) {
        Dispatcher.UIThread.RunJobs();

        return view.GetVisualDescendants().OfType<GameCard>().Where(card => card.IsEffectivelyVisible).ToArray();
    }

    private static IReadOnlyList<string?> Texts(GameCard card) =>
        card.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToArray();

    private static MenuFlyout OpenMenu(GameCard card) {
        var more = card.GetVisualDescendants().OfType<IconButton>().Single();
        var flyout = (MenuFlyout)more.Flyout!;
        flyout.ShowAt(more);
        Dispatcher.UIThread.RunJobs();

        return flyout;
    }

    private static IReadOnlyList<string?> VisibleMenuItems(GameCard card) =>
        OpenMenu(card).Items.OfType<MenuItem>().Where(item => item.IsVisible).Select(item => item.Header as string).ToArray();

    private static MenuItem MenuItem(GameCard card, string header) =>
        OpenMenu(card).Items.OfType<MenuItem>().Single(item => Equals(item.Header, header));

    private static AppButton Button(GameCard card, string label) =>
        card.GetVisualDescendants().OfType<AppButton>().Single(button => Equals(button.Content, label));

    private sealed class EmptySource : IGameDefinitionSource {
        public Task<GameListing> ListGamesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new GameListing([]));

        public Task<DownloadedDefinition> DownloadAsync(string repositoryLocation, GameReference game, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    public void Dispose() {
        if (Directory.Exists(_temporaryPath)) {
            Directory.Delete(_temporaryPath, true);
        }
    }
}
