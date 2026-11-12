using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Documents;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.UI.Views;
using System;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor {
    internal Popup PortDiagnosticPopup { get; } = new() {
        ShouldUseOverlayLayer = true,
        IsLightDismissEnabled = false,
        TakesFocusFromNativeControl = false,
        IsHitTestVisible = false,
        Placement = PlacementMode.Top
    };
    private readonly DispatcherTimer _portDiagnosticDwell = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private TopLevel? _portDiagnosticRoot;
    private NodePortView? _diagnosticPort;

    private void InitializePortDiagnostics() {
        LogicalChildren.Add(PortDiagnosticPopup);
        _portDiagnosticDwell.Tick += (_, _) => {
            _portDiagnosticDwell.Stop();
            if (PortDiagnosticGestureActive) DismissPortDiagnostics();
            else OpenPortDiagnostics();
        };
        NodeViewport.ViewportChanged += (_, _) => DismissPortDiagnostics();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
        base.OnAttachedToVisualTree(e);
        if (_disposed) return;
        _portDiagnosticRoot = TopLevel.GetTopLevel(this);
        if (_portDiagnosticRoot is not { } root) return;
        root.AddHandler(PointerMovedEvent, ObserveDiagnosticPointer, RoutingStrategies.Tunnel, true);
        root.AddHandler(PointerPressedEvent, DismissDiagnosticOnPress, RoutingStrategies.Tunnel, true);
        root.AddHandler(KeyDownEvent, DismissDiagnosticOnKey, RoutingStrategies.Tunnel, true);
        root.AddHandler(GotFocusEvent, ObserveDiagnosticFocus, RoutingStrategies.Bubble, true);
        root.AddHandler(LostFocusEvent, DismissDiagnosticOnFocusLost, RoutingStrategies.Bubble, true);
        root.PointerExited += DismissDiagnosticOnExit;
        if (root is Window window) window.Deactivated += DismissDiagnosticOnDeactivation;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
        DetachPortDiagnostics();
        base.OnDetachedFromVisualTree(e);
    }

    private void DetachPortDiagnostics() {
        DismissPortDiagnostics();
        if (_portDiagnosticRoot is not { } root) return;
        root.RemoveHandler(PointerMovedEvent, ObserveDiagnosticPointer);
        root.RemoveHandler(PointerPressedEvent, DismissDiagnosticOnPress);
        root.RemoveHandler(KeyDownEvent, DismissDiagnosticOnKey);
        root.RemoveHandler(GotFocusEvent, ObserveDiagnosticFocus);
        root.RemoveHandler(LostFocusEvent, DismissDiagnosticOnFocusLost);
        root.PointerExited -= DismissDiagnosticOnExit;
        if (root is Window window) window.Deactivated -= DismissDiagnosticOnDeactivation;
        _portDiagnosticRoot = null;
    }

    private bool PortDiagnosticGestureActive =>
        _isDrawingConnection || _isNodeMoveInProgress || _isSelecting || NodeViewport.IsPanning;

    private void ObserveDiagnosticPointer(object? sender, PointerEventArgs e) {
        var buttons = e.GetCurrentPoint(this).Properties;
        if (PortDiagnosticGestureActive || buttons.IsLeftButtonPressed || buttons.IsMiddleButtonPressed || buttons.IsRightButtonPressed) {
            DismissPortDiagnostics();
            return;
        }
        var position = e.GetPosition(this);
        if (!new Rect(Bounds.Size).Contains(position)) {
            DismissPortDiagnostics();
            return;
        }
        NodePortView? candidate = null;
        foreach (var node in _nodeViews.Values) {
            var bounds = node.Bounds.Inflate(10 / NodeViewport.Zoom);
            if (!bounds.Contains(e.GetPosition(NodeCanvas))) continue;
            foreach (var port in node.PortViews) {
                if (port.Diagnostics.Count == 0 || !port.IsEffectivelyVisible) continue;
                var anchor = port.DiagnosticAnchor;
                if (anchor.TranslatePoint(new Rect(anchor.Bounds.Size).Center, this) is not { } center) continue;
                if (Math.Abs(position.X - center.X) <= 10 && Math.Abs(position.Y - center.Y) <= 10) {
                    candidate = port;
                    break;
                }
            }
            if (candidate != null) break;
        }
        if (ReferenceEquals(candidate, _diagnosticPort)) return;
        DismissPortDiagnostics();
        if (candidate == null) return;
        SetDiagnosticPort(candidate);
        _portDiagnosticDwell.Start();
    }

    private void ObserveDiagnosticFocus(object? sender, FocusChangedEventArgs e) {
        if (e.NavigationMethod == NavigationMethod.Pointer || PortDiagnosticGestureActive) return;
        if (e.Source is not NodePortView port || !this.IsVisualAncestorOf(port) || port.Diagnostics.Count == 0) return;
        DismissPortDiagnostics();
        SetDiagnosticPort(port);
        OpenPortDiagnostics();
    }

    private void SetDiagnosticPort(NodePortView port) {
        _diagnosticPort = port;
        port.DiagnosticsChanged += DismissPortDiagnostics;
        port.DetachedFromVisualTree += DismissDiagnosticOnPortDetached;
        ToolTip.SetIsOpen(port, false);
        ToolTip.SetServiceEnabled(port, false);
    }

    private void OpenPortDiagnostics() {
        if (_diagnosticPort is not { } port) return;
        var messages = new StackPanel { Spacing = 8, MaxWidth = 280, IsHitTestVisible = false };
        messages.Children.Add(new TextBlock { Text = "Port diagnostics", FontWeight = Avalonia.Media.FontWeight.SemiBold });
        foreach (var diagnostic in port.Diagnostics) messages.Children.Add(CalculationIssueBadge.CreateMessage(diagnostic));
        var surface = new Border {
            Child = messages, Padding = new Thickness(8), BorderThickness = new Thickness(1), IsHitTestVisible = false
        };
        surface.Bind(Border.BackgroundProperty, new DynamicResourceExtension("AppSurfaceBrush"));
        surface.Bind(Border.BorderBrushProperty, new DynamicResourceExtension("AppBorderBrush"));
        surface.Bind(TextElement.ForegroundProperty, new DynamicResourceExtension("AppStrongForegroundBrush"));
        PortDiagnosticPopup.PlacementTarget = port.DiagnosticAnchor;
        PortDiagnosticPopup.Child = surface;
        PortDiagnosticPopup.IsOpen = true;
    }

    private void DismissPortDiagnostics() {
        _portDiagnosticDwell.Stop();
        if (_diagnosticPort is not { } port) return;
        _diagnosticPort = null;
        port.DiagnosticsChanged -= DismissPortDiagnostics;
        port.DetachedFromVisualTree -= DismissDiagnosticOnPortDetached;
        PortDiagnosticPopup.IsOpen = false;
        PortDiagnosticPopup.Child = null;
        PortDiagnosticPopup.PlacementTarget = null;
        ToolTip.SetServiceEnabled(port, true);
    }

    private void DismissDiagnosticOnPress(object? sender, PointerPressedEventArgs e) => DismissPortDiagnostics();
    private void DismissDiagnosticOnKey(object? sender, KeyEventArgs e) {
        if (e.Key == Key.Escape) DismissPortDiagnostics();
    }
    private void DismissDiagnosticOnFocusLost(object? sender, RoutedEventArgs e) => DismissPortDiagnostics();
    private void DismissDiagnosticOnExit(object? sender, PointerEventArgs e) => DismissPortDiagnostics();
    private void DismissDiagnosticOnDeactivation(object? sender, EventArgs e) => DismissPortDiagnostics();
    private void DismissDiagnosticOnPortDetached(object? sender, VisualTreeAttachmentEventArgs e) => DismissPortDiagnostics();
}
