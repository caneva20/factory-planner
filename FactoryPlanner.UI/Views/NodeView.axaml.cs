using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Models;
using System;
using System.Collections.Generic;

namespace FactoryPlanner.UI.Views;

public partial class NodeView : UserControl {
    private bool _isDragging;
    private Point _dragStartPoint;

    private Visual _parentCanvas = null!;

    private readonly Dictionary<NodePort, Visual> _portElements = [];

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

    public static readonly StyledProperty<ISolidColorBrush> BackgroundColorProperty =
        AvaloniaProperty.Register<NodeView, ISolidColorBrush>(nameof(BackgroundColor));

    public ISolidColorBrush BackgroundColor
    {
        get => GetValue(BackgroundColorProperty);
        set => SetValue(BackgroundColorProperty, value);
    }

    public static readonly StyledProperty<Action<NodeView, Point>?> OnDraggedProperty =
        AvaloniaProperty.Register<NodeView, Action<NodeView, Point>?>(nameof(OnDragged));

    public Action<NodeView, Point>? OnDragged
    {
        get => GetValue(OnDraggedProperty);
        set => SetValue(OnDraggedProperty, value);
    }

    public static readonly StyledProperty<Action<NodePort, NodePortPosition>> OnPortPositionUpdatedProperty =
        AvaloniaProperty.Register<NodeView, Action<NodePort, NodePortPosition>>(nameof(OnPortPositionUpdated));

    public Action<NodePort, NodePortPosition> OnPortPositionUpdated
    {
        get => GetValue(OnPortPositionUpdatedProperty);
        set => SetValue(OnPortPositionUpdatedProperty, value);
    }

    public static readonly StyledProperty<Action<NodePort>> OnPortPressedProperty =
        AvaloniaProperty.Register<NodeView, Action<NodePort>>(nameof(OnPortPressed));

    public Action<NodePort> OnPortPressed
    {
        get => GetValue(OnPortPressedProperty);
        set => SetValue(OnPortPressedProperty, value);
    }

    public static readonly StyledProperty<Action<NodePort>> OnPortHoveredProperty =
        AvaloniaProperty.Register<NodeView, Action<NodePort>>(nameof(OnPortHovered));

    public Action<NodePort> OnPortHovered
    {
        get => GetValue(OnPortHoveredProperty);
        set => SetValue(OnPortHoveredProperty, value);
    }

    public NodeView() {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
        _parentCanvas = this.FindAncestorOfType<Canvas>() ?? throw new NullReferenceException("Parent canvas not found");

        LayoutUpdated += (_, _) => FirePortPositionUpdate();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        if (e.Source is NodePortView) {
            // The event can't be captured of NodePortView has 'noticed' this event
            return;
        }

        e.Pointer.Capture(this);

        var position = e.GetPosition(_parentCanvas);

        _isDragging = true;
        _dragStartPoint = position;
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

        OnDragged?.Invoke(this, position - _dragStartPoint);

        _dragStartPoint = position;
    }

    private void FirePortPositionUpdate() {
        foreach (var (port, element) in _portElements) {
            var portBasePosition = element.TranslatePoint(new Point(0, 0), _parentCanvas);

            if (portBasePosition == null)
                continue;

            var portPosition = new Point(
                portBasePosition.Value.X + element.Bounds.Width / 2,
                portBasePosition.Value.Y + element.Bounds.Height / 2
            );

            var portExtension = portPosition + new Point(75, 0) * (Node.InputPorts.Contains(port) ? -1 : 1);

            OnPortPositionUpdated(port, new NodePortPosition(portPosition, portExtension));
        }
    }

    private void DrawPorts(StackPanel panel, IList<NodePort> ports) {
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