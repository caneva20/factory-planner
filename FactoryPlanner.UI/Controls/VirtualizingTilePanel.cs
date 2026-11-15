using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

/// <summary>Wraps equally sized items into rows and realizes only the rows near the visible area.</summary>
public sealed class VirtualizingTilePanel : VirtualizingPanel {
    private const int BufferRows = 1;
    private const int InitialRows = 6;

    private readonly SortedDictionary<int, Control> _realized = [];
    private Size _tile;
    private Rect _viewport;
    private int _columns = 1;
    private int _rows;
    private (int First, int Last) _range = (0, -1);

    public VirtualizingTilePanel() {
        EffectiveViewportChanged += OnEffectiveViewportChanged;
    }

    protected override Size MeasureOverride(Size availableSize) {
        var count = Items.Count;
        if (count == 0 || ItemContainerGenerator is null) {
            ClearRealized();
            _rows = 0;
            _range = (0, -1);
            return default;
        }

        if (_tile == default) {
            _tile = RealizeTile(0).DesiredSize;
            if (_tile == default) return default;
        }

        _columns = double.IsInfinity(availableSize.Width)
            ? 1
            : Math.Max(1, (int)(availableSize.Width / _tile.Width));
        _rows = (count + _columns - 1) / _columns;
        _range = VisibleRange(count);
        Virtualize();

        return new Size(_columns * _tile.Width, _rows * _tile.Height);
    }

    protected override Size ArrangeOverride(Size finalSize) {
        foreach (var (index, container) in _realized) {
            container.Arrange(new Rect(index % _columns * _tile.Width, index / _columns * _tile.Height, _tile.Width, _tile.Height));
        }

        return finalSize;
    }

    protected override void OnItemsChanged(IReadOnlyList<object?> items, NotifyCollectionChangedEventArgs e) {
        ClearRealized();
        _tile = default;
        InvalidateMeasure();
    }

    protected override IInputElement? GetControl(NavigationDirection direction, IInputElement? from, bool wrap) {
        if (from is not Control control) return null;

        var index = IndexFromContainer(control);
        if (index < 0) return null;

        var next = direction switch {
            NavigationDirection.Left => index - 1,
            NavigationDirection.Right => index + 1,
            NavigationDirection.Up => index - _columns,
            NavigationDirection.Down => index + _columns,
            _ => -1
        };

        return next >= 0 && next < Items.Count ? ContainerFromIndex(next) : null;
    }

    protected override IEnumerable<Control>? GetRealizedContainers() => _realized.Values;

    protected override Control? ContainerFromIndex(int index) => _realized.GetValueOrDefault(index);

    protected override int IndexFromContainer(Control container) =>
        _realized.FirstOrDefault(pair => ReferenceEquals(pair.Value, container), new(-1, container)).Key;

    protected override Control? ScrollIntoView(int index) {
        if (index < 0 || index >= Items.Count || _tile == default) return null;
        RaiseEvent(new RequestBringIntoViewEventArgs {
            RoutedEvent = RequestBringIntoViewEvent,
            TargetObject = this,
            TargetRect = new Rect(index % _columns * _tile.Width, index / _columns * _tile.Height, _tile.Width, _tile.Height)
        });

        return ContainerFromIndex(index);
    }

    private (int First, int Last) VisibleRange(int count) {
        var top = Math.Max(0, _viewport.Top);
        var bottom = _viewport.Height > 0 ? _viewport.Bottom : _tile.Height * InitialRows;
        var firstRow = Math.Max(0, (int)Math.Min(top / _tile.Height, _rows) - BufferRows);
        var lastRow = Math.Min(_rows - 1, (int)Math.Min(bottom / _tile.Height, _rows) + BufferRows);

        return (firstRow * _columns, Math.Min(count - 1, (lastRow + 1) * _columns - 1));
    }

    private void Virtualize() {
        foreach (var index in _realized.Keys.Where(index => index < _range.First || index > _range.Last).ToList()) {
            Unrealize(index);
        }

        for (var index = _range.First; index <= _range.Last; index++) {
            if (!_realized.ContainsKey(index)) Realize(index);
        }

        foreach (var container in _realized.Values) {
            container.Measure(_tile);
        }
    }

    private Control RealizeTile(int index) {
        var container = _realized.TryGetValue(index, out var existing) ? existing : Realize(index);
        container.Measure(Size.Infinity);

        return container;
    }

    private Control Realize(int index) {
        var generator = ItemContainerGenerator!;
        var item = Items[index];
        Control container;
        if (generator.NeedsContainer(item, index, out var recycleKey)) {
            container = generator.CreateContainer(item, index, recycleKey);
        } else {
            container = (Control)item!;
        }

        AddInternalChild(container);
        _realized[index] = container;
        generator.PrepareItemContainer(container, item, index);
        generator.ItemContainerPrepared(container, item, index);

        return container;
    }

    private void Unrealize(int index) {
        var container = _realized[index];
        _realized.Remove(index);
        ItemContainerGenerator!.ClearItemContainer(container);
        RemoveInternalChild(container);
    }

    private void ClearRealized() {
        foreach (var index in _realized.Keys.ToList()) {
            Unrealize(index);
        }
    }

    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e) {
        _viewport = e.EffectiveViewport;
        if (_tile != default && _rows > 0 && VisibleRange(Items.Count) != _range) InvalidateMeasure();
    }
}
