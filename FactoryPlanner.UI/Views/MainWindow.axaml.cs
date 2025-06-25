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
            AddNode(node.Position, node.Label, "LightGreen");
        }
    }

    private void AddNode(Position position, string label, string backgroundColor) {
        var node = new NodeView { Label = label, BackgroundColor = new SolidColorBrush(Color.Parse(backgroundColor)), };

        // Set the node's position on the canvas
        Canvas.SetLeft(node, position.X);
        Canvas.SetTop(node, position.Y);

        // Add the node to the canvas
        NodeCanvas.Children.Add(node);
    }
}