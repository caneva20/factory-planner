using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.IconPacks;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public sealed partial class IconPackSourceRowViewModel : ViewModelBase {
    private readonly IconPackSettingsViewModel _owner;
    public IconPackSource Source { get; }
    public string Name { get; }
    public string Location => Source.Location;
    public string Status { get; }

    public IconPackSourceRowViewModel(IconPackSource source, IconPackBundle? pack, IconPackSettingsViewModel owner) {
        Source = source;
        _owner = owner;
        Name = pack?.Document.Name ?? "Unavailable pack";
        Status = pack is null ? "Cached pack unavailable"
            : pack.SkippedIcons.Count > 0 ? $"{pack.Icons.Count} icons · {pack.SkippedIcons.Count} unavailable"
            : $"{pack.Icons.Count} icons";
    }

    [RelayCommand]
    private Task Refresh() => _owner.RefreshSource(Source);

    [RelayCommand]
    private void Remove() => _owner.RemoveSource(Source);
}

public sealed partial class IconPackSettingsViewModel(IconPackLibrary library) : ViewModelBase, IDisposable {
    private readonly CancellationTokenSource _lifetime = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoSources))]
    public partial IReadOnlyList<IconPackSourceRowViewModel> Sources { get; private set; } = [];

    public bool HasNoSources => Sources.Count == 0;

    [ObservableProperty]
    public partial string NewLocation { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Error { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    public void Load() {
        try {
            var listing = library.ListSources();
            Sources = listing.Sources.Select(source => new IconPackSourceRowViewModel(source, library.TryLoad(source), this)).ToArray();
            if (listing.Warnings.Count > 0) Error = string.Join(Environment.NewLine, listing.Warnings);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            Error = exception.Message;
        }
    }

    [RelayCommand]
    private async Task Add() {
        if (IsBusy) return;
        var location = NewLocation.Trim();
        await Run(async () => {
            await library.AddAsync(location, _lifetime.Token);
            NewLocation = string.Empty;
        });
    }

    internal Task RefreshSource(IconPackSource source) =>
        Run(async () => { await library.RefreshAsync(source.Location, _lifetime.Token); });

    internal void RemoveSource(IconPackSource source) {
        if (IsBusy) return;
        Error = string.Empty;
        try {
            library.Remove(source.Location);
            Load();
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            Error = exception.Message;
        }
    }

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
