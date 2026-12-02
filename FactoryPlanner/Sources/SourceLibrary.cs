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
    private readonly IReadOnlySet<string> _defaults;

    public SourceLibrary(
        IContentReader reader, FileSourceStore store, FileIconPackStore packs, IReadOnlyList<string> defaults
    ) {
        _reader = reader;
        _store = store;
        _packs = packs;
        _client = new IconPackClient(reader);
        _defaults = defaults.Select(location => IconPackLocations.Manifest(location).AbsoluteUri).ToHashSet(StringComparer.Ordinal);
        try {
            _sources = WithDefaults(store.Load(defaults));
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
    public IReadOnlyDictionary<string, string> DiscoveryErrors { get; private set; } = new Dictionary<string, string>();
    public IReadOnlyList<SourceRegistration> ListSources() => _sources;
    public bool IsRegistered(string location) =>
        _sources.Any(source => source.Location == IconPackLocations.Manifest(location).AbsoluteUri);
    public IReadOnlyList<string> Locations => _sources.Select(source => source.Location).ToArray();

    /// <summary>Whether the location is a default source, which is always registered and cannot be removed.</summary>
    public bool IsDefault(string location) => _defaults.Contains(IconPackLocations.Manifest(location).AbsoluteUri);

    /// <summary>Raised after registrations change, on the thread that changed them.</summary>
    public event Action? Changed;

    /// <summary>Whether an extractor export with this source id has been discovered.</summary>
    public bool HasDiscoveredSource(string sourceId) =>
        _sources.Any(source => source.Discovered && source.Index?.Id == sourceId);

    /// <summary>The extractor version a discovered export declares, or null when it declares none.</summary>
    public string? DiscoveredExtractorVersion(string sourceId) =>
        _sources.FirstOrDefault(source => source.Discovered && source.Index?.Id == sourceId)?.Index?.Extractor?.Version;

    /// <summary>Whether any registered source's cached index lists a game definition.</summary>
    public bool OffersGames => _sources.Any(source => source.Index?.Games.Count > 0);

    /// <summary>The extractor catalog of a registered source's index, or none if it is not loaded.</summary>
    public IReadOnlyList<IndexExtractorDocument> Extractors(string location) {
        var canonical = IconPackLocations.Manifest(location).AbsoluteUri;
        return _sources.SingleOrDefault(source => source.Location == canonical)?.Index?.Extractors ?? [];
    }

    /// <summary>
    /// Extractors offered by registered sources. The default source comes first; when several sources offer the
    /// same game, the first one wins.
    /// </summary>
    public IReadOnlyList<CatalogExtractor> ExtractorCatalog() => _sources
        .Where(source => !source.Discovered && source.Index is not null
            && (source.ExtractorsApproved || _defaults.Contains(source.Location)))
        .OrderByDescending(source => _defaults.Contains(source.Location))
        .SelectMany(source => source.Index!.Extractors.Select(
            extractor => new CatalogExtractor(extractor, source, _defaults.Contains(source.Location))))
        .DistinctBy(entry => entry.Extractor.GameId)
        .ToArray();

    /// <summary>
    /// Registers a source. A source that offers extractors can install files into game folders, so it is added only
    /// when <paramref name="confirmExtractors"/> approves it. Returns false when the user declined.
    /// </summary>
    public async Task<bool> AddAsync(
        string location,
        Func<RepositoryIndexDocument, Task<bool>> confirmExtractors,
        CancellationToken cancellationToken = default
    ) => await ImportAsync(location, false, confirmExtractors, cancellationToken);

    public async Task RefreshAsync(string location, CancellationToken cancellationToken = default) =>
        await ImportAsync(location, true, null, cancellationToken);

    public async Task RemoveAsync(string location, CancellationToken cancellationToken = default) {
        RequireReadableRegistry();
        var canonical = IconPackLocations.Manifest(location).AbsoluteUri;
        await _mutation.WaitAsync(cancellationToken);
        try {
            if (_sources.Any(source => source.Location == canonical && source.Discovered)) {
                throw new InvalidOperationException("Discovered sources cannot be removed.");
            }
            if (_defaults.Contains(canonical)) {
                throw new InvalidOperationException("The default source cannot be removed.");
            }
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

    private async Task<bool> ImportAsync(
        string location,
        bool refresh,
        Func<RepositoryIndexDocument, Task<bool>>? confirmExtractors,
        CancellationToken cancellationToken
    ) {
        RequireReadableRegistry();
        var uri = IconPackLocations.Manifest(location);
        await _mutation.WaitAsync(cancellationToken);
        try {
            var existing = _sources.Any(source => source.Location == uri.AbsoluteUri);
            if (refresh != existing) {
                throw new InvalidOperationException(existing ? "That source is already registered." : "The source is not registered.");
            }
            var loaded = await LoadRegistrationAsync(uri, cancellationToken);
            if (!refresh && loaded.Index!.Extractors.Count > 0 && !await confirmExtractors!(loaded.Index)) return false;
            var registration = existing
                ? Stamp(loaded, _sources.Single(source => source.Location == uri.AbsoluteUri))
                : loaded with { ExtractorsApproved = loaded.Index!.Extractors.Count > 0 };
            IReadOnlyList<SourceRegistration> updated = refresh
                ? _sources.Select(source => source.Location == uri.AbsoluteUri ? registration : source).ToArray()
                : [.. _sources, registration];
            Publish(WithReplacedPacks(updated, registration.IconPacks));
            return true;
        } finally {
            _mutation.Release();
        }
    }

    public async Task DiscoverAsync(IReadOnlyList<string> folders, CancellationToken cancellationToken = default) {
        RequireReadableRegistry();
        var found = FindIndexes(folders);
        await _mutation.WaitAsync(cancellationToken);
        try {
            var sources = _sources.ToList();
            var errors = new Dictionary<string, string>(StringComparer.Ordinal);
            var packs = new List<IconPackSource>();
            foreach (var uri in found) {
                var location = uri.AbsoluteUri;
                var position = sources.FindIndex(source => source.Location == location);
                if (position >= 0 && !sources[position].Discovered) continue;
                try {
                    var loaded = await LoadRegistrationAsync(uri, cancellationToken);
                    packs.AddRange(loaded.IconPacks);
                    var registration = loaded with { Discovered = true, LoadedAt = DateTimeOffset.UtcNow };
                    if (position >= 0) sources[position] = registration;
                    else sources.Add(registration);
                } catch (Exception exception) when (
                    exception is IOException or UnauthorizedAccessException or InvalidDataException or JsonException
                ) {
                    errors[location] = exception.Message;
                    if (position < 0) sources.Add(new SourceRegistration { Location = location, Discovered = true });
                }
            }
            var present = found.Select(uri => uri.AbsoluteUri).ToHashSet(StringComparer.Ordinal);
            sources.RemoveAll(source => source.Discovered && !present.Contains(source.Location));
            Publish(WithReplacedPacks(sources, packs));
            DiscoveryErrors = errors;
        } finally {
            _mutation.Release();
        }
    }

    private static Uri[] FindIndexes(IReadOnlyList<string> folders) => folders
        .Where(Directory.Exists)
        .SelectMany(Directory.EnumerateDirectories)
        .Select(directory => Path.Combine(directory, "index.json"))
        .Where(File.Exists)
        .Select(IconPackLocations.Manifest)
        .DistinctBy(uri => uri.AbsoluteUri)
        .ToArray();

    private async Task<SourceRegistration> LoadRegistrationAsync(Uri uri, CancellationToken cancellationToken) {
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
        return new SourceRegistration { Location = uri.AbsoluteUri, Index = index, IconPacks = packs };
    }

    // A refresh keeps what the user confirmed: a source that starts offering extractors later stays unapproved.
    private static SourceRegistration Stamp(SourceRegistration loaded, SourceRegistration previous) {
        var refreshed = loaded with { ExtractorsApproved = previous.ExtractorsApproved };
        return previous.Discovered ? refreshed with { Discovered = true, LoadedAt = DateTimeOffset.UtcNow } : refreshed;
    }

    private static IReadOnlyList<SourceRegistration> WithReplacedPacks(
        IReadOnlyList<SourceRegistration> sources, IReadOnlyList<IconPackSource> packs
    ) {
        var replacements = new Dictionary<string, IconPackSource>(StringComparer.Ordinal);
        foreach (var pack in packs) replacements[pack.Location] = pack;
        return sources.Select(source => source with {
            IconPacks = source.IconPacks.Select(pack => replacements.GetValueOrDefault(pack.Location, pack)).ToArray()
        }).ToArray();
    }

    private IReadOnlyList<IconPackSource> AvailablePacks() => _sources
        .SelectMany(source => source.IconPacks)
        .DistinctBy(pack => pack.Location)
        .ToArray();

    private void RequireReadableRegistry() {
        if (LoadError is { } error) throw new InvalidDataException(error);
    }

    // Restores a default source removed from the registry, such as by an earlier version that allowed it.
    private IReadOnlyList<SourceRegistration> WithDefaults(IReadOnlyList<SourceRegistration> sources) => [
        .. sources,
        .. _defaults
            .Where(location => sources.All(source => source.Location != location))
            .Select(location => new SourceRegistration { Location = location })
    ];

    private void Publish(IReadOnlyList<SourceRegistration> sources) {
        var previous = AvailablePacks();
        _store.Save(sources);
        _sources = sources;
        var retained = AvailablePacks().Select(pack => pack.Location).ToHashSet(StringComparer.Ordinal);
        IconPacks.SourcesChanged(previous.Where(pack => !retained.Contains(pack.Location)).Select(pack => pack.Location));
        Changed?.Invoke();
    }
}
