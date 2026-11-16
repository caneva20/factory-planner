using FactoryPlanner.Definitions;
using FactoryPlanner.Sessions;

namespace FactoryPlanner.IconPacks;

public sealed class FactoryIconService : IDisposable {
    private readonly WorkspaceSession _factory;
    private readonly IconPackLibrary _library;
    private readonly Dictionary<(IconEntityKind Kind, string Id), string?> _locations = [];
    private IconPackResolver? _resolver;

    public IconPackBundle? SelectedPack { get; private set; }
    public event Action? Changed;

    public FactoryIconService(WorkspaceSession factory, IconPackLibrary library) {
        _factory = factory;
        _library = library;
        Reload();
        _library.Changed += Reload;
        _factory.DefinitionChanged += Reload;
    }

    public void Select(IconPackSource source) => _library.Select(_factory.Workspace.Id, _factory.Definition, source);

    public void ClearSelection() => _library.ClearSelection(_factory.Workspace.Id);

    public DefinitionIcon? Resolve(IconEntityKind kind, string entityId) {
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        if (!_locations.TryGetValue((kind, entityId), out var location)) return null;
        var replacement = _resolver?.Resolve(kind, entityId);
        return replacement ?? (location is null ? null : _factory.LoadIcon(location));
    }

    public void Dispose() {
        _library.Changed -= Reload;
        _factory.DefinitionChanged -= Reload;
    }

    private void Reload() {
        SelectedPack = _library.TryLoadSelected(_factory.Workspace.Id, _factory.Definition);
        _resolver = SelectedPack is null ? null : new IconPackResolver(SelectedPack, _factory.Definition);
        _locations.Clear();
        foreach (var item in _factory.Recipes.Items) _locations.Add((IconEntityKind.Item, item.Id), item.Icon);
        foreach (var machine in _factory.Recipes.Machines) _locations.Add((IconEntityKind.Machine, machine.Id), machine.Icon);
        foreach (var recipe in _factory.Recipes.Recipes) _locations.Add((IconEntityKind.Recipe, recipe.Id), recipe.Icon);
        Changed?.Invoke();
    }
}
