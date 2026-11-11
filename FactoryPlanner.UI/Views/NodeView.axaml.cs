using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.UI.Controls;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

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
    private readonly Dictionary<IPort, CalculationIssueBadge> _portIssueBadges = [];
    private readonly HashSet<IPort> _connectedPorts = [];
    private ConnectionColorMode _colorMode;
    private PlanningMode? _calculationMode;
    private decimal? _computedCount;
    private IReadOnlyList<PlanDiagnostic> _calculationDiagnostics = [];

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

    /// <summary>Raised after the user commits a new machine count; the argument is the previous count.</summary>
    public static readonly StyledProperty<Action<decimal>?> OnMachineCountChangedProperty =
        AvaloniaProperty.Register<NodeView, Action<decimal>?>(nameof(OnMachineCountChanged));

    public Action<decimal>? OnMachineCountChanged
    {
        get => GetValue(OnMachineCountChangedProperty);
        set => SetValue(OnMachineCountChangedProperty, value);
    }

    public static readonly StyledProperty<Action?> OnDragCompletedProperty =
        AvaloniaProperty.Register<NodeView, Action?>(nameof(OnDragCompleted));

    public Action? OnDragCompleted
    {
        get => GetValue(OnDragCompletedProperty);
        set => SetValue(OnDragCompletedProperty, value);
    }

    public NodeView() {
        InitializeComponent();
        NodeIssues.SizeChanged += (_, _) => PositionCalculationIssues();

        CountBox.LostFocus += (_, _) => CommitMachineCount();
        CountBox.KeyDown += (_, e) => {
            if (e.Key == Key.Enter) {
                CommitMachineCount();
                e.Handled = true;
            }
        };
    }

    public Action? OnRecipeRequested { get; set; }

    public static readonly StyledProperty<FactoryPlanner.Definitions.RateUnit> RateUnitProperty =
        AvaloniaProperty.Register<NodeView, FactoryPlanner.Definitions.RateUnit>(nameof(RateUnit));

    public FactoryPlanner.Definitions.RateUnit RateUnit {
        get => GetValue(RateUnitProperty);
        set => SetValue(RateUnitProperty, value);
    }

    public ConnectionColorMode ColorMode {
        get => _colorMode;
        set {
            if (_colorMode == value) return;

            _colorMode = value;

            foreach (var (port, portView) in _portViews) {
                portView.ItemBrush = CreatePortBrush(port);
            }
        }
    }

    public void Rebuild() {
        var node = Node;
        var size = NodeLayout.GetSize(node);

        NodeRoot.Width = size.Width;
        NodeRoot.Height = size.Height;
        InputPanel.Width = OutputPanel.Width = size.Width;
        InputPanel.Height = OutputPanel.Height = size.Height;

        var body = NodeLayout.GetBodyBounds(node);
        PlaceBody(NodeCard, body);
        PlaceBody(CardOutline, body);
        PlaceBody(CalculationOutline, body);
        ApplyMachine(node);
        ToolTip.SetTip(NodeCard, node.Error ?? node.Label);
        if (node is RecipeNode) {
            CountBox.ClearValue(IsVisibleProperty);
        } else {
            CountBox.IsVisible = false;
        }
        CountBox.Text = node is RecipeNode recipe ? FormatMachineCount(recipe.MachineCount) : "";
        MachineCountPanel.IsVisible = node is RecipeNode;
        BoundaryRateText.IsVisible = node is SupplyNode or TargetNode;
        var (multiplier, suffix) = RateUnit switch {
            FactoryPlanner.Definitions.RateUnit.Minute => (60d, "/min"),
            FactoryPlanner.Definitions.RateUnit.Hour => (3600d, "/h"),
            _ => (1d, "/s")
        };
        BoundaryRateText.Text = node switch {
            SupplyNode { MaximumRate: { } cap } => $"≤ {cap * multiplier:0.###} {suffix}",
            SupplyNode => "Unlimited",
            TargetNode target => $"{target.Rate * multiplier:0.###} {suffix}",
            _ => ""
        };

        InputPanel.Children.Clear();
        OutputPanel.Children.Clear();
        _portViews.Clear();

        DrawPorts(InputPanel, node.InputPorts, true, PortSideExtensions.InputSide(node.Orientation));
        DrawPorts(OutputPanel, node.OutputPorts, false, PortSideExtensions.OutputSide(node.Orientation));

        if (_calculationMode is { } mode) SetCalculation(mode, _computedCount, _calculationDiagnostics);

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

    internal void SetCalculation(PlanningMode mode, decimal? count, IReadOnlyList<PlanDiagnostic> diagnostics) {
        _calculationMode = mode;
        _calculationDiagnostics = diagnostics;
        if (Node is RecipeNode) {
            CountBox.IsVisible = mode == PlanningMode.CapacityDriven;
            ComputedCountText.IsVisible = mode == PlanningMode.TargetDriven;
            // A null count arrives between results; keep the last computed value visible instead of
            // flickering to the pending marker. Only a never-computed node shows the marker.
            if (count is { } value) {
                _computedCount = value;
                ComputedCountText.Text = value.ToString("0.########", CultureInfo.InvariantCulture);
            } else if (_computedCount is null) {
                ComputedCountText.Text = "…";
            }
        }
        var nodeDiagnostics = diagnostics.Where(diagnostic => diagnostic.Elements.Any(element =>
            element.NodeId == Node.Id && element.PortId == null && element.ConnectionId == null)).ToArray();
        NodeIssues.SetDiagnostics(nodeDiagnostics);
        CalculationOutline.BorderBrush = nodeDiagnostics.Length > 0
            ? new Avalonia.Media.SolidColorBrush(CalculationIssueBadge.SeverityColor(nodeDiagnostics.Max(d => d.Severity))) : null;
        ToolTip.SetTip(NodeCard, nodeDiagnostics.Length > 0
            ? string.Join(Environment.NewLine, nodeDiagnostics.Select(diagnostic => diagnostic.Message))
            : Node.Error ?? Node.Label);
        foreach (var port in _portIssueBadges.Keys.Where(port => !_portViews.ContainsKey(port)).ToArray()) {
            RemovePortIssue(port);
        }
        foreach (var (port, view) in _portViews) {
            var portDiagnostics = diagnostics.Where(diagnostic => diagnostic.Elements.Any(element =>
                port is NodePort nodePort && element.NodeId == Node.Id && element.PortId == nodePort.Id)).ToArray();
            if (portDiagnostics.Length > 0) {
                if (!_portIssueBadges.TryGetValue(port, out var badge)) {
                    badge = new CalculationIssueBadge();
                    badge.SizeChanged += (_, _) => PositionCalculationIssues();
                    _portIssueBadges.Add(port, badge);
                    PortIssues.Children.Add(badge);
                }
                badge.SetDiagnostics(portDiagnostics);
            } else {
                RemovePortIssue(port);
            }
            view.Classes.Set("calculation-warning", portDiagnostics.Length > 0 && portDiagnostics.Max(d => d.Severity) == PlanDiagnosticSeverity.Warning);
            view.Classes.Set("calculation-error", portDiagnostics.Any(d => d.Severity == PlanDiagnosticSeverity.Error));
            ToolTip.SetTip(view, portDiagnostics.Length > 0
                ? string.Join(Environment.NewLine, portDiagnostics.Select(diagnostic => diagnostic.Message)) : view.ProductName);
        }
        PositionCalculationIssues();
    }

    private void PositionCalculationIssues() {
        NodeIssues.Measure(Size.Infinity);
        var body = NodeLayout.GetBodyBounds(Node);
        Canvas.SetLeft(NodeIssues, body.Left + 8);
        Canvas.SetTop(NodeIssues, body.Top - NodeIssues.DesiredSize.Height - 8);
        foreach (var (port, badge) in _portIssueBadges) {
            badge.Measure(Size.Infinity);
            var side = port is IInputPort ? PortSideExtensions.InputSide(Node.Orientation)
                : PortSideExtensions.OutputSide(Node.Orientation);
            var bounds = NodeLayout.GetPortBounds(Node, port);
            var vertical = side is PortSide.Top or PortSide.Bottom;
            Canvas.SetLeft(badge, vertical ? Math.Min(bounds.Right - 2, NodeRoot.Width - badge.DesiredSize.Width)
                : side == PortSide.Left ? bounds.Left + 4 : bounds.Right - badge.DesiredSize.Width - 4);
            Canvas.SetTop(badge, vertical ? bounds.Center.Y - badge.DesiredSize.Height / 2
                : Math.Max(0, bounds.Top - badge.DesiredSize.Height));
        }
    }

    private void RemovePortIssue(IPort port) {
        if (!_portIssueBadges.Remove(port, out var badge)) return;
        badge.SetDiagnostics([]);
        PortIssues.Children.Remove(badge);
    }

    internal void SetPortHighlighted(IPort port, bool isHighlighted) {
        if (_portViews.TryGetValue(port, out var portView)) {
            portView.IsHighlighted = isHighlighted;
        }
    }

    internal void SetPortPending(IPort port, bool isPending) {
        if (_portViews.TryGetValue(port, out var portView)) {
            portView.IsPending = isPending;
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
        if (_isDragging) {
            // A teardown mid-drag has no pointer release: surface the completion so pending work
            // keyed to the drag does not stay pending.
            _isDragging = false;
            OnDragCompleted?.Invoke();
        }

        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);

        if (change.Property == Canvas.LeftProperty || change.Property == Canvas.TopProperty) {
            RequestPortPositionUpdate();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        if (CalculationIssueBadge.ContainsSource(e.Source)) return;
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

        OnDragCompleted?.Invoke();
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
            var portBasePosition = portView.TranslatePoint(portView.AnchorOffset, _parentCanvas);

            if (portBasePosition == null)
                continue;

            OnPortPositionUpdated(port, portBasePosition.Value);
        }
    }

    private void DrawPorts<T>(Canvas panel, List<T> ports, bool isInput, PortSide side) where T : IPort {
        foreach (var port in ports) {
            var portView = new NodePortView {
                ProductName = port.Name,
                ItemBrush = CreatePortBrush(port),
                IconId = port.IconId,
                ValueLabel = port.ValueLabel,
                IsInput = isInput,
                IsConnected = _connectedPorts.Contains(port),
                Side = side,
                OnPressed = () => OnPortPressed(port),
                OnHoverChanged = isHovered => OnPortHoverChanged(port, isHovered)
            };

            var bounds = NodeLayout.GetPortBounds(Node, port);
            Canvas.SetLeft(portView, bounds.X);
            Canvas.SetTop(portView, bounds.Y);

            panel.Children.Add(portView);
            _portViews.Add(port, portView);
        }
    }

    private Avalonia.Media.IBrush CreatePortBrush(IPort port) {
        return new Avalonia.Media.SolidColorBrush(ConnectionColors.For(port, _colorMode));
    }

    private static void PlaceBody(Control control, Rect bounds) {
        Canvas.SetLeft(control, bounds.X);
        Canvas.SetTop(control, bounds.Y);
        control.Width = bounds.Width;
        control.Height = bounds.Height;
    }

    private void ApplyMachine(Node node) {
        var machine = (node as RecipeNode)?.Machine;
        var isVacant = node is RecipeNode && machine == null;

        NodeRoot.Classes.Set("empty", isVacant);
        NodeRoot.Classes.Set("errored", node.Error != null);
        CardOutline.IsVisible = isVacant;

        EditorIcon.Apply(RecipeIcon, isVacant ? EditorIconRegistry.PlusKey : node.IconId);
        EditorIcon.Apply(MachineIcon, machine?.IconId ?? "machine");
        MachineName.Text = node switch {
            SupplyNode => "External supply",
            TargetNode => "Production goal",
            _ => machine?.Name ?? "Choose recipe"
        };
        RecipeName.Text = node.Label;
        var action = node is RecipeNode ? "Choose recipe" : "Edit product and rate";
        ToolTip.SetTip(TileHost, action);
        Avalonia.Automation.AutomationProperties.SetName(TileHost, $"{action}: {node.Label}");
    }

    private void CommitMachineCount() {
        if (Node is not RecipeNode node) return;
        if (
            decimal.TryParse(CountBox.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var count)
            && count is > 0 and <= MaximumMachineCount
            && count != node.MachineCount
        ) {
            var previous = node.MachineCount;
            node.MachineCount = count;
            OnMachineCountChanged?.Invoke(previous);
        }

        CountBox.Text = FormatMachineCount(node.MachineCount);
    }

    private static string FormatMachineCount(decimal count) => count.ToString("0.####", CultureInfo.InvariantCulture);
}
