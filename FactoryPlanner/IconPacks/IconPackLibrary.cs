using FactoryPlanner.Definitions;

namespace FactoryPlanner.IconPacks;

public sealed class IconPackLibrary(
    FileIconPackStore store,
    Func<IReadOnlyList<IconPackSource>> availablePacks
) {
    public event Action? Changed;

    public IconPackSourceListing ListSources() => new(availablePacks(), []);

    internal void SourcesChanged(IEnumerable<string> removedLocations) {
        foreach (var location in removedLocations) store.ClearSelections(location);
        Changed?.Invoke();
    }

    public IconPackBundle? TryLoad(IconPackSource source) {
        var pack = store.TryLoad(source.SnapshotId);
        return pack?.Location == source.Location ? pack : null;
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

    public IconPackBundle? TryLoadSelected(Guid factoryId, DefinitionSource definition) {
        var selection = store.TryGetSelection(factoryId);
        return selection is not null && ListSources().Sources.Any(pack => pack.Location == selection.Location)
            ? store.TryLoadSelected(factoryId, definition) : null;
    }

    public IconPackSource? TryGetSelection(Guid factoryId) => store.TryGetSelection(factoryId);

}
