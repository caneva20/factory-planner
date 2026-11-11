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
    private bool _pressedOnMachine;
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
    private Node? _presentedNode;
    private bool _countDraftChanged;
    private bool _updatingCountText;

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
            foreach (var port in _portViews.Values) port.Classes.Set("selected", value);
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
        CountBox.PropertyChanged += (_, change) => {
            if (change.Property == TextBox.TextProperty && !_updatingCountText) _countDraftChanged = true;
        };
        CountBox.KeyDown += (_, e) => {
            if (e.Key == Key.Enter) {
                CommitMachineCount();
                e.Handled = true;
            } else if (e.Key == Key.Escape) {
                RestoreMachineCount();
                e.Handled = true;
            }
        };
        MachineSlot.KeyDown += (_, e) => {
            if (e.Key is Key.Enter or Key.Space) {
                OnRecipeRequested?.Invoke();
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
        if (!ReferenceEquals(_presentedNode, node)) {
            _presentedNode = node;
            _calculationMode = null;
            _computedCount = null;
            _calculationDiagnostics = [];
            _connectedPorts.Clear();
            foreach (var port in _portIssueBadges.Keys.ToArray()) RemovePortIssue(port);
            NodeIssues.SetDiagnostics([]);
            CalculationOutline.BorderBrush = null;
            ComputedCountText.Text = "…";
            RestoreMachineCount();
        }
        var size = NodeLayout.GetSize(node);

        NodeRoot.Width = size.Width;
        NodeRoot.Height = size.Height;
        InputPanel.Width = OutputPanel.Width = size.Width;
        InputPanel.Height = OutputPanel.Height = size.Height;

        var body = NodeLayout.GetBodyBounds(node);
        PlaceBody(NodeCard, body);
        PlaceBody(CardOutline, body);
        PlaceBody(CalculationOutline, body);
        Canvas.SetLeft(CountError, body.Left);
        Canvas.SetTop(CountError, body.Bottom + 6);
        ApplyMachine(node);
        ToolTip.SetTip(NodeCard, node.Error ?? node.Label);
        UpdateCountPresentation();
        if (!_countDraftChanged) RestoreMachineCount();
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
            UpdateCountPresentation();
            // A null count arrives between results; keep the last computed value visible instead of
            // flickering to the pending marker. Only a never-computed node shows the marker.
            if (count is { } value) {
                _computedCount = value;
                ComputedCountText.Text = value.ToString("0.###", CultureInfo.InvariantCulture);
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
        if (change.Property == RateUnitProperty) {
            foreach (var (port, view) in _portViews) view.ValueLabel = GetPortRateLabel(port);
        }
    }

    internal bool ContainsBody(Point point) => NodeLayout.GetBodyBounds(Node).Contains(point);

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

        if (!ContainsBody(pointerPoint.Position)) return;

        OnActivated?.Invoke(e.KeyModifiers);
        e.Pointer.Capture(this);

        var position = e.GetPosition(_parentCanvas);

        _isDragging = true;
        _hasDragged = false;
        _pressedOnMachine = e.Source is Visual pressed && (pressed == MachineSlot || MachineSlot.IsVisualAncestorOf(pressed));
        if (_pressedOnMachine) MachineSlot.Focus();
        _dragStartPoint = position;
        _dragStartPosition = new Point(Canvas.GetLeft(this), Canvas.GetTop(this));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        if (!_isDragging) {
            return;
        }

        e.Pointer.Capture(null);
        _isDragging = false;

        if (_pressedOnMachine && !_hasDragged && MachineSlot.Bounds.Contains(e.GetPosition(TileHost))) {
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
                ValueLabel = GetPortRateLabel(port),
                IsSampleRate = string.IsNullOrWhiteSpace(port.ValueLabel),
                IsInput = isInput,
                IsConnected = _connectedPorts.Contains(port),
                Side = side,
                OnPressed = () => OnPortPressed(port),
                OnHoverChanged = isHovered => OnPortHoverChanged(port, isHovered)
            };
            portView.Classes.Set("selected", IsSelected);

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

    private string GetPortRateLabel(IPort port) {
        if (!string.IsNullOrWhiteSpace(port.ValueLabel)) return port.ValueLabel;
        return RateUnit switch {
            FactoryPlanner.Definitions.RateUnit.Minute => "60/min",
            FactoryPlanner.Definitions.RateUnit.Hour => "3600/h",
            _ => "1/s"
        };
    }

    private static void PlaceBody(Control control, Rect bounds) {
        Canvas.SetLeft(control, bounds.X);
        Canvas.SetTop(control, bounds.Y);
        control.Width = bounds.Width;
        control.Height = bounds.Height;
    }

    private void ApplyMachine(Node node) {
        var machine = (node as RecipeNode)?.Machine;
        var isVacant = node is RecipeNode && machine == null && node.Error == null;

        NodeRoot.Classes.Set("empty", isVacant);
        NodeRoot.Classes.Set("errored", node.Error != null);
        CardOutline.IsVisible = isVacant;

        EditorIcon.Apply(RecipeIcon, isVacant ? EditorIconRegistry.PlusKey : node.IconId);
        EditorIcon.Apply(MachineIcon, machine?.IconId ?? "machine");
        EditorIcon.Apply(HeaderIcon, machine?.IconId ?? node.IconId);
        MachineIcon.IsVisible = machine != null;
        RecipeIcon.IsVisible = machine == null;
        MachineName.Text = node switch {
            SupplyNode => "External supply",
            TargetNode => "Production goal",
            _ => machine?.Name ?? (isVacant ? "Choose recipe" : "Unresolved machine")
        };
        RecipeName.Text = node.Label;
        ToolTip.SetTip(MachineName, MachineName.Text);
        ToolTip.SetTip(RecipeName, node.Label);
        MachineSubtitle.Text = node switch {
            SupplyNode => "Available input",
            TargetNode => "Required output",
            _ => isVacant ? "Add a machine and recipe" : ""
        };
        var action = node is RecipeNode ? isVacant ? "Choose recipe" : "Change recipe" : "Edit product and rate";
        ToolTip.SetTip(MachineSlot, action);
        Avalonia.Automation.AutomationProperties.SetName(MachineSlot, $"{action}: {node.Label}");
        ApplyProductPreview(node);
    }

    private void ApplyProductPreview(Node node) {
        ProductPreview.Children.Clear();
        if (node is not RecipeNode) return;
        var outputs = node.OutputPorts;
        var visible = Math.Min(3, outputs.Count);
        foreach (var port in outputs.Take(visible)) {
            var icon = new RecipeItemIcon { IconId = port.IconId, Width = 24, Height = 24 };
            ToolTip.SetTip(icon, port.Name);
            Avalonia.Automation.AutomationProperties.SetName(icon, port.Name);
            ProductPreview.Children.Add(icon);
        }
        if (visible < outputs.Count) {
            var more = new TextBlock {
                Text = $"+{outputs.Count - visible}", FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            more.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("NodeMutedBrush"));
            ToolTip.SetTip(more, string.Join(Environment.NewLine, outputs.Skip(visible).Select(port => port.Name)));
            ProductPreview.Children.Add(more);
        }
    }

    private void CommitMachineCount() {
        if (Node is not RecipeNode node || _calculationMode == PlanningMode.TargetDriven || !_countDraftChanged) return;
        if (!decimal.TryParse(CountBox.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var count)
            || count is <= 0 or > MaximumMachineCount) {
            CountBox.Classes.Set("invalid", true);
            CountError.IsVisible = true;
            UpdateCountHelpText();
            return;
        }
        _countDraftChanged = false;
        CountBox.Classes.Set("invalid", false);
        CountError.IsVisible = false;
        if (count != node.MachineCount) {
            var previous = node.MachineCount;
            node.MachineCount = count;
            OnMachineCountChanged?.Invoke(previous);
        }
        RestoreMachineCount();
    }

    private void RestoreMachineCount() {
        _updatingCountText = true;
        try {
            CountBox.Text = Node is RecipeNode recipe ? FormatMachineCount(recipe.MachineCount) : "";
        } finally {
            _updatingCountText = false;
        }
        _countDraftChanged = false;
        CountBox.Classes.Set("invalid", false);
        CountError.IsVisible = false;
        UpdateCountHelpText();
    }

    private void UpdateCountPresentation() {
        var authored = Node is RecipeNode && _calculationMode != PlanningMode.TargetDriven;
        CountBox.IsVisible = authored;
        AuthoredCountField.IsVisible = authored;
        ManualCountIndicator.IsVisible = authored;
        CountError.IsVisible = authored && CountBox.Classes.Contains("invalid");
        ComputedCountText.IsVisible = Node is RecipeNode && _calculationMode == PlanningMode.TargetDriven;
        UpdateCountHelpText();
    }

    private void UpdateCountHelpText() {
        var help = CountBox.Classes.Contains("invalid")
            ? "Manually set. Enter a count above 0, up to 1,000,000."
            : "Manually set. Enter or blur to commit. Escape to revert.";
        Avalonia.Automation.AutomationProperties.SetHelpText(CountBox, help);
    }

    private static string FormatMachineCount(decimal count) => count.ToString("0.############################", CultureInfo.InvariantCulture);
}
