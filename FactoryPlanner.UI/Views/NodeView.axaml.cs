using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Markup.Xaml.Templates;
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
    private const double MachineIconSize = 84;
    private const double RecipeIconSize = 48;

    private const double DragThreshold = 3;

    private bool _isDragging;
    private bool _hasDragged;
    private bool _pressedOnMachine;
    private Point _dragStartPoint;
    private Point _dragStartPosition;
    private bool _portPositionUpdatePending;

    private Visual? _parentCanvas;

    private readonly Dictionary<IPort, NodePortView> _portViews = [];
    internal IEnumerable<NodePortView> PortViews => _portViews.Values;
    private readonly HashSet<IPort> _connectedPorts = [];
    private ConnectionColorMode _colorMode;
    private PlanningMode? _calculationMode;
    private decimal? _computedCount;
    private IReadOnlyDictionary<Guid, double> _portRates = new Dictionary<Guid, double>();
    private IReadOnlyList<PlanDiagnostic> _calculationDiagnostics = [];
    private Node? _presentedNode;
    private TextBox? _countEditor;
    private AuthoredCount? _authoredCount;
    private TextBlock? _computedCountText;
    private Border? _countError;
    private Rectangle? _cardOutline;
    private bool _countInvalid;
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

        MachineChip.PointerPressed += OnMachineChipPressed;
        BoundaryItemButton.Click += (_, _) => OnRecipeRequested?.Invoke();
        BoundaryRateButton.Click += (_, _) => ShowBoundaryRateEditor();
        MachineSlot.KeyDown += (_, e) => {
            if (e.Key is Key.Enter or Key.Space) {
                OnRecipeRequested?.Invoke();
                e.Handled = true;
            }
        };
    }

    public Action? OnRecipeRequested { get; set; }
    public Action? OnMachineRequested { get; set; }

    /// <summary>Whether the machine chip opens the machine menu. A recipe with a single machine leaves it inert.</summary>
    public bool CanChangeMachine {
        get => MachineChevron.IsVisible;
        set {
            MachineChevron.IsVisible = value;
            MachineChip.Cursor = value ? new Cursor(StandardCursorType.Hand) : null;
        }
    }

    private void OnMachineChipPressed(object? sender, PointerPressedEventArgs e) {
        if (!CanChangeMachine || !e.GetCurrentPoint(MachineChip).Properties.IsLeftButtonPressed) return;
        e.Handled = true;
        OnMachineRequested?.Invoke();
    }

    public Action? OnSetupRequested { get; set; }
    private AppButton? _setupButton;
    internal Control SetupAnchor => _setupButton!;

    /// <summary>Shows what the machine setup changes, or hides the setup button when the machine has no setup to edit.</summary>
    public void SetMachineSetup(IReadOnlyList<MachineEffectItem>? effects) {
        if (effects is null) {
            if (_setupButton != null) _setupButton.IsVisible = false;
            return;
        }

        var button = _setupButton ??= CreateSetupButton();
        button.IsVisible = true;

        var description = string.Join(" · ", effects.Select(effect => effect.Description));
        Avalonia.Automation.AutomationProperties.SetName(button, effects.Count == 0 ? "Machine setup" : $"Machine setup: {description}");
        ToolTip.SetTip(button, effects.Count == 0 ? "Machine setup" : $"Machine setup\n{description}");

        AppIcon Icon(AppIconName name) {
            var icon = new AppIcon { Icon = name, Width = 13, Height = 13, VerticalAlignment = VerticalAlignment.Center };
            icon.Bind(ForegroundProperty, new DynamicResourceExtension("NodeTextBrush"));
            return icon;
        }

        if (effects.Count == 0) {
            button.Content = Icon(AppIconName.FactorySettings);
            return;
        }

        var strip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var effect in effects) {
            var value = new AppText { Role = AppTextRole.Caption, Text = effect.Value, VerticalAlignment = VerticalAlignment.Center };
            value.Bind(ForegroundProperty, new DynamicResourceExtension("NodeTextBrush"));
            strip.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { Icon(effect.Icon), value } });
        }
        button.Content = strip;
    }

    // Built on first use so nodes without a machine setup carry no extra control.
    private AppButton CreateSetupButton() {
        var button = new AppButton {
            Name = "SetupButton", Variant = AppButtonVariant.Ghost, Size = AppButtonSize.Compact,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 8, 6)
        };
        Grid.SetColumnSpan(button, 2);
        button.Click += (_, _) => OnSetupRequested?.Invoke();
        TileHost.Children.Add(button);
        return button;
    }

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
            NodeIssues.SetDiagnostics([]);
            BoundaryIssues.SetDiagnostics([]);
            NodeRoot.Classes.Set("calculation-warning", false);
            NodeRoot.Classes.Set("calculation-error", false);
            HeaderRibs.IsVisible = true;
            if (_computedCountText is { } computed) UpdateComputedCountText(computed);
            UpdateRatePresentation();
            EndCountEdit(false);
            RestoreMachineCount();
        }
        var size = NodeLayout.GetSize(node);

        NodeRoot.Width = size.Width;
        NodeRoot.Height = size.Height;
        InputPanel.Width = OutputPanel.Width = size.Width;
        InputPanel.Height = OutputPanel.Height = size.Height;

        var body = NodeLayout.GetBodyBounds(node);
        PlaceBody(NodeCard, body);
        var isBoundary = node is SupplyNode or TargetNode;
        NodeRoot.Classes.Set("boundary", isBoundary);
        HeaderBar.IsVisible = TileHost.IsVisible = NodeFooter.IsVisible = !isBoundary;
        BoundaryBody.IsVisible = isBoundary;
        PlaceCountError();
        ApplyMachine(node);
        ToolTip.SetTip(NodeCard, node.Error ?? node.Label);
        UpdateCountPresentation();
        if (!_countDraftChanged) RestoreMachineCount();
        MachineCountPanel.IsVisible = node is RecipeNode;
        if (isBoundary) UpdateBoundaryRate();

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
            if (count is { } value) _computedCount = value;
            if (_computedCountText is { } computed) UpdateComputedCountText(computed);
        }
        var nodeDiagnostics = Services.CalculationDiagnosticTargets.ForNode(diagnostics, Node.Id)
            .Where(diagnostic => diagnostic.Elements.Any(element => element.NodeId == Node.Id
                && !Services.CalculationDiagnosticTargets.IsConnection(element)
                && element.PortId == null))
            .DistinctBy(Services.CalculationDiagnosticIdentity.Key).ToArray();
        (Node is SupplyNode or TargetNode ? BoundaryIssues : NodeIssues).SetDiagnostics(nodeDiagnostics);
        HeaderRibs.IsVisible = nodeDiagnostics.Length == 0;
        NodeRoot.Classes.Set("calculation-warning", nodeDiagnostics.Length > 0 && nodeDiagnostics.Max(d => d.Severity) == PlanDiagnosticSeverity.Warning);
        NodeRoot.Classes.Set("calculation-error", nodeDiagnostics.Any(d => d.Severity == PlanDiagnosticSeverity.Error));
        foreach (var (port, view) in _portViews) {
            var portDiagnostics = diagnostics.Where(diagnostic => diagnostic.Elements.Any(element =>
                port is NodePort nodePort && element.NodeId == Node.Id && element.PortId == nodePort.Id))
                .DistinctBy(Services.CalculationDiagnosticIdentity.Key).ToArray();
            view.SetDiagnostics(portDiagnostics);
        }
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
            UpdateRatePresentation();
            if (Node is SupplyNode or TargetNode) UpdateBoundaryRate();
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
        if (BoundaryBody.IsVisible && e.Source is Visual boundaryControl
            && (boundaryControl == BoundaryItemButton || BoundaryItemButton.IsVisualAncestorOf(boundaryControl)
                || boundaryControl == BoundaryRateButton || BoundaryRateButton.IsVisualAncestorOf(boundaryControl))) {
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
                IconId = EditorIconLibrary.ForEntity(FactoryPlanner.IconPacks.IconEntityKind.Item, (port as NodePort)?.ItemId, port.IconId),
                IsPower = Node is RecipeNode && port is NodePort { PowerUnit: not null },
                ValueLabel = GetPortRateLabel(port),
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

    private (double Multiplier, string Suffix) GetRateScale() => RateUnit switch {
        FactoryPlanner.Definitions.RateUnit.Minute => (60d, "/min"),
        FactoryPlanner.Definitions.RateUnit.Hour => (3600d, "/h"),
        _ => (1d, "/s")
    };

    private string? GetPortRateLabel(IPort port) {
        if (!string.IsNullOrWhiteSpace(port.ValueLabel)) return port.ValueLabel;
        if (port is not NodePort { Id: var id } || !_portRates.TryGetValue(id, out var rate)) return null;
        if (port is NodePort { PowerUnit: { } unit }) return PlanPower.Format(rate, unit);
        var (multiplier, suffix) = GetRateScale();
        return $"{rate * multiplier:0.###}{suffix}";
    }

    internal void SetPortRates(IReadOnlyDictionary<Guid, double> rates) {
        _portRates = rates;
        foreach (var (port, view) in _portViews) view.ValueLabel = GetPortRateLabel(port);
        UpdateRatePresentation();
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
        if (isVacant) {
            var outline = _cardOutline ??= CreateCardOutline();
            PlaceBody(outline, NodeLayout.GetBodyBounds(node));
            outline.IsVisible = true;
        } else if (_cardOutline != null) {
            _cardOutline.IsVisible = false;
        }

        var slotSize = isVacant || node is not RecipeNode ? RecipeIconSize : MachineIconSize;
        SlotIcon.Width = SlotIcon.Height = slotSize;
        var recipeIcon = node is RecipeNode recipe
            ? EditorIconLibrary.ForEntity(FactoryPlanner.IconPacks.IconEntityKind.Recipe, recipe.RecipeId, node.IconId)
            : EditorIconLibrary.ForEntity(FactoryPlanner.IconPacks.IconEntityKind.Item,
                node.InputPorts.OfType<NodePort>().Concat(node.OutputPorts.OfType<NodePort>()).FirstOrDefault()?.ItemId, node.IconId);
        EditorIcon.Apply(SlotIcon, isVacant ? EditorIconRegistry.PlusKey : recipeIcon);
        if (node is SupplyNode or TargetNode) {
            EditorIcon.Apply(BoundaryIcon, recipeIcon);
            BoundaryRoleText.Text = node is SupplyNode ? "External supply" : "Production goal";
            BoundaryItemText.Text = node.Label;
            ToolTip.SetTip(BoundaryItemText, node.Label);
        }
        EditorIcon.Apply(MachineIcon, node is RecipeNode recipeNode
            ? EditorIconLibrary.ForEntity(FactoryPlanner.IconPacks.IconEntityKind.Machine, recipeNode.MachineId, machine?.IconId)
            : recipeIcon);
        MachineName.Text = node is RecipeNode ? machine?.Name ?? (isVacant ? "" : "Unresolved machine") : "";
        RecipeName.Text = isVacant ? "Choose recipe" : node.Label;
        ToolTip.SetTip(MachineName, MachineName.Text);
        ToolTip.SetTip(RecipeName, RecipeName.Text);
        MachineSubtitle.Text = node switch {
            _ => isVacant ? "Add a machine and recipe" : ""
        };
        var action = node is RecipeNode ? isVacant ? "Choose recipe" : "Change recipe" : "Edit product and rate";
        ToolTip.SetTip(MachineSlot, action);
        Avalonia.Automation.AutomationProperties.SetName(MachineSlot, $"{action}: {node.Label}");
        UpdateRatePresentation();
    }

    private void UpdateRatePresentation() {
        var (multiplier, suffix) = GetRateScale();
        var rate = Node is RecipeNode { OutputPorts: [NodePort { Id: var id }, ..] } && _portRates.TryGetValue(id, out var value)
            ? value * multiplier
            : (double?)null;
        var isVacant = NodeRoot.Classes.Contains("empty");
        RateText.IsVisible = rate != null && !isVacant;
        if (rate is not { } total || isVacant) {
            RateEquation.IsVisible = false;
            return;
        }
        RateValue.Text = $"{total:0.###}";
        RateSuffix.Text = suffix;
        var count = Node is RecipeNode recipe
            ? _calculationMode == PlanningMode.TargetDriven ? _computedCount : recipe.MachineCount
            : null;
        RateEquation.IsVisible = count is > 0;
        if (count is > 0 and var machines) {
            var perMachine = total / (double)machines;
            var compact = CeilingMachineCount(machines);
            var exact = FormatMachineCount(machines);
            var relation = compact == machines ? "=" : "≈";
            RateEquation.Text = $"{relation} {FormatMachineCount(compact)} × {perMachine:0.###}{suffix}";
            ToolTip.SetTip(RateEquation, $"= {exact} × {perMachine:0.###}{suffix}");
        }
    }

    private Rectangle CreateCardOutline() {
        var outline = new Rectangle { RadiusX = 3, RadiusY = 3, ZIndex = 2 };
        outline.Classes.Add("card-outline");
        NodeRoot.Children.Insert(NodeRoot.Children.IndexOf(NodeCard) + 1, outline);

        return outline;
    }

    private (T Root, INameScope Names) BuildFromTemplate<T>(string key) where T : Control {
        var result = ((ControlTemplate)Resources[key]!).Build(this)!;

        return ((T)result.Result, result.NameScope);
    }

    private string CurrentCountText() => Node is RecipeNode recipe ? FormatMachineCount(recipe.MachineCount) : "";

    private void UpdateComputedCountText(TextBlock text) {
        text.Text = _computedCount is { } count ? FormatCompactMachineCount(count) : "…";
        ToolTip.SetTip(text, _computedCount is { } exact ? FormatMachineCount(exact) : null);
    }

    private void UpdateAuthoredCountText(TextBlock text, Border label) {
        if (Node is not RecipeNode recipe) return;
        text.Text = FormatCompactMachineCount(recipe.MachineCount);
        ToolTip.SetTip(label, $"Manually set: {FormatMachineCount(recipe.MachineCount)}");
    }

    private AuthoredCount EnsureAuthoredCount() {
        if (_authoredCount != null) {
            return _authoredCount;
        }

        var (field, names) = BuildFromTemplate<Grid>("AuthoredCountFieldTemplate");
        var label = names.Find<Border>("CountLabel")!;
        label.PointerPressed += (_, e) => {
            if (!e.GetCurrentPoint(label).Properties.IsLeftButtonPressed) return;
            BeginCountEdit();
            e.Handled = true;
        };
        label.KeyDown += (_, e) => {
            if (e.Key is not (Key.Enter or Key.Space)) return;
            BeginCountEdit();
            e.Handled = true;
        };
        var labelText = names.Find<TextBlock>("CountLabelText")!;
        UpdateAuthoredCountText(labelText, label);
        MachineCountPanel.Children.Insert(0, field);
        _authoredCount = new AuthoredCount(field, label, labelText, names.Find<Border>("ManualCountIndicator")!);

        return _authoredCount;
    }

    private TextBlock EnsureComputedCountText() {
        if (_computedCountText != null) {
            return _computedCountText;
        }

        var (text, _) = BuildFromTemplate<TextBlock>("ComputedCountTemplate");
        UpdateComputedCountText(text);
        MachineCountPanel.Children.Insert(0, text);
        _computedCountText = text;

        return text;
    }

    private void SetCountError(bool visible) {
        if (!visible) {
            if (_countError != null) _countError.IsVisible = false;

            return;
        }

        if (_countError == null) {
            _countError = BuildFromTemplate<Border>("CountErrorTemplate").Root;
            NodeRoot.Children.Add(_countError);
            PlaceCountError();
        }

        _countError.IsVisible = true;
    }

    private void PlaceCountError() {
        if (_countError == null) return;

        var body = NodeLayout.GetBodyBounds(Node);
        Canvas.SetLeft(_countError, body.Left);
        Canvas.SetTop(_countError, body.Bottom + 6);
    }

    /// <summary>Swaps the count label for a text box, which exists only while the count is being edited.</summary>
    internal TextBox BeginCountEdit() {
        if (_countEditor is { } existing) return existing;

        var authored = EnsureAuthoredCount();
        var editor = new TextBox { Name = "CountBox", MinWidth = 0, Padding = new Thickness(2, 0) };
        // Ancestor-level theme styles for focused text boxes outrank app-level styles, so the editor carries its own.
        editor.Styles.Add(new StyleInclude(new Uri("avares://FactoryPlanner.UI/")) {
            Source = new Uri("avares://FactoryPlanner.UI/Styles/NodeCountStyles.axaml")
        });
        editor.Classes.Add("node-count");
        editor.Classes.Set("invalid", _countInvalid);
        editor.Text = CurrentCountText();
        editor.LostFocus += (_, _) => {
            if (ReferenceEquals(_countEditor, editor) && CommitMachineCount(editor)) EndCountEdit(false);
        };
        editor.PropertyChanged += (_, change) => {
            if (change.Property == TextBox.TextProperty && !_updatingCountText) _countDraftChanged = true;
        };
        editor.KeyDown += (_, e) => {
            if (e.Key == Key.Enter) {
                if (CommitMachineCount(editor)) EndCountEdit(true);
                e.Handled = true;
            } else if (e.Key == Key.Escape) {
                EndCountEdit(true);
                e.Handled = true;
            }
        };

        _countEditor = editor;
        authored.Label.IsVisible = false;
        authored.Field.Children.Insert(0, editor);
        UpdateCountHelpText();
        editor.ApplyTemplate();
        editor.Focus();
        editor.SelectAll();

        return editor;
    }

    private void EndCountEdit(bool focusLabel) {
        if (_countEditor is not { } editor || _authoredCount is not { } authored) return;

        _countEditor = null;
        authored.Field.Children.Remove(editor);
        authored.Label.IsVisible = true;
        RestoreMachineCount();
        if (focusLabel) authored.Label.Focus();
    }

    /// <returns>False when the draft is invalid and must stay open for correction.</returns>
    private bool CommitMachineCount(TextBox editor) {
        if (Node is not RecipeNode node || _calculationMode == PlanningMode.TargetDriven || !_countDraftChanged) return true;
        if (!decimal.TryParse(editor.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var count)
            || count is <= 0 or > MaximumMachineCount) {
            _countInvalid = true;
            editor.Classes.Set("invalid", true);
            SetCountError(true);
            UpdateCountHelpText();
            return false;
        }
        _countDraftChanged = false;
        _countInvalid = false;
        SetCountError(false);
        if (count != node.MachineCount) {
            var previous = node.MachineCount;
            node.MachineCount = count;
            OnMachineCountChanged?.Invoke(previous);
        }
        RestoreMachineCount();

        return true;
    }

    private void RestoreMachineCount() {
        if (_authoredCount is { } authored) UpdateAuthoredCountText(authored.LabelText, authored.Label);
        if (_countEditor is { } editor) {
            _updatingCountText = true;
            try {
                editor.Text = CurrentCountText();
            } finally {
                _updatingCountText = false;
            }
            editor.Classes.Set("invalid", false);
        }
        _countDraftChanged = false;
        _countInvalid = false;
        SetCountError(false);
        UpdateCountHelpText();
    }

    private void UpdateCountPresentation() {
        // The mode is unknown until the first calculation result; building nothing then avoids
        // creating the controls of the mode that turns out to be unused.
        if (_calculationMode is not { } mode) return;

        var isRecipe = Node is RecipeNode;
        var authored = isRecipe && mode != PlanningMode.TargetDriven;
        var computed = isRecipe && mode == PlanningMode.TargetDriven;
        if (!authored) EndCountEdit(false);
        if (authored) EnsureAuthoredCount();
        if (_authoredCount != null) {
            _authoredCount.Field.IsVisible = authored;
            _authoredCount.Indicator.IsVisible = authored;
        }
        SetCountError(authored && _countInvalid);
        if (computed) EnsureComputedCountText();
        if (_computedCountText != null) _computedCountText.IsVisible = computed;
        UpdateCountHelpText();
    }

    private void UpdateCountHelpText() {
        var help = _countInvalid
            ? "Manually set. Enter a count above 0, up to 1,000,000."
            : "Manually set. Enter or blur to commit. Escape to revert.";
        if (_authoredCount != null) Avalonia.Automation.AutomationProperties.SetHelpText(_authoredCount.Label, help);
        if (_countEditor is { } editor) Avalonia.Automation.AutomationProperties.SetHelpText(editor, help);
    }

    private sealed record AuthoredCount(Grid Field, Border Label, TextBlock LabelText, Border Indicator);

    private static string FormatMachineCount(decimal count) => count.ToString("0.############################", CultureInfo.InvariantCulture);

    private static string FormatCompactMachineCount(decimal count) {
        var ceiling = CeilingMachineCount(count);
        var value = FormatMachineCount(ceiling);
        return ceiling == count ? value : $"~{value}";
    }

    private static decimal CeilingMachineCount(decimal count) =>
        count < 10 ? Math.Ceiling(count * 10) / 10 : Math.Ceiling(count);
}
