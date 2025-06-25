using Avalonia.Controls;
using Avalonia.Media;

namespace FactoryPlanner.UI.Views;

public partial class MainWindow : Window {
    public MainWindow() {
        InitializeComponent();

        AddNode(200, 400, "Node 3", "LightGreen");
        AddNode(200, 500, "Node 4", "DarkGreen");
    }

    private void AddNode(double x, double y, string label, string backgroundColor) {
        var node = new NodeView {
            Label = label, BackgroundColor = new SolidColorBrush(Color.Parse(backgroundColor)),
        };

        // Set the node's position on the canvas
        Canvas.SetLeft(node, x);
        Canvas.SetTop(node, y);

        // Add the node to the canvas
        NodeCanvas.Children.Add(node);
    }
}