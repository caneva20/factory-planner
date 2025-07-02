using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Views;

public partial class MainWindow : Window {
    // ReSharper disable once PrivateFieldCanBeConvertedToLocalVariable
    private readonly NodeService _nodeService;
    private readonly NodeConnectionService _nodeConnectionService;

    private readonly Dictionary<NodeConnection, Path> _paths = [];
    private readonly Dictionary<IPort, Point> _portPositions = [];

    private bool _isDrawingConnection;
    private IPort? _sourcePort;
    private IPort? _targetPort;
    private Path? _draggingPath;

    public MainWindow(NodeService nodeService, NodeConnectionService nodeConnectionService) {
        _nodeService = nodeService;
        _nodeConnectionService = nodeConnectionService;

        InitializeComponent();

        foreach (var node in _nodeService.Nodes) {
            AddNode(node, "LightGreen");
        }

        foreach (var connection in _nodeConnectionService.Connections) {
            AddConnectionPath(connection);
        }

        nodeConnectionService.OnConnectionAdded += AddConnectionPath;
    }

    private void AddNode(Node node, string backgroundColor) {
        var view = new NodeView {
            Node = node,
            BackgroundColor = new SolidColorBrush(Color.Parse(backgroundColor)),
            OnPortPositionUpdated = UpdatePortPosition,
            OnDragged = (view, delta) =>
            {
                var newPosition = new Position(node.Position.X + delta.X, node.Position.Y + delta.Y);

                UpdateNodePosition(node, view, newPosition);
            },
            OnPortPressed = StartDrawingConnection,
            OnPortHovered = SetPortTarget
        };

        NodeCanvas.Children.Add(view);

        UpdateNodePosition(node, view, node.Position);
    }

    private void UpdateNodePosition(Node node, NodeView view, Position newPosition) {
        if (_isDrawingConnection) {
            return;
        }

        node.Position = newPosition;

        Canvas.SetLeft(view, Math.Round(node.Position.X / 25) * 25);
        Canvas.SetTop(view, Math.Round(node.Position.Y / 25) * 25);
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

        EndDrawingConnection();
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        if (!_isDrawingConnection || _draggingPath == null || _sourcePort == null) {
            return;
        }

        _draggingPath.Data = CreatePathGeometry(e.GetPosition(this), _portPositions[_sourcePort]);
    }

    private static Geometry CreatePathGeometry(Point start, Point end, bool smooth = true) {
        var distance = Math.Abs(start.X - end.X);
        var extension = distance * .33; //TODO: Use config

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
                new Point(start.X - Math.Min(extension, 25), start.Y), //TODO: Read '25' from config
                new Point(end.X + Math.Min(extension, 25), end.Y),
                end
            ],
            false
        );
    }

    private void StartDrawingConnection(IPort inputPort) {
        if (_isDrawingConnection) {
            return;
        }

        _isDrawingConnection = true;
        _sourcePort = inputPort;
        _draggingPath = CreatePath();
    }

    private void SetPortTarget(IPort outputPort) {
        if (!_isDrawingConnection) {
            return;
        }

        _targetPort = outputPort;
    }

    private void EndDrawingConnection() {
        if (!_isDrawingConnection) {
            return;
        }

        if (_draggingPath != null) {
            NodeCanvas.Children.Remove(_draggingPath);
        }

        if (_sourcePort != null && _targetPort != null) {
            switch (_sourcePort) {
                case IInputPort inputPortA when _targetPort is IOutputPort outputPortA:
                    _nodeConnectionService.CreateConnection(outputPortA, inputPortA);
                    break;
                case IOutputPort outputPortB when _targetPort is IInputPort inputPortB:
                    _nodeConnectionService.CreateConnection(outputPortB, inputPortB);
                    break;
                default:
                    Console.WriteLine("Invalid port types");
                    break;
            }
        }

        _targetPort = null;
        _sourcePort = null;
        _draggingPath = null;
        _isDrawingConnection = false;
    }
}