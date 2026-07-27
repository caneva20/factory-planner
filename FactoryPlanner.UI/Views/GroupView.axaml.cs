using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using FactoryPlanner.Models;
using System;

namespace FactoryPlanner.UI.Views;

public partial class GroupView : UserControl {
    private bool _isDragging;
    private Point _dragStartPoint;
    private Point _dragStartPosition;
    private Visual? _parentCanvas;

    public required NodeGroup Group { get; init; }
    public Action? OnActivated { get; init; }
    public Action<GroupView, Point>? OnDragged { get; init; }
    public Point DragStartPosition => _dragStartPosition;

    public bool IsSelected
    {
        set => SetVisualState("selected", value);
    }

    public bool IsTargeted
    {
        set => SetVisualState("targeted", value);
    }

    public GroupView() {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
        base.OnAttachedToVisualTree(e);
        _parentCanvas = this.FindAncestorOfType<Canvas>() ?? throw new NullReferenceException("Parent canvas not found");
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
        _parentCanvas = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        var pointerPoint = e.GetCurrentPoint(this);

        if (pointerPoint.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed) {
            return;
        }

        OnActivated?.Invoke();
        e.Pointer.Capture(this);
        _isDragging = true;
        _dragStartPoint = e.GetPosition(_parentCanvas);
        _dragStartPosition = new Point(Canvas.GetLeft(this), Canvas.GetTop(this));
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        if (!_isDragging) {
            return;
        }

        e.Pointer.Capture(null);
        _isDragging = false;
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        if (!_isDragging) {
            return;
        }

        OnDragged?.Invoke(this, _dragStartPosition + (e.GetPosition(_parentCanvas) - _dragStartPoint));
        e.Handled = true;
    }

    private void SetVisualState(string name, bool value) {
        if (value) {
            GroupBorder.Classes.Add(name);
        } else {
            GroupBorder.Classes.Remove(name);
        }
    }
}
