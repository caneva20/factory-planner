using FactoryPlanner.Definitions;

namespace FactoryPlanner.IconPacks;

public sealed class IconPackLibrary(IconPackClient client, FileIconPackStore store) {
    public event Action? Changed;

    public IconPackSourceListing ListSources() => store.ListSources();

    public IconPackBundle? TryLoad(IconPackSource source) {
        var pack = store.TryLoad(source.SnapshotId);
        return pack?.Location == source.Location ? pack : null;
    }

    public Task<IconPackSource> AddAsync(string location, CancellationToken cancellationToken = default) {
        var canonical = IconPackLocations.Manifest(location).AbsoluteUri;
        if (ListSources().Sources.Any(source => source.Location == canonical)) {
            throw new InvalidOperationException("That icon pack source is already registered.");
        }
        return ImportAsync(canonical, cancellationToken);
    }

    public Task<IconPackSource> RefreshAsync(string location, CancellationToken cancellationToken = default) {
        var canonical = IconPackLocations.Manifest(location).AbsoluteUri;
        if (!ListSources().Sources.Any(source => source.Location == canonical)) {
            throw new InvalidOperationException("The icon pack source is not registered.");
        }
        return ImportAsync(canonical, cancellationToken);
    }

    public void Remove(string location) {
        store.RemoveSource(location);
        Changed?.Invoke();
    }

    public void Select(Guid factoryId, DefinitionSource definition, IconPackSource source) {
        var registered = ListSources().Sources.SingleOrDefault(entry => entry.Location == source.Location);
        if (registered != source) throw new InvalidOperationException("The icon pack source has changed or was removed.");
        store.Select(factoryId, definition, source.SnapshotId);
        Changed?.Invoke();
    }

    public void ClearSelection(Guid factoryId) {
        store.ClearSelection(factoryId);
        Changed?.Invoke();
    }

    public IconPackBundle? TryLoadSelected(Guid factoryId, DefinitionSource definition) =>
        store.TryLoadSelected(factoryId, definition);

    public IconPackSource? TryGetSelection(Guid factoryId) => store.TryGetSelection(factoryId);

    private async Task<IconPackSource> ImportAsync(string location, CancellationToken cancellationToken) {
        var pack = await client.LoadAsync(location, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var id = store.Store(pack);
        var source = store.RegisterSource(id);
        Changed?.Invoke();
        return source;
    }
}
