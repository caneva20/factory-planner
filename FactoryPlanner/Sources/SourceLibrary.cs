using System.Text;
using System.Text.Json;
using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;

namespace FactoryPlanner.Sources;

public sealed class SourceLibrary {
    private readonly IContentReader _reader;
    private readonly FileSourceStore _store;
    private readonly FileIconPackStore _packs;
    private readonly IconPackClient _client;
    private readonly SemaphoreSlim _mutation = new(1, 1);
    private IReadOnlyList<SourceRegistration> _sources;

    public SourceLibrary(
        IContentReader reader, FileSourceStore store, FileIconPackStore packs, IReadOnlyList<string> defaults
    ) {
        _reader = reader;
        _store = store;
        _packs = packs;
        _client = new IconPackClient(reader);
        try {
            _sources = store.Load(defaults);
        } catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException or JsonException
        ) {
            _sources = [];
            LoadError = $"Could not read the source registry: {exception.Message}";
        }
        IconPacks = new IconPackLibrary(packs, AvailablePacks);
    }

    public IconPackLibrary IconPacks { get; }
    public string? LoadError { get; }
    public IReadOnlyList<SourceRegistration> ListSources() => _sources;
    public IReadOnlyList<string> Locations => _sources.Select(source => source.Location).ToArray();

    public Task AddAsync(string location, CancellationToken cancellationToken = default) =>
        ImportAsync(location, false, cancellationToken);

    public Task RefreshAsync(string location, CancellationToken cancellationToken = default) =>
        ImportAsync(location, true, cancellationToken);

    public async Task RemoveAsync(string location, CancellationToken cancellationToken = default) {
        RequireReadableRegistry();
        var canonical = IconPackLocations.Manifest(location).AbsoluteUri;
        await _mutation.WaitAsync(cancellationToken);
        try {
            Publish(_sources.Where(source => source.Location != canonical).ToArray());
        } finally {
            _mutation.Release();
        }
    }

    public async Task<RepositoryIndex> LoadIndexAsync(string location, CancellationToken cancellationToken) {
        var canonical = IconPackLocations.Manifest(location).AbsoluteUri;
        var source = _sources.SingleOrDefault(source => source.Location == canonical)
            ?? throw new InvalidDataException("The source is not registered.");
        if (source.Index is null) {
            await RefreshAsync(canonical, cancellationToken);
            source = _sources.Single(source => source.Location == canonical);
        }
        return new RepositoryIndex(new Uri(canonical), source.Index
            ?? throw new InvalidDataException("The source index is unavailable."));
    }

    private async Task ImportAsync(string location, bool refresh, CancellationToken cancellationToken) {
        RequireReadableRegistry();
        var uri = IconPackLocations.Manifest(location);
        await _mutation.WaitAsync(cancellationToken);
        try {
            var existing = _sources.Any(source => source.Location == uri.AbsoluteUri);
            if (refresh != existing) {
                throw new InvalidOperationException(existing ? "That source is already registered." : "The source is not registered.");
            }
            var bytes = await _reader.ReadAsync(uri, 8 * 1024 * 1024, cancellationToken);
            RepositoryIndexDocument index;
            try {
                index = RepositoryIndexParser.Parse(Encoding.UTF8.GetString(bytes));
            } catch (JsonException exception) {
                throw new InvalidDataException("The source index is invalid.", exception);
            }
            var references = index.IconPacks.Select(pack => IconPackLocations.Icon(uri, pack.Url)).ToArray();
            DefinitionRules.RequireUnique(references.Select(reference => reference.AbsoluteUri), "icon pack location");
            var packs = new List<IconPackSource>();
            foreach (var reference in references) {
                var bundle = await _client.LoadAsync(reference.AbsoluteUri, cancellationToken);
                packs.Add(new IconPackSource { Location = bundle.Location, SnapshotId = _packs.Store(bundle) });
            }
            cancellationToken.ThrowIfCancellationRequested();
            var registration = new SourceRegistration { Location = uri.AbsoluteUri, Index = index, IconPacks = packs };
            IReadOnlyList<SourceRegistration> updated = refresh
                ? _sources.Select(source => source.Location == uri.AbsoluteUri ? registration : source).ToArray()
                : [.. _sources, registration];
            var replacements = packs.ToDictionary(pack => pack.Location, StringComparer.Ordinal);
            Publish(updated.Select(source => source with {
                IconPacks = source.IconPacks.Select(pack => replacements.GetValueOrDefault(pack.Location, pack)).ToArray()
            }).ToArray());
        } finally {
            _mutation.Release();
        }
    }

    private IReadOnlyList<IconPackSource> AvailablePacks() => _sources
        .SelectMany(source => source.IconPacks)
        .DistinctBy(pack => pack.Location)
        .ToArray();

    private void RequireReadableRegistry() {
        if (LoadError is { } error) throw new InvalidDataException(error);
    }

    private void Publish(IReadOnlyList<SourceRegistration> sources) {
        var previous = AvailablePacks();
        _store.Save(sources);
        _sources = sources;
        var retained = AvailablePacks().Select(pack => pack.Location).ToHashSet(StringComparer.Ordinal);
        IconPacks.SourcesChanged(previous.Where(pack => !retained.Contains(pack.Location)).Select(pack => pack.Location));
    }
}
