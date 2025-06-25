using Avalonia.Controls;
using Avalonia.Media;
using FactoryPlanner.Models;
using System.Collections.Generic;

namespace FactoryPlanner.UI.Views;

public partial class MainWindow : Window {
    private readonly List<Node> _nodes = [];

    public MainWindow() {
        InitializeComponent();

        _nodes.Add(new Node("Node 1", new Position { X = 50, Y = 50 }));
        _nodes.Add(new Node("Node 2", new Position { X = 50, Y = 200 }));
        _nodes.Add(new Node("Node 3", new Position { X = 300, Y = 350 }));
        _nodes.Add(new Node("Node 4", new Position { X = 300, Y = 200 }));

        foreach (var node in _nodes) {
            AddNode(node, "LightGreen");
        }
    }

    private void AddNode(Node node, string backgroundColor) {
        var nodeView = new NodeView {
            Node = node,
            BackgroundColor = new SolidColorBrush(Color.Parse(backgroundColor)),
            OnDragged = (view, delta) =>
            {
                Canvas.SetLeft(view, Canvas.GetLeft(view) + delta.X);
                Canvas.SetTop(view, Canvas.GetTop(view) + delta.Y);
            }
        };

        // Set the node's position on the canvas
        Canvas.SetLeft(nodeView, node.Position.X);
        Canvas.SetTop(nodeView, node.Position.Y);

        // Add the node to the canvas
        NodeCanvas.Children.Add(nodeView);
    }
}