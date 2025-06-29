using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using Color = Avalonia.Media.Color;

namespace FactoryPlanner.UI.Views;

public partial class MainWindow : Window {
    private readonly List<Node> _nodes = [];
    private readonly List<NodeConnection> _connections = [];

    private readonly Dictionary<NodeConnection, Path> _paths = [];
    private readonly Dictionary<NodePort, NodePortPosition> _portPositions = [];

    public MainWindow() {
        InitializeComponent();

        for (var i = 0; i < 25; i++) {
            var node = new Node($"Node {i}", new Position(Random.Shared.Next(10, 800), Random.Shared.Next(10, 800))) {
                InputPorts = Enumerable.Range(0, Random.Shared.Next(1, 4)).Select(_ => new NodePort()).ToList(),
                OutputPorts = Enumerable.Range(0, Random.Shared.Next(1, 4)).Select(_ => new NodePort()).ToList()
            };

            _nodes.Add(node);

            if (i == 0) {
                continue;
            }

            for (var outputIndex = 0; outputIndex < node.OutputPorts.Count; outputIndex++) {
                var targetNode = _nodes[Random.Shared.Next(0, _nodes.Count - 1)];

                var connection = new NodeConnection(targetNode, Random.Shared.Next(0, targetNode.InputPorts.Count), node, outputIndex);

                _connections.Add(connection);
            }
        }

        foreach (var connection in _connections) {
            var path = CreatePath();

            _paths.Add(connection, path);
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
                node.Position = new Position(node.Position.X + delta.X, node.Position.Y + delta.Y);

                UpdateNodePosition(node, view);
            }
        };

        NodeCanvas.Children.Add(view);

        UpdateNodePosition(node, view);
    }

    private static void UpdateNodePosition(Node node, NodeView view) {
        Canvas.SetLeft(view, Math.Round(node.Position.X / 25) * 25);
        Canvas.SetTop(view, Math.Round(node.Position.Y / 25) * 25);
    }

    private void UpdatePortPosition(NodePort port, NodePortPosition position) {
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

    private void UpdateConnections(NodePort port) {
        var affectedPaths = _paths.Where(x => x.Key.InputNode.InputPorts.Contains(port) || x.Key.OutputNode.OutputPorts.Contains(port));

        foreach (var (connection, path) in affectedPaths) {
            UpdateConnection(connection, path);
        }
    }

    private void UpdateConnection(NodeConnection connection, Path path) {
        var start = GetPortPosition(connection.InputNode.InputPorts[connection.InputIndex]);
        var end = GetPortPosition(connection.OutputNode.OutputPorts[connection.OutputIndex]);

        if (start == null || end == null) {
            return;
        }

        // path.Data = new PolylineGeometry([start.Position, start.Extension, end.Extension, end.Position], false);
        path.Data = new PathGeometry {
            Figures = [
                new PathFigure {
                    StartPoint = start.Position,
                    IsClosed = false,
                    Segments = [new BezierSegment { Point1 = start.Extension, Point2 = end.Extension, Point3 = end.Position }]
                }
            ]
        };
    }

    private NodePortPosition? GetPortPosition(NodePort port) {
        return _portPositions.GetValueOrDefault(port);
    }
}