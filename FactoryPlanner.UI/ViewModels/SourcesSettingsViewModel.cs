using FactoryPlanner.Definitions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.Sources;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public sealed partial class SourceRowViewModel : ViewModelBase {
    private readonly SourcesSettingsViewModel _owner;
    public string Location { get; }
    public string Name { get; }
    public string Summary { get; }
    public bool CanRemove { get; }
    public string LoadedAt { get; }
    public string DiscoveryError { get; }

    public SourceRowViewModel(SourceRegistration source, SourcesSettingsViewModel owner) {
        _owner = owner;
        Location = source.Location;
        CanRemove = !source.Discovered && !owner.Library.IsDefault(source.Location);
        LoadedAt = source.LoadedAt is { } loadedAt ? $"Loaded {loadedAt.ToLocalTime():g}" : string.Empty;
        DiscoveryError = owner.Library.DiscoveryErrors.GetValueOrDefault(source.Location, string.Empty);
        Name = source.Index?.Name ?? source.Location;
        var definitions = source.Index?.Games.Sum(game => game.Versions.Sum(version => version.Variants.Count)) ?? 0;
        var packs = source.IconPacks.Select(owner.Library.IconPacks.TryLoad).ToArray();
        var unavailable = packs.Sum(pack => pack?.SkippedIcons.Count ?? 0);
        var missing = packs.Count(pack => pack is null);
        Summary = source.Index is null ? (source.Discovered ? "Not loaded" : "Not refreshed")
            : $"{definitions} {(definitions == 1 ? "definition" : "definitions")} · "
                + $"{source.IconPacks.Count} {(source.IconPacks.Count == 1 ? "icon pack" : "icon packs")}"
                + (missing > 0 ? $" · {missing} packs unavailable" : string.Empty)
                + (unavailable > 0 ? $" · {unavailable} icons unavailable" : string.Empty);
    }

    [RelayCommand]
    private Task Refresh() => _owner.RefreshSource(Location);

    [RelayCommand]
    private Task Remove() => _owner.RemoveSource(Location);
}

public sealed partial class SourcesSettingsViewModel(SourceLibrary library, Func<CancellationToken, Task<string?>> reload) : ViewModelBase, IDisposable {
    private readonly CancellationTokenSource _lifetime = new();
    internal SourceLibrary Library => library;

    /// <summary>Asks the user to approve a source that offers extractors. Declines until a view supplies the prompt.</summary>
    public Func<RepositoryIndexDocument, Task<bool>> ConfirmExtractors { get; set; } = _ => Task.FromResult(false);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoSources))]
    public partial IReadOnlyList<SourceRowViewModel> Sources { get; private set; } = [];

    public bool HasNoSources => Sources.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoDiscoveredSources))]
    public partial IReadOnlyList<SourceRowViewModel> DiscoveredSources { get; private set; } = [];

    public bool HasNoDiscoveredSources => DiscoveredSources.Count == 0;

    [ObservableProperty]
    public partial string NewLocation { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Error { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    public void Load() {
        var rows = library.ListSources().ToLookup(source => source.Discovered, source => new SourceRowViewModel(source, this));
        Sources = rows[false].ToArray();
        DiscoveredSources = rows[true].ToArray();
        if (library.LoadError is { } error) Error = error;
    }

    [RelayCommand]
    private Task Add() => Run(async () => {
        if (await library.AddAsync(NewLocation.Trim(), ConfirmExtractors, _lifetime.Token)) {
            NewLocation = string.Empty;
        }
    });

    [RelayCommand]
    private Task Reload() => Run(async () => {
        if (await reload(_lifetime.Token) is { } refreshError) Error = refreshError;
    });

    internal Task RefreshSource(string location) => Run(() => library.RefreshAsync(location, _lifetime.Token));
    internal Task RemoveSource(string location) => Run(() => library.RemoveAsync(location, _lifetime.Token));

    private async Task Run(Func<Task> operation) {
        if (IsBusy) return;
        IsBusy = true;
        Error = string.Empty;
        try {
            await operation();
            if (!_lifetime.IsCancellationRequested) Load();
        } catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) {
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            Error = exception.Message;
        } finally {
            IsBusy = false;
        }
    }

    public void Dispose() {
        _lifetime.Cancel();
        _lifetime.Dispose();
    }
}
