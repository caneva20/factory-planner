using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using System;
using System.Collections.Generic;

namespace FactoryPlanner.UI.Views;

public partial class NodeView : UserControl {
    private const double NodeWidth = 250d;
    private const double NodeCardHorizontalMargin = 50d;
    private const double MinimumNodeHeight = 125d;
    private const double PortRowHeight = 25d;
    private const double PortVerticalPadding = 25d;
    private const double InputPortAnchorX = 4d;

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
            MainIcon.Data = EditorIconRegistry.Resolve(value.IconId);
            DetailText.Text = value.Detail;
            DetailBadge.IsVisible = !string.IsNullOrWhiteSpace(value.Detail);

            InputConnectionsGrid.Children.Clear();
            OutputConnectionsGrid.Children.Clear();
            _portElements.Clear();

            DrawPorts(InputConnectionsGrid, value.InputPorts, true);
            DrawPorts(OutputConnectionsGrid, value.OutputPorts, false);

            var nodeHeight = GetNodeHeight(value);
            NodeRoot.Height = nodeHeight;

            AlignPortsToGrid(InputConnectionsGrid, value.InputPorts.Count, nodeHeight);
            AlignPortsToGrid(OutputConnectionsGrid, value.OutputPorts.Count, nodeHeight);
        }
    }

    public static readonly StyledProperty<Action<NodeView, Point>?> OnDraggedProperty =
        AvaloniaProperty.Register<NodeView, Action<NodeView, Point>?>(nameof(OnDragged));

    public Action<NodeView, Point>? OnDragged
    {
        get => GetValue(OnDraggedProperty);
        set => SetValue(OnDraggedProperty, value);
    }

    public static readonly StyledProperty<Action<KeyModifiers>?> OnActivatedProperty =
        AvaloniaProperty.Register<NodeView, Action<KeyModifiers>?>(nameof(OnActivated));

    public Action<KeyModifiers>? OnActivated
    {
        get => GetValue(OnActivatedProperty);
        set => SetValue(OnActivatedProperty, value);
    }

    public static readonly StyledProperty<bool> IsSelectedProperty =
        AvaloniaProperty.Register<NodeView, bool>(nameof(IsSelected));

    public bool IsSelected
    {
        get => GetValue(IsSelectedProperty);
        set
        {
            SetValue(IsSelectedProperty, value);

            if (value) {
                NodeCard.Classes.Add("selected");
            } else {
                NodeCard.Classes.Remove("selected");
            }
        }
    }

    public static readonly StyledProperty<bool> IsTargetedProperty =
        AvaloniaProperty.Register<NodeView, bool>(nameof(IsTargeted));

    public bool IsTargeted
    {
        get => GetValue(IsTargetedProperty);
        set
        {
            SetValue(IsTargetedProperty, value);

            if (value) {
                NodeCard.Classes.Add("targeted");
            } else {
                NodeCard.Classes.Remove("targeted");
            }
        }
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

    public static readonly StyledProperty<Action<IPort, bool>> OnPortHoverChangedProperty =
        AvaloniaProperty.Register<NodeView, Action<IPort, bool>>(nameof(OnPortHoverChanged));

    public Action<IPort, bool> OnPortHoverChanged
    {
        get => GetValue(OnPortHoverChangedProperty);
        set => SetValue(OnPortHoverChangedProperty, value);
    }

    public NodeView() {
        InitializeComponent();
        NodeRoot.Width = NodeWidth;
    }

    internal static Size GetNodeSize(Node node) => new(NodeWidth, GetNodeHeight(node));

    internal static Rect GetNodeBodyBounds(Node node) => new(
        NodeCardHorizontalMargin,
        0,
        NodeWidth - NodeCardHorizontalMargin * 2,
        GetNodeHeight(node)
    );

    internal static Point GetPortAnchorOffset(Node node, IPort port) {
        var (index, portCount, x) = port switch {
            IInputPort inputPort => (node.InputPorts.IndexOf(inputPort), node.InputPorts.Count, InputPortAnchorX),
            IOutputPort outputPort => (node.OutputPorts.IndexOf(outputPort), node.OutputPorts.Count, NodeWidth),
            _ => (-1, 0, 0d)
        };

        if (index < 0) {
            throw new ArgumentException("The port does not belong to the node", nameof(port));
        }

        var nodeHeight = GetNodeHeight(node);
        var firstAnchor = GetFirstPortAnchor(portCount, nodeHeight);

        return new Point(x, firstAnchor + index * PortRowHeight);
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
        if (e.Source is Visual source && (source is NodePortView || source.FindAncestorOfType<NodePortView>() != null)) {
            // The event can't be captured if NodePortView has 'noticed' this event
            return;
        }

        var pointerPoint = e.GetCurrentPoint(this);

        if (pointerPoint.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed) {
            return;
        }

        OnActivated?.Invoke(e.KeyModifiers);
        e.Pointer.Capture(this);

        var position = e.GetPosition(_parentCanvas);

        _isDragging = true;
        _dragStartPoint = position;
        _dragStartPosition = new Point(Canvas.GetLeft(this), Canvas.GetTop(this));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        if (!_isDragging) {
            return;
        }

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

    private void DrawPorts<T>(StackPanel panel, List<T> ports, bool isInput) where T : IPort {
        foreach (var port in ports) {
            var portView = new NodePortView {
                ProductName = port.Name,
                IconId = port.IconId,
                ValueLabel = port.ValueLabel,
                IsInput = isInput,
                OnPressed = () => OnPortPressed(port),
                OnHoverChanged = isHovered => OnPortHoverChanged(port, isHovered)
            };

            panel.Children.Add(portView);
            _portElements.Add(port, portView.AnchorElement);
        }
    }

    private static void AlignPortsToGrid(StackPanel panel, int portCount, double nodeHeight) {
        if (portCount == 0) {
            panel.Margin = default;
            return;
        }

        var firstAnchor = GetFirstPortAnchor(portCount, nodeHeight);
        panel.Margin = new Thickness(0, firstAnchor - PortRowHeight / 2, 0, 0);
    }

    private static double GetNodeHeight(Node node) {
        var portRows = Math.Max(node.InputPorts.Count, node.OutputPorts.Count);

        return Math.Max(MinimumNodeHeight, portRows * PortRowHeight + PortVerticalPadding);
    }

    private static double GetFirstPortAnchor(int portCount, double nodeHeight) {
        var centeredTop = (nodeHeight - portCount * PortRowHeight) / 2;

        return Math.Round((centeredTop + PortRowHeight / 2) / EditorConstants.GridSpacing) * EditorConstants.GridSpacing;
    }
}
