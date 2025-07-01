using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using FactoryPlanner.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using Color = Avalonia.Media.Color;

namespace FactoryPlanner.UI.Views;

public partial class MainWindow : Window {
    private readonly List<Node> _nodes = [];
    private readonly List<NodeConnection> _connections = [];

    private readonly Dictionary<NodeConnection, Path> _paths = [];
    private readonly Dictionary<NodePort, Point> _portPositions = [];

    private bool _isDrawingConnection;
    private NodePort? _sourcePort;
    private NodePort? _targetPort;
    private Path? _draggingPath;

    public MainWindow() {
        InitializeComponent();

        var random = Random.Shared;

        for (var i = 0; i < 5; i++) {
            var node = new Node($"Node {i}", new Position(random.Next(10, 600), random.Next(10, 600))) {
                InputPorts = Enumerable.Range(0, random.Next(1, 4)).Select(_ => new NodePort(Guid.NewGuid().ToString()[..5])).ToList(),
                OutputPorts = Enumerable.Range(0, random.Next(1, 4)).Select(_ => new NodePort(Guid.NewGuid().ToString()[..5])).ToList()
            };

            _nodes.Add(node);

            if (i == 0) {
                continue;
            }

            for (var outputIndex = 0; outputIndex < node.OutputPorts.Count; outputIndex++) {
                var targetNode = _nodes[random.Next(0, _nodes.Count - 1)];

                var connection = new NodeConnection(node, outputIndex, targetNode, random.Next(0, targetNode.InputPorts.Count));

                AddConnection(connection);
            }
        }

        foreach (var node in _nodes) {
            AddNode(node, "LightGreen");
        }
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

    private void UpdatePortPosition(NodePort port, Point position) {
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

    private void AddConnection(NodeConnection connection) {
        if (_connections.Contains(connection)) {
            return;
        }

        _connections.Add(connection);
        var path = CreatePath();

        _paths.Add(connection, path);
        UpdateConnection(connection, path);
    }

    private void UpdateConnections(NodePort port) {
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

    private void UpdateConnection(Point start, Point end, Path path) {
        var distance = Math.Abs(start.X - end.X);
        var extension = distance * .33; //TODO: Use config

        // path.Data = new PolylineGeometry(
        //     [
        //         start,
        //         new Point(start.X - Math.Min(extension, 25), start.Y),
        //         new Point(end.X + Math.Min(extension, 25), end.Y),
        //         end
        //     ],
        //     false
        // );

        path.Data = new PathGeometry {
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

    private Point? GetPortPosition(NodePort port) {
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

        var start = _portPositions[_sourcePort];
        var end = e.GetPosition(this);
        var distance = Math.Abs(start.X - end.X);
        var extension = distance * .33; //TODO: Use config

        _draggingPath.Data = new PathGeometry {
            Figures = [
                new PathFigure {
                    StartPoint = _portPositions[_sourcePort],
                    IsClosed = false,
                    Segments = [
                        new BezierSegment {
                            Point1 = new Point(start.X + extension, start.Y), Point2 = new Point(end.X - extension, end.Y), Point3 = end
                        }
                    ]
                }
            ]
        };
    }

    private void StartDrawingConnection(NodePort inputPort) {
        if (_isDrawingConnection) {
            return;
        }

        _isDrawingConnection = true;
        _sourcePort = inputPort;
        _draggingPath = CreatePath();
    }

    private void SetPortTarget(NodePort outputPort) {
        if (!_isDrawingConnection) {
            return;
        }

        _targetPort = outputPort;
    }

    private void EndDrawingConnection() {
        if (!_isDrawingConnection || _sourcePort == null || _targetPort == null) {
            return;
        }

        if (_draggingPath != null) {
            NodeCanvas.Children.Remove(_draggingPath);
        }

        var outputNode = _nodes.Single(x => x.OutputPorts.Contains(_sourcePort));
        var inputNode = _nodes.Single(x => x.InputPorts.Contains(_targetPort));

        AddConnection(new NodeConnection(outputNode, _sourcePort, inputNode, _targetPort));

        _targetPort = null;
        _sourcePort = null;
        _draggingPath = null;
        _isDrawingConnection = false;
    }
}