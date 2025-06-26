using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using Color = Avalonia.Media.Color;

namespace FactoryPlanner.UI.Views;

public partial class MainWindow : Window {
    private readonly List<Node> _nodes = [];
    private readonly List<NodeConnection> _connections = [];

    private readonly Dictionary<NodeConnection, Path> _paths = [];

    public MainWindow() {
        InitializeComponent();

        var nodeB = new Node("Node 2", new Position(50, 200)) {
            InputPorts = [new NodePort(), new NodePort()], OutputPorts = [new NodePort()]
        };

        var nodeC = new Node("Node 3", new Position(200, 50)) {
            InputPorts = [new NodePort()], OutputPorts = [new NodePort(), new NodePort()]
        };

        _nodes.Add(nodeB);
        _nodes.Add(nodeC);

        _connections.Add(new NodeConnection(nodeB, 0, nodeC, 0));

        foreach (var node in _nodes) {
            AddNode(node, "LightGreen");
        }

        foreach (var connection in _connections) {
            var path = CreatePath();

            _paths.Add(connection, path);

            UpdateConnection(connection, path);
        }
    }

    private void AddNode(Node node, string backgroundColor) {
        var nodeView = new NodeView {
            Node = node,
            BackgroundColor = new SolidColorBrush(Color.Parse(backgroundColor)),
            OnDragged = (view, delta) => UpdateNodePosition(node, view, delta)
        };

        NodeCanvas.Children.Add(nodeView);
        UpdateNodePosition(node, nodeView, new Point(0, 0)); //TODO: 'Invalid' path update
    }

    private void UpdateNodePosition(Node node, NodeView view, Point delta) {
        node.Position = new Position(node.Position.X + delta.X, node.Position.Y + delta.Y);

        Canvas.SetLeft(view, node.Position.X);
        Canvas.SetTop(view, node.Position.Y);

        UpdatePortPositions(node); //TODO: Refactor how port positions are updated
        UpdateConnections(node); //TODO
    }

    private Path CreatePath() {
        var path = new Path { Stroke = new SolidColorBrush(Color.Parse("red")), StrokeThickness = 2 };

        NodeCanvas.Children.Add(path);

        return path;
    }

    private static void UpdatePortPositions(Node node) {
        foreach (var port in node.InputPorts.Concat(node.OutputPorts)) {
            port.Attachment = node.Position;
        }
    }

    private void UpdateConnections(Node node) {
        var affectedPaths = _paths.Where(x => x.Key.InputNode == node || x.Key.OutputNode == node);

        foreach (var (connection, path) in affectedPaths) {
            UpdateConnection(connection, path);
        }
    }

    private static void UpdateConnection(NodeConnection connection, Path path) {
        var start = connection.InputNode.InputPorts[connection.InputIndex].Attachment;
        var end = connection.OutputNode.OutputPorts[connection.OutputIndex].Attachment;

        Console.WriteLine($"Updating connection from {start} to {end}");

        if (start == null || end == null) {
            return;
        }

        path.Data = new LineGeometry(start.Value.ToAvaloniaPoint(), end.Value.ToAvaloniaPoint());
    }
}