using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Views;

public partial class MainWindow : Window {
    // ReSharper disable once PrivateFieldCanBeConvertedToLocalVariable
    private readonly NodeService _nodeService;
    private readonly NodeConnectionService _nodeConnectionService;

    private readonly Dictionary<NodeConnection, Path> _paths = [];
    private readonly Dictionary<IPort, Point> _portPositions = [];

    private bool _snapToGrid = true;
    private bool _isDrawingConnection;
    private IPort? _sourcePort;
    private IPort? _targetPort;
    private Point? _targetPosition;
    private Path? _draggingPath;

    public MainWindow(
        NodeService nodeService,
        NodeConnectionService nodeConnectionService,
        AppearanceService appearanceService,
        SettingsService settingsService
    ) {
        _nodeService = nodeService;
        _nodeConnectionService = nodeConnectionService;

        InitializeComponent();

        MainMenu.ShowGridChanged += showGrid => NodeViewport.IsGridVisible = showGrid;
        MainMenu.SnapToGridChanged += snapToGrid => _snapToGrid = snapToGrid;
        MainMenu.ShowPositionChanged += EditorStatusBar.ShowPosition;
        MainMenu.ShowCellsChanged += EditorStatusBar.ShowCells;
        MainMenu.SetAppearanceMode(appearanceService.CurrentMode);
        MainMenu.SetSettingsDirectory(settingsService.SettingsDirectory);
        MainMenu.AppearanceModeChanged += appearanceService.SetMode;
        EditorStatusBar.ZoomOutRequested += NodeViewport.ZoomOut;
        EditorStatusBar.ResetZoomRequested += NodeViewport.ResetZoom;
        EditorStatusBar.ZoomInRequested += NodeViewport.ZoomIn;
        NodeViewport.ZoomChanged += EditorStatusBar.UpdateZoom;
        EditorStatusBar.UpdateZoom(NodeViewport.Zoom);

        foreach (var node in _nodeService.Nodes) {
            AddNode(node);
        }

        foreach (var connection in _nodeConnectionService.Connections) {
            AddConnectionPath(connection);
        }

        nodeService.OnNodeAdded += AddNode;
        nodeConnectionService.OnConnectionAdded += AddConnectionPath;
        nodeConnectionService.OnConnectionRemoved += RemoveConnectionPath;
    }

    private void AddNode(Node node) {
        var view = new NodeView {
            Node = node,
            OnPortPositionUpdated = UpdatePortPosition,
            OnDragged = (view, position) => {
                if (_isDrawingConnection) {
                    return;
                }

                UpdateNodePosition(node, view, new Position(position.X, position.Y));
            },
            OnPortPressed = StartDrawingConnection,
            OnPortHovered = SetPortTarget
        };

        NodeCanvas.Children.Add(view);

        UpdateNodePosition(node, view, node.Position);
    }

    private void OnNodeCanvasDoubleTapped(object? sender, TappedEventArgs e) {
        if (!Equals(e.Source, NodeViewport) && !Equals(e.Source, NodeCanvas)) {
            return;
        }

        var position = NodeViewport.ScreenToWorld(e.GetPosition(NodeViewport));
        var node = new Node("New node", new Position(position.X, position.Y)) {
            InputPorts = [new InputPort("New node input port")],
            OutputPorts = [new OutputPort("New node output port")]
        };

        _nodeService.Add(node);
    }

    private void UpdateNodePosition(Node node, NodeView view, Position newPosition) {
        var position = _snapToGrid
            ? new Position(
                Math.Round(newPosition.X / GridSpacing) * GridSpacing,
                Math.Round(newPosition.Y / GridSpacing) * GridSpacing
            )
            : newPosition;

        node.Position = position;

        Canvas.SetLeft(view, position.X);
        Canvas.SetTop(view, position.Y);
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

    private Path CreatePath() {
        var path = new Path { Stroke = new SolidColorBrush(Color.Parse("red")), StrokeThickness = 2, ZIndex = -1 };

        NodeCanvas.Children.Add(path);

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

    private void UpdateConnection(NodeConnection connection, Path path) {
        var start = GetPortPosition(connection.InputPort);
        var end = GetPortPosition(connection.OutputPort);

        if (start == null || end == null) {
            return;
        }

        UpdateConnection(start.Value, end.Value, path);
    }

    private static void UpdateConnection(Point start, Point end, Path path) {
        path.Data = CreatePathGeometry(start, end);
    }

    private Point? GetPortPosition(IPort port) {
        return _portPositions.GetValueOrDefault(port);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        e.Pointer.Capture(null);
        _targetPosition = NodeViewport.ScreenToWorld(e.GetPosition(NodeViewport));

        EndDrawingConnection();
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        var pointerPosition = NodeViewport.ScreenToWorld(e.GetPosition(NodeViewport));
        EditorStatusBar.UpdatePosition(pointerPosition.X, pointerPosition.Y);

        if (!_isDrawingConnection || _draggingPath == null || _sourcePort == null) {
            return;
        }

        _draggingPath.Data = _sourcePort switch {
            IInputPort inputPort => CreatePathGeometry(_portPositions[inputPort], pointerPosition),
            IOutputPort outputPort => CreatePathGeometry(pointerPosition, _portPositions[outputPort]),
            _ => throw new InvalidOperationException("Invalid state")
        };
    }

    private static Geometry CreatePathGeometry(Point start, Point end, bool smooth = true) {
        var distance = Math.Abs(start.X - end.X);
        var extension = distance * ConnectionExtensionRatio;

        if (smooth) {
            return new PathGeometry {
                Figures = [
                    new PathFigure {
                        StartPoint = start,
                        IsClosed = false,
                        Segments = [
                            new BezierSegment {
                                Point1 = new Point(start.X - extension, start.Y), Point2 = new Point(end.X + extension, end.Y), Point3 = end
                            }
                        ]
                    }
                ]
            };
        }

        return new PolylineGeometry(
            [
                start,
                new Point(start.X - Math.Min(extension, MaximumConnectionExtension), start.Y),
                new Point(end.X + Math.Min(extension, MaximumConnectionExtension), end.Y),
                end
            ],
            false
        );
    }

    private void SetPortTarget(IPort port) {
        if (!_isDrawingConnection) {
            return;
        }

        _targetPort = port;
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
            case IInputPort inputPort when _targetPosition != null:
                var inputNode = new Node("New node", new Position(_targetPosition.Value.X, _targetPosition.Value.Y)) {
                    OutputPorts = [new OutputPort("New node output port")]
                };

                _nodeService.Add(inputNode);

                _nodeConnectionService.AddConnection(
                    new NodeConnection(inputNode, inputNode.OutputPorts[0], _nodeService.GetNodeFromPort(inputPort)!, inputPort)
                );

                break;
            case IOutputPort outputPort when _targetPosition != null:
                var outputNode = new Node("New node", new Position(_targetPosition.Value.X, _targetPosition.Value.Y)) {
                    InputPorts = [new InputPort("New node output port")]
                };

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
