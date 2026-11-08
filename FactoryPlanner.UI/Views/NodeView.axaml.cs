using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace FactoryPlanner.UI.Views;

public partial class NodeView : UserControl {
    private const decimal MaximumMachineCount = 1_000_000m;

    private const double DragThreshold = 3;

    private bool _isDragging;
    private bool _hasDragged;
    private bool _pressedOnTile;
    private Point _dragStartPoint;
    private Point _dragStartPosition;
    private bool _portPositionUpdatePending;

    private Visual? _parentCanvas;

    private readonly Dictionary<IPort, NodePortView> _portViews = [];
    private readonly HashSet<IPort> _connectedPorts = [];

    public static readonly StyledProperty<Node> NodeProperty = AvaloniaProperty.Register<NodeView, Node>(nameof(Node));

    public Node Node
    {
        get => GetValue(NodeProperty);
        set
        {
            SetValue(NodeProperty, value);
            Rebuild();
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
            NodeRoot.Classes.Set("selected", value);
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
            NodeRoot.Classes.Set("targeted", value);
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

    public static readonly StyledProperty<Action?> OnMachineCountChangedProperty =
        AvaloniaProperty.Register<NodeView, Action?>(nameof(OnMachineCountChanged));

    public Action? OnMachineCountChanged
    {
        get => GetValue(OnMachineCountChangedProperty);
        set => SetValue(OnMachineCountChangedProperty, value);
    }

    public NodeView() {
        InitializeComponent();

        CountBox.LostFocus += (_, _) => CommitMachineCount();
        CountBox.KeyDown += (_, e) => {
            if (e.Key == Key.Enter) {
                CommitMachineCount();
                e.Handled = true;
            }
        };
    }

    public Action? OnRecipeRequested { get; set; }

    public void Rebuild() {
        var node = Node;
        var size = NodeLayout.GetSize(node);

        NodeRoot.Width = size.Width;
        NodeRoot.Height = size.Height;

        ApplyOrientation(node.Orientation);
        ApplyMachine(node);
        ToolTip.SetTip(NodeCard, node.Error ?? node.Label);
        CountBox.Text = FormatMachineCount(node.MachineCount);

        InputPanel.Children.Clear();
        OutputPanel.Children.Clear();
        _portViews.Clear();

        DrawPorts(InputPanel, node.InputPorts, true, PortSideExtensions.InputSide(node.Orientation));
        DrawPorts(OutputPanel, node.OutputPorts, false, PortSideExtensions.OutputSide(node.Orientation));

        RequestPortPositionUpdate();
    }

    internal void SetPortConnected(IPort port, bool isConnected) {
        if (isConnected) {
            _connectedPorts.Add(port);
        } else {
            _connectedPorts.Remove(port);
        }

        if (_portViews.TryGetValue(port, out var portView)) {
            portView.IsConnected = isConnected;
        }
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

        if (e.Source is Visual editable && (editable is TextBox || editable.FindAncestorOfType<TextBox>() != null)) {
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
        _hasDragged = false;
        _pressedOnTile = e.Source is Visual pressed && (pressed == TileHost || TileHost.IsVisualAncestorOf(pressed));
        _dragStartPoint = position;
        _dragStartPosition = new Point(Canvas.GetLeft(this), Canvas.GetTop(this));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        if (!_isDragging) {
            return;
        }

        e.Pointer.Capture(null);
        _isDragging = false;

        if (_pressedOnTile && !_hasDragged) {
            OnRecipeRequested?.Invoke();
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        if (!_isDragging) {
            return;
        }

        var position = e.GetPosition(_parentCanvas);

        var offset = position - _dragStartPoint;

        _hasDragged |= Math.Abs(offset.X) > DragThreshold || Math.Abs(offset.Y) > DragThreshold;
        OnDragged?.Invoke(this, _dragStartPosition + offset);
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

        foreach (var (port, portView) in _portViews) {
            var element = portView.AnchorElement;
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

    private void DrawPorts<T>(StackPanel panel, List<T> ports, bool isInput, PortSide side) where T : IPort {
        foreach (var port in ports) {
            var portView = new NodePortView {
                ProductName = port.Name,
                IconId = port.IconId,
                ValueLabel = port.ValueLabel,
                IsInput = isInput,
                IsConnected = _connectedPorts.Contains(port),
                Side = side,
                OnPressed = () => OnPortPressed(port),
                OnHoverChanged = isHovered => OnPortHoverChanged(port, isHovered)
            };

            if (side is PortSide.Top or PortSide.Bottom) {
                portView.VerticalAlignment = side == PortSide.Top ? VerticalAlignment.Top : VerticalAlignment.Bottom;
            }

            panel.Children.Add(portView);
            _portViews.Add(port, portView);
        }
    }

    private void ApplyOrientation(NodeOrientation orientation) {
        var isHorizontal = orientation == NodeOrientation.Horizontal;

        CardGrid.RowDefinitions = RowDefinitions.Parse(isHorizontal ? "Auto,*,Auto" : "Auto,Auto,*,Auto,Auto");
        CardGrid.ColumnDefinitions = ColumnDefinitions.Parse(isHorizontal ? "Auto,*,Auto" : "*");

        InputPanel.Orientation = isHorizontal ? Orientation.Vertical : Orientation.Horizontal;
        OutputPanel.Orientation = InputPanel.Orientation;
        InputPanel.Height = OutputPanel.Height = isHorizontal ? double.NaN : NodeLayout.PortStripHeight;

        InputPanel.HorizontalAlignment = isHorizontal ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        InputPanel.VerticalAlignment = isHorizontal ? VerticalAlignment.Center : VerticalAlignment.Top;
        OutputPanel.HorizontalAlignment = isHorizontal ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        OutputPanel.VerticalAlignment = isHorizontal ? VerticalAlignment.Center : VerticalAlignment.Bottom;

        Place(HeaderBar, isHorizontal ? 0 : 1, 0, isHorizontal ? 3 : 1);
        Place(InputPanel, isHorizontal ? 1 : 0, 0, 1);
        Place(TileHost, isHorizontal ? 1 : 2, isHorizontal ? 1 : 0, 1);
        Place(OutputPanel, isHorizontal ? 1 : 4, isHorizontal ? 2 : 0, 1);
        Place(FooterBar, isHorizontal ? 2 : 3, 0, isHorizontal ? 3 : 1);

        HeaderBar.BorderThickness = isHorizontal ? default : new Thickness(0, 1, 0, 0);
        FooterBar.BorderThickness = isHorizontal ? new Thickness(0, 1, 0, 0) : new Thickness(0, 1, 0, 1);
    }

    private static void Place(Control control, int row, int column, int columnSpan) {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        Grid.SetColumnSpan(control, columnSpan);
    }

    private void ApplyMachine(Node node) {
        var machine = node.Machine;
        var isVacant = machine == null;

        NodeRoot.Classes.Set("empty", isVacant);
        NodeRoot.Classes.Set("errored", node.Error != null);
        MachineTile.Classes.Set("vacant", isVacant);
        TileOutline.IsVisible = isVacant;
        CardOutline.IsVisible = isVacant;

        HeaderText.Text = machine?.Name ?? node.Error ?? "";
        MachineIcon.Data = isVacant ? EditorIconRegistry.PlusGeometry : EditorIconRegistry.Resolve(machine!.IconId ?? "machine");
    }

    private void CommitMachineCount() {
        if (
            decimal.TryParse(CountBox.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var count)
            && count is > 0 and <= MaximumMachineCount
            && count != Node.MachineCount
        ) {
            Node.MachineCount = count;
            OnMachineCountChanged?.Invoke();
        }

        CountBox.Text = FormatMachineCount(Node.MachineCount);
    }

    private static string FormatMachineCount(decimal count) => count.ToString("0.####", CultureInfo.InvariantCulture);
}
