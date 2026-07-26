using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using System;
using System.Collections.Generic;

namespace FactoryPlanner.UI.Views;

public partial class NodeView : UserControl {
    private bool _isDragging;
    private Point _dragStartPoint;
    private Point _dragStartPosition;
    private bool _portPositionUpdatePending;

    private Visual? _parentCanvas;

    private readonly Dictionary<IPort, Visual> _portElements = [];

    public static readonly StyledProperty<Node> NodeProperty = AvaloniaProperty.Register<NodeView, Node>(nameof(Node));

    public Node Node
    {
        get => GetValue(NodeProperty);
        set
        {
            SetValue(NodeProperty, value);
            DrawPorts(InputConnectionsGrid, Node.InputPorts);
            DrawPorts(OutputConnectionsGrid, Node.OutputPorts);
        }
    }

    public static readonly StyledProperty<Action<NodeView, Point>?> OnDraggedProperty =
        AvaloniaProperty.Register<NodeView, Action<NodeView, Point>?>(nameof(OnDragged));

    public Action<NodeView, Point>? OnDragged
    {
        get => GetValue(OnDraggedProperty);
        set => SetValue(OnDraggedProperty, value);
    }

    public static readonly StyledProperty<Action<IPort, Point>> OnPortPositionUpdatedProperty =
        AvaloniaProperty.Register<NodeView, Action<IPort, Point>>(nameof(OnPortPositionUpdated));

    public Action<IPort, Point> OnPortPositionUpdated
    {
        get => GetValue(OnPortPositionUpdatedProperty);
        set => SetValue(OnPortPositionUpdatedProperty, value);
    }

    public static readonly StyledProperty<Action<IPort>> OnPortPressedProperty =
        AvaloniaProperty.Register<NodeView, Action<IPort>>(nameof(OnPortPressed));

    public Action<IPort> OnPortPressed
    {
        get => GetValue(OnPortPressedProperty);
        set => SetValue(OnPortPressedProperty, value);
    }

    public static readonly StyledProperty<Action<IPort>> OnPortHoveredProperty =
        AvaloniaProperty.Register<NodeView, Action<IPort>>(nameof(OnPortHovered));

    public Action<IPort> OnPortHovered
    {
        get => GetValue(OnPortHoveredProperty);
        set => SetValue(OnPortHoveredProperty, value);
    }

    public NodeView() {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
        base.OnAttachedToVisualTree(e);
        _parentCanvas = this.FindAncestorOfType<Canvas>() ?? throw new NullReferenceException("Parent canvas not found");

        RequestPortPositionUpdate();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
        LayoutUpdated -= OnNextLayoutUpdated;
        _portPositionUpdatePending = false;
        _parentCanvas = null;

        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);

        if (change.Property == Canvas.LeftProperty || change.Property == Canvas.TopProperty) {
            RequestPortPositionUpdate();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        if (e.Source is NodePortView) {
            // The event can't be captured if NodePortView has 'noticed' this event
            return;
        }

        e.Pointer.Capture(this);

        var position = e.GetPosition(_parentCanvas);

        _isDragging = true;
        _dragStartPoint = position;
        _dragStartPosition = new Point(Canvas.GetLeft(this), Canvas.GetTop(this));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        e.Pointer.Capture(null);

        _isDragging = false;
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        if (!_isDragging) {
            return;
        }

        var position = e.GetPosition(_parentCanvas);

        OnDragged?.Invoke(this, _dragStartPosition + (position - _dragStartPoint));
    }

    private void RequestPortPositionUpdate() {
        if (_parentCanvas == null || _portPositionUpdatePending) {
            return;
        }

        _portPositionUpdatePending = true;
        LayoutUpdated += OnNextLayoutUpdated;
    }
    
    private void OnNextLayoutUpdated(object? sender, EventArgs e) {
        // Unsubscribe before notifying MainWindow. Updating Path.Data can
        // cause another layout pass, which must not call this again.
        LayoutUpdated -= OnNextLayoutUpdated;
        _portPositionUpdatePending = false;

        FirePortPositionUpdate();
    }

    private void FirePortPositionUpdate() {
        if (_parentCanvas == null) {
            return;
        }

        foreach (var (port, element) in _portElements) {
            var portBasePosition = element.TranslatePoint(new Point(0, 0), _parentCanvas);

            if (portBasePosition == null)
                continue;

            var portPosition = new Point(
                portBasePosition.Value.X + element.Bounds.Width / 2,
                portBasePosition.Value.Y + element.Bounds.Height / 2
            );

            OnPortPositionUpdated(port, portPosition);
        }
    }

    private void DrawPorts<T>(StackPanel panel, List<T> ports) where T : IPort {
        for (var i = 0; i < ports.Count; i++) {
            var port = ports[i];

            var portView = new NodePortView {
                Background = i % 2 == 0 ? Brushes.DarkCyan : Brushes.DarkSlateGray,
                OnPressed = () => OnPortPressed(port),
                OnHover = () => OnPortHovered(port)
            };

            panel.Children.Add(portView);

            _portElements.Add(ports[i], portView);
        }
    }
}
