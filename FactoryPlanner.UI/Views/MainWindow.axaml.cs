using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Services;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Views;

public partial class MainWindow : Window {
    private const double GroupPadding = 20d;

    // ReSharper disable once PrivateFieldCanBeConvertedToLocalVariable
    private readonly NodeService _nodeService;
    private readonly NodeConnectionService _nodeConnectionService;
    private readonly DragSelectionService _dragSelectionService;
    private readonly NodeGroupService _nodeGroupService;

    private readonly Dictionary<NodeConnection, ConnectionPathView> _paths = [];
    private readonly Dictionary<IPort, Point> _portPositions = [];
    private readonly Dictionary<Node, NodeView> _nodeViews = [];
    private readonly Dictionary<NodeGroup, GroupView> _groupViews = [];

    private ConnectionStyle _connectionStyle;
    private bool _snapToGrid = true;
    private bool _isDrawingConnection;
    private IPort? _sourcePort;
    private IPort? _targetPort;
    private Point? _targetPosition;
    private ConnectionPathView? _draggingPath;
    private bool _isSelecting;
    private Point _selectionStart;
    private IReadOnlyList<Node> _selectionBaseline = [];

    public MainWindow(
        NodeService nodeService,
        NodeConnectionService nodeConnectionService,
        DragSelectionService dragSelectionService,
        NodeGroupService nodeGroupService,
        AppearanceService appearanceService,
        SettingsService settingsService
    ) {
        _nodeService = nodeService;
        _nodeConnectionService = nodeConnectionService;
        _dragSelectionService = dragSelectionService;
        _nodeGroupService = nodeGroupService;

        InitializeComponent();

        MainMenu.ShowGridChanged += showGrid => NodeViewport.IsGridVisible = showGrid;
        MainMenu.SnapToGridChanged += snapToGrid => _snapToGrid = snapToGrid;
        MainMenu.ShowPositionChanged += EditorStatusBar.ShowPosition;
        MainMenu.ShowCellsChanged += EditorStatusBar.ShowCells;
        MainMenu.SetAppearanceMode(appearanceService.CurrentMode);
        MainMenu.SetConnectionStyle(settingsService.ConnectionStyle);
        MainMenu.SetSettingsDirectory(settingsService.SettingsDirectory);
        MainMenu.AppearanceModeChanged += appearanceService.SetMode;
        MainMenu.ConnectionStyleChanged += style => SetConnectionStyle(style, settingsService);
        EditorStatusBar.ZoomOutRequested += NodeViewport.ZoomOut;
        EditorStatusBar.ResetZoomRequested += NodeViewport.ResetZoom;
        EditorStatusBar.ZoomInRequested += NodeViewport.ZoomIn;
        NodeViewport.ZoomChanged += EditorStatusBar.UpdateZoom;
        EditorStatusBar.UpdateZoom(NodeViewport.Zoom);

        _connectionStyle = settingsService.ConnectionStyle;
        _dragSelectionService.SelectionChanged += UpdateSelectedNodes;
        _nodeGroupService.GroupAdded += AddGroup;
        _nodeGroupService.GroupChanged += UpdateGroupBounds;
        _nodeGroupService.GroupRemoved += RemoveGroup;

        foreach (var node in _nodeService.Nodes) {
            AddNode(node);
        }

        foreach (var connection in _nodeConnectionService.Connections) {
            AddConnectionPath(connection);
        }

        foreach (var group in _nodeGroupService.Groups) {
            AddGroup(group);
        }

        nodeService.OnNodeAdded += AddNode;
        nodeConnectionService.OnConnectionAdded += AddConnectionPath;
        nodeConnectionService.OnConnectionRemoved += RemoveConnectionPath;
    }

    private void AddNode(Node node) {
        var view = new NodeView {
            Node = node,
            OnPortPositionUpdated = UpdatePortPosition,
            OnActivated = modifiers => ActivateNode(node, modifiers),
            OnDragged = (view, position) => {
                if (_isDrawingConnection) {
                    return;
                }

                MoveNode(node, view, new Position(position.X, position.Y));
            },
            OnPortPressed = StartDrawingConnection,
            OnPortHoverChanged = SetPortTarget
        };

        AddCanvasChild(view);
        _nodeViews.Add(node, view);

        SetNodePosition(node, view, node.Position);
    }

    private void ActivateNode(Node node, KeyModifiers modifiers) {
        if (modifiers.HasFlag(KeyModifiers.Control)) {
            _dragSelectionService.Toggle(node);

            return;
        }

        if (!_dragSelectionService.SelectedNodes.Contains(node)) {
            _dragSelectionService.Select(node);
        }
    }

    private void OnNodeCanvasDoubleTapped(object? sender, TappedEventArgs e) {
        if (!Equals(e.Source, NodeViewport) && !Equals(e.Source, NodeCanvas)) {
            return;
        }

        var pointerPosition = NodeViewport.ScreenToWorld(e.GetPosition(NodeViewport));

        var node = new Node("New node", default) {
            InputPorts = [new InputPort("New node input port")],
            OutputPorts = [new OutputPort("New node output port")]
        };

        var size = NodeView.GetNodeSize(node);
        node.Position = GetAnchoredNodePosition(pointerPosition, new Point(size.Width / 2, size.Height / 2));

        _nodeService.Add(node);
    }

    private void MoveNode(Node node, NodeView view, Position requestedPosition) {
        var position = _snapToGrid
            ? new Position(
                Math.Round(requestedPosition.X / GridSpacing) * GridSpacing,
                Math.Round(requestedPosition.Y / GridSpacing) * GridSpacing
            )
            : requestedPosition;

        if (!_dragSelectionService.SelectedNodes.Contains(node)) {
            SetNodePosition(node, view, position);
            UpdateGroupBounds(_nodeGroupService.GetGroup(node));

            return;
        }

        var offset = new Position(position.X - node.Position.X, position.Y - node.Position.Y);
        var affectedGroups = new HashSet<NodeGroup>();

        foreach (var selectedNode in _dragSelectionService.SelectedNodes) {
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
    }

    private void MoveGroup(GroupView view, Point requestedPosition) {
        var requestedOffset = requestedPosition - view.DragStartPosition;
        var offsetFromStart = _snapToGrid
            ? new Vector(
                Math.Round(requestedOffset.X / GridSpacing) * GridSpacing,
                Math.Round(requestedOffset.Y / GridSpacing) * GridSpacing
            )
            : requestedOffset;
        var position = view.DragStartPosition + offsetFromStart;
        var offset = position - new Point(Canvas.GetLeft(view), Canvas.GetTop(view));

        foreach (var node in view.Group.Nodes) {
            if (_nodeViews.TryGetValue(node, out var nodeView)) {
                SetNodePosition(node, nodeView, new Position(node.Position.X + offset.X, node.Position.Y + offset.Y));
            }
        }

        UpdateGroupBounds(view.Group);
    }

    private static void SetNodePosition(Node node, NodeView view, Position position) {
        node.Position = position;

        Canvas.SetLeft(view, position.X);
        Canvas.SetTop(view, position.Y);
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
            || !Equals(e.Source, NodeCanvas)
            || pointerPoint.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed
        ) {
            return;
        }

        _isSelecting = true;
        _selectionStart = NodeViewport.ScreenToWorld(pointerPoint.Position);
        _selectionBaseline = e.KeyModifiers.HasFlag(KeyModifiers.Control)
            ? [.. _dragSelectionService.SelectedNodes]
            : [];
        SelectionArea.IsVisible = true;
        UpdateDragSelection(_selectionStart);
        e.Pointer.Capture(NodeCanvas);
        e.Handled = true;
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

        _dragSelectionService.Select(
            new Position(_selectionStart.X, _selectionStart.Y),
            new Position(selectionEnd.X, selectionEnd.Y),
            _nodeViews.Select(pair => {
                var bounds = NodeView.GetNodeBodyBounds(pair.Key);

                return new NodeSelectionBounds(
                    pair.Key,
                    new Position(pair.Key.Position.X + bounds.X, pair.Key.Position.Y + bounds.Y),
                    bounds.Width,
                    bounds.Height
                );
            }),
            _selectionBaseline
        );
    }

    private void UpdateSelectedNodes(IReadOnlyList<Node> selectedNodes) {
        var selection = selectedNodes.ToHashSet();

        foreach (var (node, view) in _nodeViews) {
            view.IsSelected = selection.Contains(node);
        }

        GroupSelectedNodesMenuItem.IsEnabled = selectedNodes.Count >= 2;
    }

    private void OnGroupSelectedNodesClick(object? sender, RoutedEventArgs e) {
        CreateGroupFromSelection();
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);

        if (e.Key == Key.G && e.KeyModifiers == KeyModifiers.Control) {
            CreateGroupFromSelection();
            e.Handled = true;
        }
    }

    private void CreateGroupFromSelection() {
        _nodeGroupService.CreateGroup(_dragSelectionService.SelectedNodes);
    }

    private void AddGroup(NodeGroup group) {
        var view = new GroupView {
            Group = group,
            OnDragged = MoveGroup
        };

        NodeCanvas.Children.Insert(0, view);
        _groupViews.Add(group, view);
        UpdateGroupBounds(group);
    }

    private void RemoveGroup(NodeGroup group) {
        if (!_groupViews.Remove(group, out var view)) {
            return;
        }

        NodeCanvas.Children.Remove(view);
    }

    private void UpdateGroupBounds(NodeGroup? group) {
        if (group == null || !_groupViews.TryGetValue(group, out var view) || group.Nodes.Count == 0) {
            return;
        }

        var left = group.Nodes.Min(node => node.Position.X);
        var top = group.Nodes.Min(node => node.Position.Y);
        var right = group.Nodes.Max(node => node.Position.X + NodeView.GetNodeSize(node).Width);
        var bottom = group.Nodes.Max(node => node.Position.Y + NodeView.GetNodeSize(node).Height);

        Canvas.SetLeft(view, left - GroupPadding);
        Canvas.SetTop(view, top - GroupPadding);
        view.Width = right - left + GroupPadding * 2;
        view.Height = bottom - top + GroupPadding * 2;
    }

    private void AddCanvasChild(Control child) {
        NodeCanvas.Children.Insert(NodeCanvas.Children.IndexOf(SelectionArea), child);
    }

    private void UpdatePortPosition(IPort port, Point position) {
        if (!_portPositions.TryGetValue(port, out var portPosition)) {
            _portPositions.Add(port, position);
        } else if (portPosition == position) {
            return;
        }

        _portPositions[port] = position;

        UpdateConnections(port);
    }

    private ConnectionPathView CreatePath() {
        var path = new ConnectionPathView();
        AddCanvasChild(path);

        return path;
    }

    private void AddConnectionPath(NodeConnection connection) {
        var path = CreatePath();
        _paths.Add(connection, path);
        UpdateConnection(connection, path);
    }

    private void RemoveConnectionPath(NodeConnection connection) {
        if (_paths.TryGetValue(connection, out var path)) {
            NodeCanvas.Children.Remove(path);
        }
    }

    private void UpdateConnections(IPort port) {
        var affectedPaths = _paths.Where(x => x.Key.InputNode.InputPorts.Contains(port) || x.Key.OutputNode.OutputPorts.Contains(port));

        foreach (var (connection, path) in affectedPaths) {
            UpdateConnection(connection, path);
        }
    }

    private void UpdateConnection(NodeConnection connection, ConnectionPathView path) {
        var start = GetPortPosition(connection.OutputPort);
        var end = GetPortPosition(connection.InputPort);

        if (start == null || end == null) {
            return;
        }

        UpdateConnection(start.Value, end.Value, path);
    }

    private void UpdateConnection(Point start, Point end, ConnectionPathView path) {
        path.Draw(start, end, _connectionStyle);
    }

    private Point? GetPortPosition(IPort port) {
        return _portPositions.GetValueOrDefault(port);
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
        EditorStatusBar.UpdatePosition(pointerPosition.X, pointerPosition.Y);

        if (_isSelecting) {
            UpdateDragSelection(pointerPosition);
            e.Handled = true;

            return;
        }

        if (!_isDrawingConnection || _draggingPath == null || _sourcePort == null) {
            return;
        }

        var positions = _sourcePort switch {
            IInputPort inputPort => (start: pointerPosition, end: _portPositions[inputPort]),
            IOutputPort outputPort => (start: _portPositions[outputPort], end: pointerPosition),
            _ => throw new InvalidOperationException("Invalid state")
        };

        _draggingPath.Draw(positions.start, positions.end, _connectionStyle);
    }

    private void SetConnectionStyle(ConnectionStyle style, SettingsService settingsService) {
        _connectionStyle = style;
        settingsService.ConnectionStyle = style;

        foreach (var (connection, path) in _paths) {
            UpdateConnection(connection, path);
        }
    }

    private void SetPortTarget(IPort port, bool isHovered) {
        if (!_isDrawingConnection) {
            return;
        }

        if (isHovered) {
            _targetPort = port;
        } else if (_targetPort == port) {
            _targetPort = null;
        }
    }

    private void StartDrawingConnection(IPort port) {
        if (_isDrawingConnection) {
            return;
        }

        _isDrawingConnection = true;
        _draggingPath = CreatePath();
        _sourcePort = port;
    }

    private void EndDrawingConnection() {
        if (!_isDrawingConnection) {
            return;
        }

        if (_draggingPath != null) {
            NodeCanvas.Children.Remove(_draggingPath);
        }

        switch (_sourcePort) {
            case IInputPort inputPort when _targetPort is IOutputPort targetOutput:
                UpdateConnection(targetOutput, inputPort);

                break;
            case IOutputPort outputPort when _targetPort is IInputPort targetInput:
                UpdateConnection(outputPort, targetInput);

                break;
            case IInputPort inputPort when _targetPort == null && _targetPosition != null:
                var inputNode = new Node("New node", default) {
                    OutputPorts = [new OutputPort("New node output port")]
                };

                inputNode.Position = GetAnchoredNodePosition(
                    _targetPosition.Value,
                    NodeView.GetPortAnchorOffset(inputNode, inputNode.OutputPorts[0])
                );

                _nodeService.Add(inputNode);

                _nodeConnectionService.AddConnection(
                    new NodeConnection(inputNode, inputNode.OutputPorts[0], _nodeService.GetNodeFromPort(inputPort)!, inputPort)
                );

                break;
            case IOutputPort outputPort when _targetPort == null && _targetPosition != null:
                var outputNode = new Node("New node", default) {
                    InputPorts = [new InputPort("New node output port")]
                };

                outputNode.Position = GetAnchoredNodePosition(
                    _targetPosition.Value,
                    NodeView.GetPortAnchorOffset(outputNode, outputNode.InputPorts[0])
                );

                _nodeService.Add(outputNode);

                _nodeConnectionService.AddConnection(
                    new NodeConnection(_nodeService.GetNodeFromPort(outputPort)!, outputPort, outputNode, outputNode.InputPorts[0])
                );

                break;
            default:
                Console.WriteLine("Invalid connection");

                break;
        }

        _sourcePort = null;
        _targetPort = null;
        _draggingPath = null;
        _targetPosition = null;
        _isDrawingConnection = false;
    }

    private void UpdateConnection(IOutputPort outputPort, IInputPort inputPort) {
        var existingConnection = _nodeConnectionService.GetConnection(outputPort, inputPort);

        if (existingConnection != null) {
            _nodeConnectionService.RemoveConnection(existingConnection);
        } else {
            _nodeConnectionService.CreateConnection(outputPort, inputPort);
        }
    }
}
