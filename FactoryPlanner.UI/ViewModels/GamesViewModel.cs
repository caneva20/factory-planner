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
/// <summary>Shows the plan for approval, runs it when approved and reports the result in the same window.</summary>
/// <param name="run">Runs the approved plan. It throws when the run fails.</param>
/// <returns>The stop when nothing was changed and the plan should be reviewed again; otherwise null.</returns>
public delegate Task<InstallStoppedException?> InstallReview(InstallPlan plan, InstallStoppedException? previous, Func<Task> run);

public sealed partial class GamesViewModel : ViewModelBase {
    private readonly SettingsService _settings;
    private readonly Func<string, Task> _openLink;
    private readonly Func<string, Task<string?>> _selectFolder;
    private readonly InstallReview _review;
    private readonly Func<Task> _showAppUpdate;
    private readonly Dictionary<string, string> _working = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Task<Bitmap?>> _art = new(StringComparer.Ordinal);

    public GamesViewModel(
        SettingsService settings,
        Func<string, Task> openLink,
        Func<string, Task<string?>> selectFolder,
        InstallReview review,
        Func<Task> showAppUpdate
    ) {
        _settings = settings;
        _openLink = openLink;
        _selectFolder = selectFolder;
        _review = review;
        _showAppUpdate = showAppUpdate;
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
                    () => InstallAsync(catalog, reinstall: false),
                    () => InstallAsync(catalog, reinstall: true),
                    () => RemoveAsync(extractor),
                    _openLink,
                    _showAppUpdate
                );
                card.Progress = _working.GetValueOrDefault(extractor.GameId);
                if (extractor.Art is { } art) {
                    _ = ShowArtAsync(card, art);
                }
                return card;
            })
            .ToArray();
        OffersGames = _settings.Sources.OffersGames;
    }

    private async Task InstallAsync(CatalogExtractor catalog, bool reinstall) {
        var extractor = catalog.Extractor;
        var recipe = catalog.Recipe;
        if (recipe is null) return;
        var folder = await ChooseGameFolderAsync(extractor, recipe);
        if (folder is null) return;

        InstallStoppedException? stopped = null;
        IReadOnlyList<string> replace = [];
        do {
            var existing = _settings.InstallRecordFor(extractor.GameId);
            var plan = InstallPlan.ForInstall(catalog, recipe, folder, existing, replace, reinstall);
            stopped = await RunAsync(plan, stopped, record => _settings.SaveInstallAsync(record!));
            if (stopped is { Reason: StopReason.Conflict }) replace = stopped.Files;
        } while (stopped is not null);
    }

    private async Task RemoveAsync(IndexExtractorDocument extractor) {
        var record = _settings.InstallRecordFor(extractor.GameId);
        if (record is null) return;
        if (!record.HasFilesOnDisk()) {
            await _settings.RemoveExtractorAsync(extractor.GameId);
            return;
        }

        InstallStoppedException? stopped = null;
        do {
            var plan = InstallPlan.ForRemove(extractor, record);
            stopped = await RunAsync(plan, stopped, _ => _settings.RemoveExtractorAsync(extractor.GameId));
        } while (stopped is not null);
    }

    // The view reviews the plan, runs it on approval and reports the result. It returns the stop when the run
    // changed nothing because the situation differed from the review, so the plan can be reviewed again.
    private Task<InstallStoppedException?> RunAsync(InstallPlan plan, InstallStoppedException? previous, Func<InstallRecord?, Task> apply) {
        async Task Run() {
            SetWorking(plan.GameId, plan.Action switch {
                InstallAction.Install => "Installing…",
                InstallAction.Update => "Updating…",
                InstallAction.Reinstall => "Reinstalling…",
                _ => "Removing…"
            });
            try {
                var record = await _settings.CreateInstallExecutor().RunAsync(new PlanApproval(plan), CancellationToken.None);
                await apply(record);
            } finally {
                SetWorking(plan.GameId, null);
            }
        }

        return _review(plan, previous, Run);
    }

    private void SetWorking(string gameId, string? text) {
        if (text is null) _working.Remove(gameId);
        else _working[gameId] = text;
        foreach (var card in Cards.Where(card => card.GameId == gameId)) card.Progress = text;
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
