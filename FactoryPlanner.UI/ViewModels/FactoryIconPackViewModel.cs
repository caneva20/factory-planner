using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Avalonia.Threading;
using FactoryPlanner.IconPacks;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.ViewModels;

public sealed record FactoryIconPackOption(string Name, IconPackSource? Source, bool IsPinned = false);

public sealed partial class FactoryIconPackViewModel : ViewModelBase, IDisposable {
    private static readonly FactoryIconPackOption Default = new("Definition icons", null);
    private readonly WorkspaceSession _factory;
    private readonly IconPackLibrary _library;
    private readonly FactoryIconService _icons;
    private readonly Action _manage;
    private bool _refreshing;
    private bool _refreshPending;
    private bool _disposed;
    private string _selectionError = string.Empty;

    public FactoryIconPackViewModel(WorkspaceSession factory, IconPackLibrary library, FactoryIconService icons, Action manage) {
        _factory = factory;
        _library = library;
        _icons = icons;
        _manage = manage;
        _icons.Changed += QueueRefresh;
        Refresh();
    }

    [ObservableProperty]
    public partial IReadOnlyList<FactoryIconPackOption> Options { get; private set; } = [Default];

    [ObservableProperty]
    public partial FactoryIconPackOption? SelectedOption { get; set; }

    [ObservableProperty]
    public partial string Coverage { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Error { get; private set; } = string.Empty;

    partial void OnSelectedOptionChanged(FactoryIconPackOption? value) {
        if (_refreshing || value is null || value.IsPinned) return;
        _selectionError = string.Empty;
        Error = string.Empty;
        try {
            if (value.Source is { } source) _icons.Select(source);
            else _icons.ClearSelection();
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            _selectionError = exception.Message;
            Error = _selectionError;
            QueueRefresh();
        }
    }

    [RelayCommand]
    private void Manage() => _manage();

    private void QueueRefresh() {
        if (_refreshPending || _disposed) return;
        _refreshPending = true;
        // Replacing ItemsSource during ComboBox selection can invalidate its active selection batch.
        Dispatcher.UIThread.Post(() => {
            _refreshPending = false;
            if (!_disposed) Refresh();
        }, DispatcherPriority.Background);
    }

    private void Refresh() {
        _refreshing = true;
        try {
            Error = _selectionError;
            var listing = _library.ListSources();
            var options = new List<FactoryIconPackOption> { Default };
            foreach (var source in listing.Sources) {
                var pack = _library.TryLoad(source);
                if (pack is not null && new IconPackResolver(pack, _factory.Definition).IsCompatible) {
                    options.Add(new FactoryIconPackOption(pack.Document.Name, source));
                }
            }
            var selected = _icons.SelectedPack is null ? null : _library.TryGetSelection(_factory.Workspace.Id);
            var option = options.FirstOrDefault(candidate => candidate.Source == selected);
            if (selected is not null && option is null && _icons.SelectedPack is { } pinned) {
                option = new FactoryIconPackOption($"{pinned.Document.Name} (previous version)", selected, true);
                options.Add(option);
            }
            Options = options;
            SelectedOption = option ?? Default;
            Coverage = SelectedCoverage();
            if (listing.Warnings.Count > 0) Error = string.Join(Environment.NewLine, listing.Warnings);
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            Error = exception.Message;
        } finally {
            _refreshing = false;
        }
    }

    private string SelectedCoverage() {
        if (_icons.SelectedPack is not { } pack) return string.Empty;
        var resolver = new IconPackResolver(pack, _factory.Definition);
        var catalog = _factory.Recipes;
        var matched = catalog.Items.Count(item => resolver.Resolve(IconEntityKind.Item, item.Id) is not null)
            + catalog.Machines.Count(machine => resolver.Resolve(IconEntityKind.Machine, machine.Id) is not null)
            + catalog.Recipes.Count(recipe => resolver.Resolve(IconEntityKind.Recipe, recipe.Id) is not null);
        var total = catalog.Items.Count + catalog.Machines.Count + catalog.Recipes.Count;
        return pack.SkippedIcons.Count > 0 ? $"{matched} / {total} icons · {pack.SkippedIcons.Count} unavailable" : $"{matched} / {total} icons";
    }

    public void Dispose() {
        _disposed = true;
        _icons.Changed -= QueueRefresh;
    }
}
