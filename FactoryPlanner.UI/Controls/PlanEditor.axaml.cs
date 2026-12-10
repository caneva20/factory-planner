using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Commands;
using FactoryPlanner.UI.Routing;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor : UserControl, IDisposable {
    private const double GroupPadding = GridSpacing;
    private const double FitPadding = 64;
    private const double GroupHeaderHeight = GridSpacing;

    // ReSharper disable once PrivateFieldCanBeConvertedToLocalVariable
    private readonly NodeService _nodeService;
    private readonly NodeConnectionService _nodeConnectionService;
    private readonly EditorSelectionService _selectionService;
    private readonly NodeGroupService _nodeGroupService;
    private readonly PlanSession _planSession;
    private readonly RecipeCatalog _recipes;
    private readonly SettingsService _settingsService;

    private readonly Dictionary<NodeConnection, ConnectionPathView> _paths = [];
    private readonly Dictionary<IPort, PortAnchor> _portPositions = [];
    private readonly Dictionary<Node, NodeView> _nodeViews = [];
    private readonly Dictionary<NodeGroup, GroupView> _groupViews = [];

    private ConnectionStyle _connectionStyle;
    private ConnectionColorMode _connectionColorMode;
    private ConnectionBundling _connectionBundling;
    private bool _snapToGrid = true;
    private bool _isDrawingConnection;
    private IPort? _sourcePort;
    private IPort? _targetPort;
    private Point? _targetPosition;
    private ConnectionPathView? _draggingPath;
    private bool _isSelecting;
    private Point _selectionStart;
    private IReadOnlyList<Node> _selectionBaseline = [];
    private IEditorItem? _contextMenuTarget;

    // Move drags coalesce their content notifications: marks are quiet and one flush fires when the
    // pointer comes up, instead of repainting header, sidebar and calculation on every tick. A
    // coalesced content mark upgrades the flush so it still recalculates.
    private bool _isNodeMoveInProgress;
    private bool _pendingContentChanged;
    private PlanChangeKind _pendingChangeKind = PlanChangeKind.Layout;
    private readonly Dictionary<Node, Position> _moveOrigins = [];

    private UndoHistory History => _planSession.History;

    public event Action? ContentChanged;
    public event Action<double, double, double>? ViewportChanged;

    /// <param name="stagedLoad">Builds the nodes and wires in background batches, nearest the view first, instead of before the constructor returns.</param>
    public PlanEditor(PlanSession planSession, RecipeCatalog recipes, SettingsService settingsService, bool stagedLoad = false) {
        _planSession = planSession;
        _recipes = recipes;
        _settingsService = settingsService;
        _nodeService = new NodeService { Nodes = planSession.Plan.Nodes };
        _nodeConnectionService = new NodeConnectionService(_nodeService) {
            Connections = planSession.Plan.Connections
        };
        _selectionService = planSession.SelectionService;
        _nodeGroupService = planSession.GroupService;
        var editorContextMenuService = new EditorContextMenuService();

        InitializeComponent();
        InitializePortDiagnostics();

        ZoomStrip.ZoomOutRequested += NodeViewport.ZoomOut;
        ZoomStrip.ResetZoomRequested += NodeViewport.ResetZoom;
        ZoomStrip.ZoomInRequested += NodeViewport.ZoomIn;
        ZoomStrip.FitRequested += FitToContent;
        ZoomStrip.GridVisibilityRequested += value => _settingsService.ShowGrid = value;
        ZoomStrip.CoordinatesVisibilityRequested += value => {
            _settingsService.ShowPosition = value;
            _settingsService.ShowCells = value;
        };
        NodeViewport.ZoomChanged += ZoomStrip.UpdateZoom;
        NodeViewport.ZoomChanged += _ => {
            ClearConnectionHover();
            if (_selectedConnection is { } selected)
                for (var i = 0; i < _waypointHandles.Count; i++)
                    PositionHandle(_waypointHandles[i], selected.Waypoints[i]);
        };
        PointerExited += (_, _) => ClearConnectionHover();
        NodeViewport.ViewportChanged += (pan, zoom) => {
            ClearConnectionHover();
            ViewportChanged?.Invoke(pan.X, pan.Y, zoom);
        };
        NodeViewport.SetViewport(
            planSession.Viewport.PanX,
            planSession.Viewport.PanY,
            planSession.Viewport.Zoom
        );
        ZoomStrip.UpdateZoom(NodeViewport.Zoom);

        _connectionStyle = settingsService.ConnectionStyle;
        _connectionColorMode = settingsService.ConnectionColorMode;
        _connectionBundling = settingsService.ConnectionBundling;
        ApplySettings();
        _settingsService.PreferencesChanged += ApplySettings;
        _selectionService.SelectionChanged += UpdateSelection;
        RegisterContextMenuActions(editorContextMenuService);
        EditorContextMenu.Use(editorContextMenuService);

        EditorContextMenu.Opened += (_, _) => {
            _contextMenuTarget = _selectionService.Target;
            UpdateTargetVisual(true);
        };

        EditorContextMenu.Closed += (_, _) => {
            UpdateTargetVisual(false);

            if (ReferenceEquals(_selectionService.Target, _contextMenuTarget)) {
                _selectionService.SetTarget(null);
            }

            _contextMenuTarget = null;
        };

        NodeCanvas.AddHandler(PointerPressedEvent, OnEditorPointerPressed, RoutingStrategies.Tunnel);
        NodeCanvas.AddHandler(PointerMovedEvent, (_, e) => UpdateConnectionHover(e), RoutingStrategies.Tunnel);
        _nodeGroupService.GroupAdded += AddGroup;
        _nodeGroupService.GroupChanged += OnGroupChanged;
        _nodeGroupService.GroupRemoved += RemoveGroup;

        if (stagedLoad) {
            BeginStagedLoad();
        } else {
            foreach (var node in _nodeService.Nodes) {
                AddNode(node);
            }

            foreach (var connection in _nodeConnectionService.Connections) {
                AddConnectionPath(connection);
            }

            foreach (var group in _nodeGroupService.Groups) {
                AddGroup(group);
            }
        }

        _nodeService.OnNodeAdded += OnNodeAdded;
        _nodeService.OnNodeRemoved += OnNodeRemoved;
        _nodeService.OnNodeChanged += OnNodeChanged;
        _nodeConnectionService.OnConnectionAdded += OnConnectionAdded;
        _nodeConnectionService.OnConnectionRemoved += OnConnectionRemoved;
        _nodeConnectionService.OnConnectionChanged += OnConnectionChanged;
        UpdateEmptyPlanAction();
    }

    private void ApplySettings() {
        SetGridAppearance(_settingsService.GridStrength, _settingsService.ShowMajorGridLines);
        SetGridVisible(_settingsService.ShowGrid);
        SetSnapToGrid(_settingsService.SnapToGrid);
        ShowPosition(_settingsService.ShowPosition);
        ShowCells(_settingsService.ShowCells);
        ZoomStrip.ShowCoordinates(_settingsService.ShowPosition && _settingsService.ShowCells);

        if (_connectionStyle != _settingsService.ConnectionStyle) {
            SetConnectionStyle(_settingsService.ConnectionStyle);
        }

        if (_connectionColorMode != _settingsService.ConnectionColorMode) {
            SetConnectionColorMode(_settingsService.ConnectionColorMode);
        }

        if (_connectionBundling != _settingsService.ConnectionBundling) {
            SetConnectionBundling(_settingsService.ConnectionBundling);
        }
    }

    public void SetGridAppearance(double strength, bool showMajorLines) {
        NodeViewport.GridStrength = strength;
        NodeViewport.ShowMajorGridLines = showMajorLines;
    }

    public void SetGridVisible(bool value) {
        NodeViewport.IsGridVisible = value;
        ZoomStrip.ShowGrid(value);
    }

    public void FitToContent() {
        if (_nodeService.Nodes.Count == 0) {
            return;
        }

        var bounds = _nodeService.Nodes
            .Select(node => new Rect(new Point(node.Position.X, node.Position.Y), NodeLayout.GetSize(node)))
            .Aggregate((union, rect) => union.Union(rect));

        NodeViewport.FitTo(bounds, FitPadding);
    }

    public void SetSnapToGrid(bool value) => _snapToGrid = value;

    public void ShowPosition(bool value) => Readout.ShowPosition(value);

    public void ShowCells(bool value) => Readout.ShowCells(value);

    public void SetConnectionStyle(ConnectionStyle style) {
        _connectionStyle = style;
        RedrawConnections();
    }

    public void SetConnectionBundling(ConnectionBundling bundling) {
        _connectionBundling = bundling;
        RedrawConnections();
    }

    public void SetConnectionColorMode(ConnectionColorMode mode) {
        _connectionColorMode = mode;

        foreach (var view in _nodeViews.Values) {
            view.ColorMode = mode;
        }

        RedrawConnections();
    }

    public void RefreshIcons() {
        foreach (var view in _nodeViews.Values) view.Rebuild();
        RedrawConnections();
    }

    public void SetViewport(FactoryPlanner.Persistence.PlanViewportState viewport) {
        NodeViewport.SetViewport(viewport.PanX, viewport.PanY, viewport.Zoom);
    }

    internal FactoryPlanner.Persistence.PlanViewportState GetViewport() => new() {
        PlanId = _planSession.Plan.Id,
        PanX = NodeViewport.PanOffset.X,
        PanY = NodeViewport.PanOffset.Y,
        Zoom = NodeViewport.Zoom
    };

    internal Point? GetViewportOrigin(Visual relativeTo) =>
        NodeViewport.IsArrangeValid && NodeViewport.Bounds.Width > 0
            ? NodeViewport.TranslatePoint(default, relativeTo)
            : null;

    public void Dispose() {
        _disposed = true;
        DetachPortDiagnostics();
        _calculation?.Dispose();
        CalculationFeedbackChanged = null;
        ApplyCalculation(null);
        _settingsService.PreferencesChanged -= ApplySettings;
        CompleteRecipePicker(null);
        _selectionService.SelectionChanged -= UpdateSelection;
        _nodeGroupService.GroupAdded -= AddGroup;
        _nodeGroupService.GroupChanged -= OnGroupChanged;
        _nodeGroupService.GroupRemoved -= RemoveGroup;
        _nodeService.OnNodeAdded -= OnNodeAdded;
        _nodeService.OnNodeRemoved -= OnNodeRemoved;
        _nodeService.OnNodeChanged -= OnNodeChanged;
        _nodeConnectionService.OnConnectionAdded -= OnConnectionAdded;
        _nodeConnectionService.OnConnectionRemoved -= OnConnectionRemoved;
        _nodeConnectionService.OnConnectionChanged -= OnConnectionChanged;

        ContentChanged = null;
        ViewportChanged = null;
    }

    private void OnNodeAdded(Node node) {
        AddNode(node);
        ScheduleConnectionRouting();
        MarkDirty();
    }

    private void OnNodeRemoved(Node node) {
        RemoveNode(node);
        ScheduleConnectionRouting();
        MarkDirty();
    }

    private void OnConnectionAdded(NodeConnection connection) {
        AddConnectionPath(connection);
        MarkDirty();
    }

    private void OnConnectionRemoved(NodeConnection connection) {
        if (connection == _selectedConnection) {
            SelectConnection(null);
        }

        RemoveConnectionPath(connection);
        MarkDirty();
    }

    // Raised when an undo or redo changes a node in place: its view, wires and group frame follow the model.
    private void OnNodeChanged(Node node) {
        if (!_nodeViews.TryGetValue(node, out var view)) {
            return;
        }

        Canvas.SetLeft(view, node.Position.X);
        Canvas.SetTop(view, node.Position.Y);
        PrunePortPositions();
        RefreshNodeView(node);
        UpdateGroupBounds(_nodeGroupService.GetGroup(node));
        ScheduleConnectionRouting();
        MarkDirty();
    }

    private void OnConnectionChanged(NodeConnection connection) {
        if (!_paths.ContainsKey(connection)) {
            return;
        }

        if (connection == _selectedConnection) {
            SelectConnection(connection);
        }

        RedrawConnections();
        MarkDirty(PlanChangeKind.Layout);
    }

    private void PrunePortPositions() {
        var live = _nodeService.Nodes.SelectMany(node => node.InputPorts.Cast<IPort>().Concat(node.OutputPorts)).ToHashSet();

        foreach (var port in _portPositions.Keys.Where(port => !live.Contains(port)).ToList()) {
            _portPositions.Remove(port);
        }
    }

    private void MarkDirty() => MarkDirty(PlanChangeKind.Content);

    private void MarkDirty(PlanChangeKind change) {
        UpdateEmptyPlanAction();
        UpdateGraphFrames();
        if (_planSession.History.IsReplaying) {
            // The session settles its state and broadcasts the command's change once the replay ends.
            ContentChanged?.Invoke();
            return;
        }

        if (_isNodeMoveInProgress) {
            // A move drag lands thousands of position-dirty marks; the header, sidebar and
            // calculation surfaces refresh on a single flush when the drag completes instead.
            _planSession.MarkDirtyStateOnly();
            _pendingContentChanged = true;
            if (change == PlanChangeKind.Content) {
                _pendingChangeKind = PlanChangeKind.Content;
            }
            return;
        }

        _planSession.MarkDirty(change);
        ContentChanged?.Invoke();
    }

    private void BeginNodeMove() {
        if (!_isNodeMoveInProgress) PerfOverlay.DragStarted(() => _routingPending);
        PerfOverlay.DragMoved();
        _isNodeMoveInProgress = true;
    }

    private void CompleteNodeMove() {
        if (!_isNodeMoveInProgress) return;
        PerfOverlay.DragCompleted();
        _isNodeMoveInProgress = false;
        RecordNodeMoves();
        if (_pendingContentChanged) {
            _pendingContentChanged = false;
            var change = _pendingChangeKind;
            _pendingChangeKind = PlanChangeKind.Layout;
            MarkDirty(change);
        }
    }

    private void RecordNodeMoves() {
        using var batch = History.BeginBatch();

        foreach (var (node, origin) in _moveOrigins) {
            if (!node.Position.Equals(origin) && _nodeViews.ContainsKey(node)) {
                History.Record(NodeValueCommands.Move(_nodeService, node, origin, node.Position));
            }
        }

        _moveOrigins.Clear();
    }

    private void AddNode(Node node) {
        _recipes.Resolve(node);

        var view = new NodeView {
            RateUnit = _recipes.RateUnit,
            ColorMode = _connectionColorMode,
            Node = node,
            OnRecipeRequested = () => EditNode(node),
            OnMachineRequested = () => ShowMachineMenu((RecipeNode)node),
            OnSetupRequested = () => ShowMachineSetup((RecipeNode)node),
            OnPortPositionUpdated = (port, position) => UpdatePortPosition(node, port, position),
            OnActivated = modifiers => ActivateNode(node, modifiers),
            OnDragged = (view, position) => {
                if (_isDrawingConnection) {
                    return;
                }

                MoveNode(node, view, new Position(position.X, position.Y));
            },
            OnDragCompleted = CompleteNodeMove,
            OnPortPressed = StartDrawingConnection,
            OnPortHoverChanged = HandlePortHover,
            OnMachineCountChanged = previous => RecordMachineCount(node, previous),
            OnBoundaryRateChanged = (previous, rate) => SetBoundaryRate(node, previous, rate)
        };

        view.CanChangeMachine = node is RecipeNode recipeNode && _recipes.CanChangeMachine(recipeNode);
        UpdateMachineSetup(node, view);
        AddCanvasChild(view);
        _nodeViews.Add(node, view);
        // Until a result arrives the view only needs the mode to show the right count control.
        view.SetCalculation(_planSession.Plan.Settings.Mode, null, []);

        SetNodePosition(node, view, node.Position);
    }

    private void RecordMachineCount(Node node, decimal previous) {
        if (node is RecipeNode recipe) {
            History.Record(NodeValueCommands.SetMachineCount(_nodeService, recipe, previous, recipe.MachineCount));
        }

        MarkDirty();
    }

    private void ActivateNode(Node node, KeyModifiers modifiers) {
        if (modifiers.HasFlag(KeyModifiers.Control)
            && _selectionService.Selection.All(item => item is Node)
           ) {
            _selectionService.Toggle(node);

            return;
        }

        if (!_selectionService.Selection.Contains(node)) {
            _selectionService.Select(node);
        }
    }

    private async void OnNodeCanvasDoubleTapped(object? sender, TappedEventArgs e) {
        if (_suppressCanvasDoubleTap) {
            e.Handled = true;
            return;
        }
        if (!Equals(e.Source, NodeViewport) && !Equals(e.Source, NodeCanvas)) {
            return;
        }

        var pointerPosition = NodeViewport.ScreenToWorld(e.GetPosition(NodeViewport));

        BoundaryChoice? boundary = null;
        var choice = await PickRecipe(_recipes.Choices, e.GetPosition(this),
            boundaries: [new(true), new(false)], boundaryRequested: selected => boundary = selected);
        if (_disposed) return;
        if (boundary != null) {
            AddBoundary(boundary.IsSupply, position: pointerPosition);
            return;
        }
        if (choice == null) return;

        var node = _recipes.CreateNode(choice, default);
        ApplyNodeDefaults(node);
        var size = NodeLayout.GetSize(node);
        node.Position = ApplyGridSnapping(
            new Position(pointerPosition.X - size.Width / 2, pointerPosition.Y - size.Height / 2)
        );

        History.Execute(new AddNodeCommand(_nodeService, node));
    }

    private async void ChangeRecipe(Node node) {
        if (node is not RecipeNode recipeNode) return;
        if (!_nodeViews.TryGetValue(node, out var view)) return;

        var tile = view.MachineSlot;
        var anchor = tile.TranslatePoint(new Point(tile.Bounds.Width, tile.Bounds.Height / 2), this) ?? default;
        var connections = _nodeConnectionService.Connections;
        var connectedInputs = connections.Where(connection => connection.InputNode == node)
            .Select(connection => ((NodePort)connection.InputPort).ItemId).ToList();
        var connectedOutputs = connections.Where(connection => connection.OutputNode == node)
            .Select(connection => ((NodePort)connection.OutputPort).ItemId).ToList();
        var choices = _recipes.Choices
            .Where(choice => connectedInputs.All(choice.InputItemIds.Contains)
                && connectedOutputs.All(choice.OutputItemIds.Contains))
            .ToList();
        var current = choices.FirstOrDefault(choice =>
            choice.RecipeId == recipeNode.RecipeId && choice.MachineId == recipeNode.MachineId);
        if (await PickRecipe(choices, anchor, "Change recipe", $"Current: {node.Label}", current: current) is not { } choice
            || _disposed || !_nodeViews.ContainsKey(node)) {
            return;
        }

        if (recipeNode.RecipeId == choice.RecipeId && recipeNode.MachineId == choice.MachineId) return;

        NodeDefinitionCommand.Record(History, _nodeService, _nodeConnectionService, _recipes, recipeNode,
            () => DropRemovedPorts(_recipes.ChangeRecipe(recipeNode, choice)));

        RefreshNodeView(node);

        if (_nodeGroupService.GetGroup(node) is { } group) {
            UpdateGroupBounds(group);
        }

        MarkDirty();
    }

    private void DropRemovedPorts(IReadOnlyList<IPort> removed) {
        var removedPorts = removed.ToHashSet();

        foreach (var port in removedPorts) {
            _portPositions.Remove(port);
        }

        var staleConnections = _nodeConnectionService.Connections
            .Where(connection => removedPorts.Contains(connection.InputPort) || removedPorts.Contains(connection.OutputPort))
            .ToList();

        foreach (var connection in staleConnections) {
            _nodeConnectionService.RemoveConnection(connection);
        }
    }

    private void RefreshNodeView(Node node) {
        if (!_nodeViews.TryGetValue(node, out var view)) {
            return;
        }

        view.CanChangeMachine = node is RecipeNode recipeNode && _recipes.CanChangeMachine(recipeNode);
        UpdateMachineSetup(node, view);
        view.Rebuild();

        // A rebuilt node can shift in size and re-anchor its ports, so its wire geometry and the
        // routing obstacles derived from it are stale. Redrawing the touching wires here ignores
        // obstacles and renders straight lines, so routed styles rerun the router instead; the sweep
        // covers the node's extent and every wire that still routes through it.
        if (_connectionStyle == ConnectionStyle.AutoRoutedOrthogonal) {
            ScheduleConnectionRouting(node, node.Position);

            RefreshHighlights();
            return;
        }

        foreach (var (connection, path) in _paths.Where(pair => pair.Key.InputNode == node || pair.Key.OutputNode == node)) {
            UpdateConnection(connection, path);
        }

        RefreshHighlights();
    }

    private void MoveNode(Node node, NodeView view, Position requestedPosition) {
        BeginNodeMove();
        var position = ApplyGridSnapping(requestedPosition);

        if (!_selectionService.SelectedNodes.Contains(node)) {
            if (node.Position.X == position.X && node.Position.Y == position.Y) {
                return;
            }

            SetNodePosition(node, view, position);
            UpdateGroupBounds(_nodeGroupService.GetGroup(node));
            // Positions leave the calculation inputs untouched: the coordinator skips layout marks.
            MarkDirty(PlanChangeKind.Layout);

            return;
        }

        var offset = new Position(position.X - node.Position.X, position.Y - node.Position.Y);

        if (offset.X == 0 && offset.Y == 0) {
            return;
        }

        var affectedGroups = new HashSet<NodeGroup>();

        foreach (var selectedNode in _selectionService.SelectedNodes) {
            if (!_nodeViews.TryGetValue(selectedNode, out var selectedView)) {
                continue;
            }

            SetNodePosition(
                selectedNode,
                selectedView,
                new Position(selectedNode.Position.X + offset.X, selectedNode.Position.Y + offset.Y)
            );

            if (_nodeGroupService.GetGroup(selectedNode) is { } group) {
                affectedGroups.Add(group);
            }
        }

        foreach (var group in affectedGroups) {
            UpdateGroupBounds(group);
        }

        MarkDirty(PlanChangeKind.Layout);
    }

    private Position ApplyGridSnapping(Position requestedPosition) {
        return _snapToGrid
            ? new Position(
                Math.Round(requestedPosition.X / GridSpacing) * GridSpacing,
                Math.Round(requestedPosition.Y / GridSpacing) * GridSpacing
            )
            : requestedPosition;
    }

    private void MoveGroup(GroupView view, Point requestedPosition) {
        BeginNodeMove();
        var requestedOffset = requestedPosition - view.DragStartPosition;

        var offsetFromStart = _snapToGrid
            ? new Vector(
                Math.Round(requestedOffset.X / GridSpacing) * GridSpacing,
                Math.Round(requestedOffset.Y / GridSpacing) * GridSpacing
            )
            : requestedOffset;

        var position = view.DragStartPosition + offsetFromStart;
        var offset = position - new Point(Canvas.GetLeft(view), Canvas.GetTop(view));

        if (offset.X == 0 && offset.Y == 0) {
            return;
        }

        foreach (var node in view.Group.Nodes) {
            if (_nodeViews.TryGetValue(node, out var nodeView)) {
                SetNodePosition(node, nodeView, new Position(node.Position.X + offset.X, node.Position.Y + offset.Y));
            }
        }

        UpdateGroupBounds(view.Group);
        MarkDirty(PlanChangeKind.Layout);
    }

    private void SetNodePosition(Node node, NodeView view, Position position) {
        var from = node.Position;

        if (_isNodeMoveInProgress) {
            _moveOrigins.TryAdd(node, from);
        }

        node.Position = position;

        Canvas.SetLeft(view, position.X);
        Canvas.SetTop(view, position.Y);
        if (_connectionStyle == ConnectionStyle.AutoRoutedOrthogonal) ScheduleConnectionRouting(node, from);
    }

    private Position GetAnchoredNodePosition(Point pointerPosition, Point anchorOffset) {
        var anchor = _snapToGrid
            ? new Point(
                Math.Round(pointerPosition.X / GridSpacing) * GridSpacing,
                Math.Round(pointerPosition.Y / GridSpacing) * GridSpacing
            )
            : pointerPosition;

        return new Position(anchor.X - anchorOffset.X, anchor.Y - anchorOffset.Y);
    }

    private void OnNodeCanvasPointerPressed(object? sender, PointerPressedEventArgs e) {
        var pointerPoint = e.GetCurrentPoint(NodeViewport);

        if (
            _isDrawingConnection
            || !IsSelectionBackground(e)
            || pointerPoint.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed
        ) {
            return;
        }

        _isSelecting = true;
        _selectionStart = NodeViewport.ScreenToWorld(pointerPoint.Position);

        _selectionBaseline = e.KeyModifiers.HasFlag(KeyModifiers.Control)
            ? [.. _selectionService.SelectedNodes]
            : [];

        SelectionArea.IsVisible = true;
        UpdateDragSelection(_selectionStart);
        e.Pointer.Capture(NodeCanvas);
        e.Handled = true;
    }

    private bool IsSelectionBackground(PointerPressedEventArgs e) {
        if (Equals(e.Source, NodeCanvas)) return true;
        if (CalculationIssueBadge.ContainsSource(e.Source) || e.Source is not Visual source) return false;
        if (source is NodePortView || source.FindAncestorOfType<NodePortView>() != null) return false;
        var node = source as NodeView ?? source.FindAncestorOfType<NodeView>();
        return node != null && !node.ContainsBody(e.GetPosition(node));
    }

    private void OnEditorPointerPressed(object? sender, PointerPressedEventArgs e) {
        if (CalculationIssueBadge.ContainsSource(e.Source)) return;
        _contextBoundaryPort = _hoveredPort;
        ClearConnectionHover();
        if (e.Source is ConnectionWaypointHandle) return;
        Focus();
        if (HandleConnectionPointerPressed(e)) return;

        var pointerPoint = e.GetCurrentPoint(NodeCanvas);

        if (
            pointerPoint.Properties.PointerUpdateKind != PointerUpdateKind.RightButtonPressed
            || e.KeyModifiers.HasFlag(KeyModifiers.Control)
        ) {
            return;
        }

        if (e.Source is not Visual source) {
            _selectionService.SetTarget(null);

            return;
        }

        var nodeView = source as NodeView ?? source.FindAncestorOfType<NodeView>();

        if (nodeView != null) {
            _selectionService.SetTarget(nodeView.Node);

            return;
        }

        var groupView = source as GroupView ?? source.FindAncestorOfType<GroupView>();
        _selectionService.SetTarget(groupView?.Group);
    }

    private void UpdateDragSelection(Point selectionEnd) {
        var left = Math.Min(_selectionStart.X, selectionEnd.X);
        var top = Math.Min(_selectionStart.Y, selectionEnd.Y);
        var right = Math.Max(_selectionStart.X, selectionEnd.X);
        var bottom = Math.Max(_selectionStart.Y, selectionEnd.Y);

        Canvas.SetLeft(SelectionArea, left);
        Canvas.SetTop(SelectionArea, top);
        SelectionArea.Width = right - left;
        SelectionArea.Height = bottom - top;

        _selectionService.Select(
            new Position(_selectionStart.X, _selectionStart.Y),
            new Position(selectionEnd.X, selectionEnd.Y),
            _nodeViews.Select(pair => {
                var body = NodeLayout.GetBodyBounds(pair.Key);

                return new NodeSelectionBounds(pair.Key,
                    new Position(pair.Key.Position.X + body.X, pair.Key.Position.Y + body.Y), body.Width, body.Height);
            }),
            _selectionBaseline
        );
    }

    private void UpdateSelection(IReadOnlyList<IEditorItem> selectedItems) {
        var selection = selectedItems.ToHashSet();

        foreach (var (node, view) in _nodeViews) {
            view.IsSelected = selection.Contains(node);
        }

        foreach (var (group, view) in _groupViews) {
            view.IsSelected = selection.Contains(group);
        }

        RefreshHighlights();
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);

        if (_recipePicker != null) {
            // Marking a TextBox key press handled stops Avalonia from raising the text input for it.
            if (e.Source is not TextBox) e.Handled = true;
            return;
        }

        if (e.Handled || e.Source is TextBox or ConnectionWaypointHandle) {
            return;
        }

        switch (_settingsService.Keybindings.Resolve(e.Key, e.KeyModifiers)) {
            case KeyAction.Undo:
                Undo();
                e.Handled = true;

                break;
            case KeyAction.Redo:
                Redo();
                e.Handled = true;

                break;
            case KeyAction.RotateNodes when _selectionService.SelectedNodes.Count > 0:
                RotateNodes(_selectionService.SelectedNodes);
                e.Handled = true;

                break;
            case KeyAction.FlipNodes when _selectionService.SelectedNodes.Count > 0:
                FlipNodes(_selectionService.SelectedNodes);
                e.Handled = true;

                break;
            case KeyAction.MirrorNodes when _selectionService.SelectedNodes.Count > 0:
                MirrorNodes(_selectionService.SelectedNodes);
                e.Handled = true;

                break;
            case KeyAction.DeleteNodes when RemoveNodes(_selectionService.SelectedNodes):
                e.Handled = true;

                break;
            case KeyAction.GroupNodes:
                CreateGroupFromSelection();
                e.Handled = true;

                break;
            case KeyAction.FitToContent:
                FitToContent();
                e.Handled = true;

                break;
        }
    }

    public bool CanUndo => History.CanUndo;

    public bool CanRedo => History.CanRedo;

    public void Undo() => Replay(_planSession.Undo);

    public void Redo() => Replay(_planSession.Redo);

    // A drag or a half-drawn wire is mid-gesture; replaying under it would corrupt both.
    private void Replay(Func<bool> replay) {
        if (_isNodeMoveInProgress || _isDrawingConnection || _recipePicker != null) {
            return;
        }

        replay();
    }

    private void RotateNodes(IEnumerable<Node> nodes) => ChangeOrientation(nodes, Rotate);

    // A flip is the same 180-degree turn as two rotations, applied as one undoable step.
    private void FlipNodes(IEnumerable<Node> nodes) => ChangeOrientation(nodes, before => Rotate(Rotate(before)));

    private static NodeOrientation Rotate(NodeOrientation orientation) => orientation switch {
        NodeOrientation.Horizontal => NodeOrientation.Vertical,
        NodeOrientation.Vertical => NodeOrientation.Left,
        NodeOrientation.Left => NodeOrientation.Up,
        NodeOrientation.Up => NodeOrientation.Horizontal,
        _ => throw new ArgumentOutOfRangeException(nameof(orientation))
    };

    private void ChangeOrientation(IEnumerable<Node> nodes, Func<NodeOrientation, NodeOrientation> transform) {
        var affectedGroups = new HashSet<NodeGroup>();
        using var batch = History.BeginBatch();

        foreach (var node in nodes.Distinct().ToList()) {
            if (!_nodeViews.ContainsKey(node)) {
                continue;
            }

            var before = node.Orientation;
            node.Orientation = transform(before);
            History.Record(NodeValueCommands.Rotate(_nodeService, node, before, node.Orientation));
            RefreshNodeView(node);

            if (_nodeGroupService.GetGroup(node) is { } group) {
                affectedGroups.Add(group);
            }
        }

        foreach (var group in affectedGroups) {
            UpdateGroupBounds(group);
        }

        MarkDirty(PlanChangeKind.Layout);
    }

    private void MirrorNodes(IEnumerable<Node> nodes) {
        using var batch = History.BeginBatch();

        foreach (var node in nodes.Distinct().ToList()) {
            if (!_nodeViews.ContainsKey(node)) {
                continue;
            }

            var before = node.Mirrored;
            node.Mirrored = !before;
            History.Record(NodeValueCommands.Mirror(_nodeService, node, before, node.Mirrored));
            RefreshNodeView(node);
        }

        MarkDirty(PlanChangeKind.Layout);
    }

    private void ApplyNodeDefaults(Node node) {
        node.Orientation = _settingsService.DefaultNodeOrientation;
        node.Mirrored = _settingsService.DefaultNodeMirror;
    }

    private bool RemoveNodes(IEnumerable<Node> nodes) {
        var command = new RemoveNodesCommand(_nodeService, _nodeConnectionService, _nodeGroupService, nodes);

        if (command.IsEmpty) {
            return false;
        }

        History.Execute(command);

        return true;
    }

    private void RemoveNode(Node node) {
        _pendingNodes.Remove(node);
        _selectionService.Forget(node);
        _nodeGroupService.RemoveFromGroups([node]);

        foreach (var port in node.InputPorts.Cast<IPort>().Concat(node.OutputPorts)) {
            _portPositions.Remove(port);
        }

        if (_nodeViews.Remove(node, out var view)) {
            NodeCanvas.Children.Remove(view);
        }
    }

    private void EditGroups(Action edit) => GroupStateCommand.Record(History, _nodeGroupService, edit);

    private void CreateGroupFromSelection() {
        EditGroups(() => _nodeGroupService.CreateGroup(GetContextActionNodes()));
    }

    private void RemoveSelectionFromGroups() {
        EditGroups(() => _nodeGroupService.RemoveFromGroups(GetContextActionNodes()));
    }

    private void AddSelectionToTargetGroup() {
        if (_selectionService.Target is NodeGroup group) {
            EditGroups(() => _nodeGroupService.AddToGroup(group, _selectionService.SelectedNodes));
        }
    }

    private void SetTargetGroupColor(NodeGroupColor color) {
        if (_selectionService.Target is NodeGroup group) {
            EditGroups(() => _nodeGroupService.SetGroupColor(group, color));
        }
    }

    private void AddGroup(NodeGroup group) {
        var view = new GroupView {
            Group = group,
            OnActivated = () => _selectionService.Select(group),
            OnDragged = MoveGroup,
            OnDragCompleted = CompleteNodeMove,
            OnRenameRequested = name => EditGroups(() => _nodeGroupService.RenameGroup(group, name))
        };

        NodeCanvas.Children.Insert(0, view);
        _groupViews.Add(group, view);
        view.Refresh();
        view.IsSelected = _selectionService.Selection.Contains(group);
        UpdateGroupBounds(group);
        ContentChanged?.Invoke();
    }

    private void OnGroupChanged(NodeGroup group) {
        if (_groupViews.TryGetValue(group, out var view)) {
            view.Refresh();
        }

        UpdateGroupBounds(group);
        ContentChanged?.Invoke();
    }

    private void RemoveGroup(NodeGroup group) {
        _selectionService.Forget(group);

        if (!_groupViews.Remove(group, out var view)) {
            return;
        }

        NodeCanvas.Children.Remove(view);
        ContentChanged?.Invoke();
    }

    private void UpdateGroupBounds(NodeGroup? group) {
        if (group == null || !_groupViews.TryGetValue(group, out var view) || group.Nodes.Count == 0) {
            return;
        }

        var bounds = GetGroupBounds(group);

        Canvas.SetLeft(view, bounds.X);
        Canvas.SetTop(view, bounds.Y);
        view.Width = bounds.Width;
        view.Height = bounds.Height;
    }

    private static Rect GetGroupBounds(NodeGroup group) {
        var left = group.Nodes.Min(node => node.Position.X);
        var top = group.Nodes.Min(node => node.Position.Y);
        var right = group.Nodes.Max(node => node.Position.X + NodeLayout.GetSize(node).Width);
        var bottom = group.Nodes.Max(node => node.Position.Y + NodeLayout.GetSize(node).Height);

        return new Rect(
            left - GroupPadding,
            top - GroupPadding - GroupHeaderHeight,
            right - left + GroupPadding * 2,
            bottom - top + GroupPadding * 2 + GroupHeaderHeight
        );
    }

    private void RegisterContextMenuActions(EditorContextMenuService contextMenuService) {
        contextMenuService.Register(
            new EditorContextMenuAction {
                Header = "_Undo",
                InputGesture = () => _settingsService.Keybindings.GetGesture(KeyAction.Undo),
                IsVisible = () => _selectionService.Target == null,
                IsEnabled = () => CanUndo,
                Execute = Undo
            },
            new EditorContextMenuAction {
                Header = "_Redo",
                InputGesture = () => _settingsService.Keybindings.GetGesture(KeyAction.Redo),
                IsVisible = () => _selectionService.Target == null,
                IsEnabled = () => CanRedo,
                Execute = Redo
            },
            new EditorContextMenuSeparator {
                IsVisible = () => _selectionService.Target == null
            },
            new EditorContextMenuAction {
            Header = "Add production _goal",
                IsVisible = () => _selectionService.Target == null,
                Execute = () => AddBoundary(false)
            },
            new EditorContextMenuAction {
                Header = "Add external _supply",
                IsVisible = () => _selectionService.Target == null,
                Execute = () => AddBoundary(true)
            },
            new EditorContextMenuAction {
            Header = "Set production _goal",
                IsVisible = () => _contextBoundaryPort is IOutputPort output
                    && _nodeService.GetNodeFromPort(output) is RecipeNode,
                Execute = () => AddBoundary(false, _contextBoundaryPort)
            },
            new EditorContextMenuAction {
                Header = "_Remove node",
                InputGesture = () => _settingsService.Keybindings.GetGesture(KeyAction.DeleteNodes),
                IsVisible = () => _selectionService.Target is Node,
                Execute = () => RemoveNodes(GetContextActionNodes())
            },
            new EditorContextMenuAction {
                Header = "Ro_tate node",
                InputGesture = () => _settingsService.Keybindings.GetGesture(KeyAction.RotateNodes),
                IsVisible = () => _selectionService.Target is Node,
                Execute = () => RotateNodes(GetContextActionNodes())
            },
            new EditorContextMenuAction {
                Header = "_Flip node",
                InputGesture = () => _settingsService.Keybindings.GetGesture(KeyAction.FlipNodes),
                IsVisible = () => _selectionService.Target is Node,
                Execute = () => FlipNodes(GetContextActionNodes())
            },
            new EditorContextMenuAction {
                Header = "_Mirror node",
                InputGesture = () => _settingsService.Keybindings.GetGesture(KeyAction.MirrorNodes),
                IsVisible = () => _selectionService.Target is Node,
                Execute = () => MirrorNodes(GetContextActionNodes())
            },
            new EditorContextMenuSeparator {
                IsVisible = () => _selectionService.Target is Node
            },
            new EditorContextMenuAction {
                Header = "Create _group",
                InputGesture = () => _settingsService.Keybindings.GetGesture(KeyAction.GroupNodes),
                IsEnabled = () => GetContextActionNodes().Count > 0,
                Execute = CreateGroupFromSelection
            },
            new EditorContextMenuAction {
                Header = "_Add to group",
                IsVisible = CanAddSelectionToTargetGroup,
                Execute = AddSelectionToTargetGroup
            },
            new EditorContextMenuAction {
                Header = "Remove from _group",
                IsEnabled = () => GetContextActionNodes()
                    .Any(node => _nodeGroupService.GetGroup(node) != null),
                Execute = RemoveSelectionFromGroups
            },
            new EditorContextMenuSeparator {
                IsVisible = () => _selectionService.Target is NodeGroup
            },
            new EditorContextMenuSubmenu {
                Header = "_Color",
                IsVisible = () => _selectionService.Target is NodeGroup,
                Entries = Enum.GetValues<NodeGroupColor>()
                    .Select(CreateGroupColorAction)
                    .ToArray()
            }
        );
    }

    private bool CanAddSelectionToTargetGroup() {
        return _selectionService.Target is NodeGroup targetGroup
               && _selectionService.SelectedNodes
                   .Any(node => _nodeGroupService.GetGroup(node) != targetGroup);
    }

    private EditorContextMenuAction CreateGroupColorAction(NodeGroupColor color) {
        return new EditorContextMenuAction {
            Header = color.ToString(),
            CreateIcon = () => CreateGroupColorPreview(color),
            IsChecked = () => (_selectionService.Target as NodeGroup)?.Color == color,
            ToggleType = MenuItemToggleType.Radio,
            GroupName = "NodeGroupColor",
            Execute = () => SetTargetGroupColor(color)
        };
    }

    private static Control CreateGroupColorPreview(NodeGroupColor color) {
        var preview = new Border {
            Width = 14,
            Height = 14,
            CornerRadius = new CornerRadius(3)
        };

        preview.Classes.Add("node-group-color");
        preview.Classes.Add($"color-{color.ToString().ToLowerInvariant()}");

        return preview;
    }

    private IReadOnlyList<Node> GetContextActionNodes() {
        if (
            _selectionService.Target is Node targetNode
            && !_selectionService.SelectedNodes.Contains(targetNode)
        ) {
            return [targetNode];
        }

        return _selectionService.SelectedNodes;
    }

    private void UpdateTargetVisual(bool isVisible) {
        foreach (var (node, view) in _nodeViews) {
            view.IsTargeted = isVisible && ReferenceEquals(_selectionService.Target, node);
        }

        foreach (var (group, view) in _groupViews) {
            view.IsTargeted = isVisible && ReferenceEquals(_selectionService.Target, group);
        }
    }

    private void AddCanvasChild(Control child) {
        NodeCanvas.Children.Insert(NodeCanvas.Children.IndexOf(SelectionArea), child);
    }

    private void UpdatePortPosition(Node owner, IPort port, Point position) {
        var isKnown = _portPositions.TryGetValue(port, out var anchor);
        _portPositions[port] = new PortAnchor(owner, position, owner.Position);
        if (isKnown && anchor.Measured == position) {
            return;
        }
        // A port carried along by its node's move was already routed from the carried anchor.
        if (isKnown && _connectionStyle == ConnectionStyle.AutoRoutedOrthogonal && IsSamePoint(anchor.Current, position)) {
            return;
        }

        UpdateConnections(owner, port);
    }

    // Layout rounding can shift a measured port by a fraction of a pixel from where its node's move carried it.
    private static bool IsSamePoint(Point a, Point b) => Math.Abs(a.X - b.X) < 1 && Math.Abs(a.Y - b.Y) < 1;

    private ConnectionPathView CreatePath() {
        var path = new ConnectionPathView();
        AddCanvasChild(path);

        return path;
    }

    private void AddConnectionPath(NodeConnection connection) {
        var path = CreatePath();
        _paths.Add(connection, path);
        UpdateConnection(connection, path);
        RefreshPortConnectionState(connection);
        ScheduleConnectionRouting();
        RefreshHighlights();
    }

    private void RemoveConnectionPath(NodeConnection connection) {
        _pendingConnections.Remove(connection);
        if (_connectionIssues.Remove(connection, out var badge)) {
            badge.SetDiagnostics([]);
            NodeCanvas.Children.Remove(badge);
        }
        if (_selectedConnection == connection) SelectConnection(null);
        if (_paths.Remove(connection, out var path)) {
            NodeCanvas.Children.Remove(path);
            RefreshPortConnectionState(connection);
            ScheduleConnectionRouting();
            RefreshHighlights();
        }
    }

    private void RefreshPortConnectionState(NodeConnection connection) {
        RefreshPortConnectionState(connection.OutputNode, connection.OutputPort);
        RefreshPortConnectionState(connection.InputNode, connection.InputPort);
    }

    private void RefreshPortConnectionState(Node node, IPort port) {
        if (_nodeViews.TryGetValue(node, out var view)) {
            view.SetPortConnected(port, _paths.Keys.Any(x => x.OutputPort == port || x.InputPort == port));
        }
    }

    private void UpdateConnections(Node owner, IPort port) {
        if (_connectionStyle == ConnectionStyle.AutoRoutedOrthogonal) {
            // A port that moves because its node is being dragged is already covered by the partial
            // pass the move scheduled; escalating to a full pass here is what made every drag tick
            // reroute every wire (bench: one full escalation per port and tick). Port changes without
            // a pending move stay on the full pass, which is the only safe fallback for them.
            if (_movedNodes.Contains(owner)) return;
            ScheduleConnectionRouting();
            return;
        }
        var affectedPaths = _paths.Where(x => x.Key.InputNode.InputPorts.Contains(port) || x.Key.OutputNode.OutputPorts.Contains(port));

        foreach (var (connection, path) in affectedPaths) {
            UpdateConnection(connection, path);
        }
    }

    private void UpdateConnection(NodeConnection connection, ConnectionPathView path,
        IReadOnlyList<Rect>? obstacles = null, IReadOnlyList<OccupiedRoute>? occupiedRoutes = null) {
        var updateStarted = Stopwatch.GetTimestamp();
        try {
            var start = GetPortPosition(connection.OutputPort);
            var end = GetPortPosition(connection.InputPort);

            if (start == null || end == null) {
                return;
            }

            var accentStarted = Stopwatch.GetTimestamp();
            try {
                path.Accent = ConnectionColors.For(connection.OutputPort, _connectionColorMode);
            } finally {
                RoutingPerf.RecordAccent((Stopwatch.GetTimestamp() - accentStarted) * 1_000_000 / Stopwatch.Frequency);
            }
            path.Draw(
                start.Value,
                PortSideExtensions.OutputSide(connection.OutputNode.Orientation),
                end.Value,
                PortSideExtensions.InputSide(connection.InputNode.Orientation),
                _connectionStyle,
                connection.Waypoints.Select(position => new Point(position.X, position.Y)).ToArray(),
                obstacles,
                occupiedRoutes,
                NetOf(connection)
            );
            PositionConnectionIssue(connection, path);
        } finally {
            RoutingPerf.RecordUpdate((Stopwatch.GetTimestamp() - updateStarted) * 1_000_000 / Stopwatch.Frequency);
        }
    }

    private Point? GetPortPosition(IPort port) {
        return _portPositions.TryGetValue(port, out var anchor) ? anchor.Current : null;
    }

    // A port position as layout last measured it, with its owner's position at that time. Until layout
    // re-measures it, the port follows its owner, so routing right after a move sees where the port is going.
    private readonly record struct PortAnchor(Node Owner, Point Measured, Position MeasuredAt) {
        public Point Current => new(Measured.X + Owner.Position.X - MeasuredAt.X, Measured.Y + Owner.Position.Y - MeasuredAt.Y);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        if (_isSelecting) {
            UpdateDragSelection(NodeViewport.ScreenToWorld(e.GetPosition(NodeViewport)));
            _isSelecting = false;
            _selectionBaseline = [];
            SelectionArea.IsVisible = false;
            e.Pointer.Capture(null);
            e.Handled = true;

            return;
        }

        e.Pointer.Capture(null);
        _targetPosition = NodeViewport.ScreenToWorld(e.GetPosition(NodeViewport));

        EndDrawingConnection();
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        var pointerPosition = NodeViewport.ScreenToWorld(e.GetPosition(NodeViewport));
        Readout.UpdatePosition(pointerPosition.X, pointerPosition.Y);

        if (_isSelecting) {
            UpdateDragSelection(pointerPosition);
            e.Handled = true;

            return;
        }

        if (!_isDrawingConnection || _draggingPath == null || _sourcePort == null) {
            return;
        }

        switch (_sourcePort) {
            case IInputPort inputPort:
                var inputSide = PortSideExtensions.InputSide(_nodeService.GetNodeFromPort(inputPort)!.Orientation);
                _draggingPath.Draw(pointerPosition, inputSide.Opposite(), _portPositions[inputPort].Current, inputSide, _connectionStyle);

                break;
            case IOutputPort outputPort:
                var outputSide = PortSideExtensions.OutputSide(_nodeService.GetNodeFromPort(outputPort)!.Orientation);
                _draggingPath.Draw(_portPositions[outputPort].Current, outputSide, pointerPosition, outputSide.Opposite(), _connectionStyle);

                break;
            default:
                throw new InvalidOperationException("Invalid state");
        }
    }

    private void SetPortTarget(IPort port, bool isHovered) {
        if (!_isDrawingConnection) {
            return;
        }

        if (isHovered) {
            SetPortPending(_targetPort, false);
            _targetPort = port;
            SetPortPending(port, CanConnectToSource(port));
        } else if (_targetPort == port) {
            SetPortPending(port, false);
            _targetPort = null;
        }
    }

    private bool CanConnectToSource(IPort target) {
        return (_sourcePort, target) switch {
            (IInputPort input, IOutputPort output) => _nodeConnectionService.CanConnect(output, input),
            (IOutputPort output, IInputPort input) => _nodeConnectionService.CanConnect(output, input),
            _ => false
        };
    }

    private void SetPortPending(IPort? port, bool isPending) {
        if (port == null) {
            return;
        }
        foreach (var view in _nodeViews.Values) {
            view.SetPortPending(port, isPending || port == _sourcePort);
        }
    }

    private void StartDrawingConnection(IPort port) {
        if (_isDrawingConnection) {
            return;
        }

        _isDrawingConnection = true;
        _draggingPath = CreatePath();
        _sourcePort = port;
        SetPortPending(port, true);
    }

    private void EndDrawingConnection() {
        if (!_isDrawingConnection) {
            return;
        }

        var opensPicker = _sourcePort is NodePort { ItemId: not null } && _targetPort == null && _targetPosition != null;
        if (_draggingPath != null && !opensPicker) {
            NodeCanvas.Children.Remove(_draggingPath);
        }

        switch (_sourcePort) {
            case IInputPort inputPort when _targetPort is IOutputPort targetOutput && CanConnectToSource(targetOutput):
                UpdateConnection(targetOutput, inputPort);

                break;
            case IOutputPort outputPort when _targetPort is IInputPort targetInput && CanConnectToSource(targetInput):
                UpdateConnection(outputPort, targetInput);

                break;
            case IInputPort or IOutputPort when _targetPort == null && _targetPosition != null:
                CreateConnectedNode(_sourcePort, _targetPosition.Value);

                break;
            default:
                Console.WriteLine("Invalid connection");

                break;
        }

        var source = _sourcePort;
        _sourcePort = null;
        if (!opensPicker) SetPortPending(source, false);
        SetPortPending(_targetPort, false);
        _targetPort = null;
        _draggingPath = null;
        _targetPosition = null;
        _isDrawingConnection = false;
        RefreshHighlights();
    }

    private async void CreateConnectedNode(IPort source, Point dropPosition) {
        if (source is not NodePort { ItemId: { } itemId } sourcePort) {
            return;
        }

        var sourceIsInput = source is IInputPort;

        var choices = _recipes.Choices
            .Where(choice => (sourceIsInput ? choice.OutputItemIds : choice.InputItemIds).Contains(itemId))
            .ToList();

        var pendingPath = _draggingPath;
        var createBoundary = false;
        var sourceNode = sourceIsInput
            ? _nodeService.GetNodeFromPort((IInputPort)source)
            : _nodeService.GetNodeFromPort((IOutputPort)source);
        RecipeChoice? selected;
        try {
            var anchor = NodeCanvas.TranslatePoint(dropPosition, this) ?? default;
            var itemName = ((NodePort)source).Name;
            selected = await PickRecipe(choices, anchor, context: $"{(sourceIsInput ? "Produces" : "Uses")} {itemName}",
                boundaries: sourceNode is RecipeNode ? [new(sourceIsInput)] : [],
                boundaryRequested: _ => createBoundary = true);
        } finally {
            if (pendingPath != null) NodeCanvas.Children.Remove(pendingPath);
            SetPortPending(source, false);
        }
        if (_disposed) return;
        var currentSourceNode = sourceIsInput
            ? _nodeService.GetNodeFromPort((IInputPort)source)
            : _nodeService.GetNodeFromPort((IOutputPort)source);
        if (sourceNode == null || !ReferenceEquals(sourceNode, currentSourceNode) || sourcePort.ItemId != itemId) return;
        if (createBoundary) {
            AddBoundary(sourceIsInput, source, dropPosition);
            return;
        }
        if (selected is not { } choice) return;

        var node = _recipes.CreateNode(choice, default);
        ApplyNodeDefaults(node);

        var newPort = (sourceIsInput ? node.OutputPorts.Cast<NodePort>() : node.InputPorts.Cast<NodePort>())
            .First(port => port.ItemId == itemId);

        if (!BoundaryConnections.CanAdd(
                sourceIsInput ? node : sourceNode, sourceIsInput ? sourceNode : node)) return;

        node.Position = GetAnchoredNodePosition(dropPosition, NodeLayout.GetPortAnchorOffset(node, newPort));

        using var batch = History.BeginBatch();
        History.Execute(new AddNodeCommand(_nodeService, node));
        AddRecordedConnection(
            source is IInputPort inputPort
                ? new NodeConnection(node, (IOutputPort)newPort, sourceNode, inputPort)
                : new NodeConnection(sourceNode, (IOutputPort)source, node, (IInputPort)newPort)
        );
    }

    private void AddRecordedConnection(NodeConnection connection) {
        if (_nodeConnectionService.AddConnection(connection)) {
            History.Record(new AddConnectionCommand(_nodeConnectionService, connection));
        }
    }

    private void UpdateConnection(IOutputPort outputPort, IInputPort inputPort) {
        var existingConnection = _nodeConnectionService.GetConnection(outputPort, inputPort);

        if (existingConnection != null) {
            History.Execute(new RemoveConnectionCommand(_nodeConnectionService, existingConnection));
            return;
        }

        var outputNode = _nodeService.GetNodeFromPort(outputPort);
        var inputNode = _nodeService.GetNodeFromPort(inputPort);

        if (outputNode != null && inputNode != null && _nodeConnectionService.CanConnect(outputPort, inputPort)) {
            AddRecordedConnection(new NodeConnection(outputNode, outputPort, inputNode, inputPort));
        }
    }
}
