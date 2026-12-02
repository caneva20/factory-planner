using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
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
    private readonly Dictionary<string, Task<Bitmap?>> _art = new(StringComparer.Ordinal);

    public GamesViewModel(SettingsService settings, Func<string, Task> openLink) {
        _settings = settings;
        _openLink = openLink;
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
            .Select(extractor => {
                var card = new GameCardViewModel(
                    extractor,
                    _settings.IsInstallRecorded(extractor.GameId),
                    _settings.Sources.HasDiscoveredSource(extractor.SourceId),
                    _settings.Sources.DiscoveredExtractorVersion(extractor.SourceId),
                    GameAccent.For(extractor.GameId),
                    _openLink,
                    () => _settings.InstallExtractorAsync(extractor.GameId),
                    () => _settings.RemoveExtractorAsync(extractor.GameId)
                );
                if (extractor.Art is { } art) {
                    _ = ShowArtAsync(card, art);
                }
                return card;
            })
            .ToArray();
        OffersGames = _settings.Sources.OffersGames;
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
