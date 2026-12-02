using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using FactoryPlanner.Definitions;
using FactoryPlanner.Installation;
using FactoryPlanner.Sources;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

/// <summary>The default source's extractor catalog, with each game's install status and art.</summary>
public sealed partial class GamesViewModel : ViewModelBase {
    private readonly SettingsService _settings;
    private readonly Func<string, Task> _openLink;
    private readonly Func<string, Task<string?>> _selectFolder;
    private readonly Func<string, string, Task> _showError;
    private readonly Func<InstallPlan, InstallStoppedException?, Task<bool>> _review;
    private readonly Dictionary<string, Task<Bitmap?>> _art = new(StringComparer.Ordinal);

    public GamesViewModel(
        SettingsService settings,
        Func<string, Task> openLink,
        Func<string, Task<string?>> selectFolder,
        Func<string, string, Task> showError,
        Func<InstallPlan, InstallStoppedException?, Task<bool>> review
    ) {
        _settings = settings;
        _openLink = openLink;
        _selectFolder = selectFolder;
        _showError = showError;
        _review = review;
        _settings.Sources.Changed += () => Dispatcher.UIThread.Post(Refresh);
        _settings.InstallsChanged += () => Dispatcher.UIThread.Post(Refresh);
        Refresh();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoCards))]
    public partial IReadOnlyList<GameCardViewModel> Cards { get; private set; } = [];

    /// <summary>Whether any source offers a game definition, so a factory can be created.</summary>
    [ObservableProperty]
    public partial bool OffersGames { get; private set; }

    public bool HasNoCards => Cards.Count == 0;

    public void Refresh() {
        Cards = _settings.ExtractorCatalog
            .Select(catalog => {
                var extractor = catalog.Extractor;
                var card = new GameCardViewModel(
                    extractor,
                    catalog.Recipe,
                    _settings.IsInstallRecorded(extractor.GameId),
                    _settings.Sources.HasDiscoveredSource(extractor.SourceId),
                    _settings.Sources.DiscoveredExtractorVersion(extractor.SourceId)
                        ?? _settings.InstallRecordFor(extractor.GameId)?.Version,
                    GameAccent.For(extractor.GameId),
                    _openLink,
                    () => InstallAsync(catalog),
                    () => RemoveAsync(extractor),
                    _openLink
                );
                if (extractor.Art is { } art) {
                    _ = ShowArtAsync(card, art);
                }
                return card;
            })
            .ToArray();
        OffersGames = _settings.Sources.OffersGames;
    }

    private async Task InstallAsync(CatalogExtractor catalog) {
        var extractor = catalog.Extractor;
        var recipe = catalog.Recipe;
        if (recipe is null) return;
        var folder = await ChooseGameFolderAsync(extractor, recipe);
        if (folder is null) return;

        var outcome = new RunOutcome(Review: true, Stopped: null);
        while (outcome.Review) {
            var existing = _settings.InstallRecordFor(extractor.GameId);
            var plan = InstallPlan.ForInstall(catalog, recipe, folder, existing);
            outcome = await RunAsync(plan, outcome.Stopped, record => _settings.SaveInstallAsync(record!));
        }
    }

    private async Task RemoveAsync(IndexExtractorDocument extractor) {
        var record = _settings.InstallRecordFor(extractor.GameId);
        if (record is null) return;
        if (!record.HasFiles) {
            await _settings.RemoveExtractorAsync(extractor.GameId);
            return;
        }

        var outcome = new RunOutcome(Review: true, Stopped: null);
        while (outcome.Review) {
            var plan = InstallPlan.ForRemove(extractor, record);
            outcome = await RunAsync(plan, outcome.Stopped, _ => _settings.RemoveExtractorAsync(extractor.GameId));
        }
    }

    /// <param name="Review">Whether the run stopped before changing anything and the user should review again.</param>
    private readonly record struct RunOutcome(bool Review, InstallStoppedException? Stopped);

    private async Task<RunOutcome> RunAsync(InstallPlan plan, InstallStoppedException? previous, Func<InstallRecord?, Task> apply) {
        if (!await _review(plan, previous)) return new RunOutcome(false, null);
        try {
            var record = await _settings.CreateInstallExecutor().RunAsync(new PlanApproval(plan), CancellationToken.None);
            await apply(record);
        } catch (InstallStoppedException exception) when (exception.Reason != StopReason.Blocked) {
            return new RunOutcome(true, exception);
        } catch (Exception exception) when (
            exception is InstallStoppedException or IOException or UnauthorizedAccessException
                or RepositoryUnreachableException or InvalidDataException
        ) {
            await _showError("Can't change the extractor", exception.Message);
        }
        return new RunOutcome(false, null);
    }

    private async Task<string?> ChooseGameFolderAsync(IndexExtractorDocument extractor, InstallRecipe recipe) {
        if (_settings.InstallRecordFor(extractor.GameId)?.GameFolder is { } known && Directory.Exists(known)) return known;
        return SteamLocator.ForCurrentOs().FindGameFolder(recipe.SteamAppId)
            ?? await _selectFolder($"Select the {extractor.Name} game folder");
    }

    private async Task ShowArtAsync(GameCardViewModel card, string url) {
        if (!_art.TryGetValue(url, out var art)) {
            art = LoadArtAsync(url);
            _art[url] = art;
        }
        card.Art = await art;
        if (card.Art == null) {
            _art.Remove(url);
        }
    }

    // Art is decorative: any read or decode failure leaves the card on its initial.
    private async Task<Bitmap?> LoadArtAsync(string url) {
        try {
            var bytes = await _settings.ReadCatalogArtAsync(url, CancellationToken.None);
            return new Bitmap(new MemoryStream(bytes));
        } catch (Exception) {
            return null;
        }
    }
}
