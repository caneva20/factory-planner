using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using System;

namespace FactoryPlanner.UI.Controls;

internal sealed class ConnectionWaypointHandle : Control {
    public event Action<Point>? Moved;
    public event Action? MoveCompleted;
    public event Action? RemoveRequested;
    private bool _dragging;

    public ConnectionWaypointHandle() {
        Width = Height = 24;
        ZIndex = 10;
        Focusable = true;
        Cursor = new Cursor(StandardCursorType.SizeAll);
        ToolTip.SetTip(this, "Drag control point. Right-click or press Delete to remove.");
    }

    public override void Render(DrawingContext context) {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        context.DrawEllipse(Brushes.White, new Pen(Brushes.DodgerBlue, 2), new Point(Width / 2, Height / 2), Width / 3, Height / 3);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        if (e.GetCurrentPoint(this).Properties.PointerUpdateKind == PointerUpdateKind.RightButtonPressed) {
            e.Handled = true;
            RemoveRequested?.Invoke();
            return;
        }
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        Focus();
        _dragging = true;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        if (!_dragging || Parent is not Canvas canvas) return;
        Moved?.Invoke(e.GetPosition(canvas));
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        if (!_dragging) return;
        _dragging = false;
        e.Pointer.Capture(null);
        MoveCompleted?.Invoke();
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) {
        if (!_dragging) return;
        _dragging = false;
        MoveCompleted?.Invoke();
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.Key != Key.Delete && e.Key != Key.Back) return;
        RemoveRequested?.Invoke();
        e.Handled = true;
    }
}
