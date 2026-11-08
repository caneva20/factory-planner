using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class NodeLayoutTests {
    [AvaloniaFact]
    public void ProductionGeometryUsesWholeGridCellsAndMeasuredOuterAnchors() {
        foreach (var orientation in Enum.GetValues<NodeOrientation>()) {
            var portCounts = from inputs in Enumerable.Range(0, 6)
                             from outputs in Enumerable.Range(0, 6)
                             select (inputs, outputs);
            foreach (var (inputCount, outputCount) in portCounts) {
                var node = new Node("machine", "recipe", new Position(13, 27)) { Orientation = orientation };
                for (var i = 0; i < inputCount; i++) {
                    node.InputPorts.Add(new InputPort("Water"));
                }
                for (var i = 0; i < outputCount; i++) {
                    node.OutputPorts.Add(new OutputPort("Water"));
                }
                var body = NodeLayout.GetBodyBounds(node);
                var size = NodeLayout.GetSize(node);
                foreach (var dimension in new[] { size.Width, size.Height, body.X, body.Y, body.Width, body.Height }) {
                    Assert.Equal(0, dimension % EditorConstants.GridSpacing);
                }
                var measured = new Dictionary<IPort, Point>();
                var view = new NodeView {
                    OnPortPositionUpdated = (port, point) => measured[port] = point,
                    Node = node
                };
                var canvas = new Canvas { Width = 1000, Height = 1000 };
                Canvas.SetLeft(view, node.Position.X);
                Canvas.SetTop(view, node.Position.Y);
                canvas.Children.Add(view);
                var window = new Window { Width = 1000, Height = 1000, Content = canvas };
                window.Show();
                try {
                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(inputCount + outputCount, measured.Count);
                    foreach (var (port, point) in measured) {
                        var bounds = NodeLayout.GetPortBounds(node, port);
                        Assert.Equal(0, bounds.X % EditorConstants.GridSpacing);
                        Assert.Equal(0, bounds.Y % EditorConstants.GridSpacing);
                        var expected = NodeLayout.GetPortAnchorOffset(node, port);
                        Assert.Equal(expected.X + node.Position.X, point.X, 5);
                        Assert.Equal(expected.Y + node.Position.Y, point.Y, 5);
                    }
                    Assert.All(view.GetVisualDescendants().OfType<TextBlock>(), text => Assert.Null(text.RenderTransform));
                    Assert.Equal(new Position(13, 27), node.Position);
                } finally {
                    window.Close();
                }
            }
        }
    }

    [AvaloniaFact]
    public void FourDigitPortLabelsRemainUnchangedAndUpright() {
        foreach (var side in Enum.GetValues<PortSide>()) {
            var port = new NodePortView { ValueLabel = "2032", Side = side };
            Assert.Equal("2032", port.FindControl<TextBlock>("ValueText")!.Text);
            Assert.Null(port.FindControl<TextBlock>("ValueText")!.RenderTransform);
            Assert.Equal(0, port.Width % EditorConstants.GridSpacing);
            Assert.Equal(0, port.Height % EditorConstants.GridSpacing);
        }
    }

    [AvaloniaFact]
    public void PortTabsShowNamesAndKeepConnectionStateWhenRebuilt() {
        var output = new OutputPort("Iron plate") { ValueLabel = "2032" };
        var node = new Node("machine", "recipe", default);
        node.OutputPorts.Add(output);
        var view = new NodeView { Node = node, OnPortPositionUpdated = (_, _) => { } };
        var canvas = new Canvas();
        canvas.Children.Add(view);
        var window = new Window { Content = canvas };
        window.Show();
        try {
            window.UpdateLayout();
            view.SetPortConnected(output, true);

            NodePortView PortView() => view.GetVisualDescendants().OfType<NodePortView>().Single();

            Assert.Equal("Iron plate", PortView().FindControl<TextBlock>("ProductText")!.Text);
            Assert.Equal("2032", PortView().FindControl<TextBlock>("ValueText")!.Text);
            Assert.Equal(ItemColors.ForKey(output.Name), ((SolidColorBrush)PortView().ItemBrush).Color);
            Assert.DoesNotContain("free", PortView().Classes);

            view.SetPortPending(output, true);
            Assert.Contains("pending", PortView().Classes);
            view.SetPortPending(output, false);
            Assert.DoesNotContain("pending", PortView().Classes);

            view.Rebuild();
            window.UpdateLayout();
            Assert.True(PortView().IsConnected);
            Assert.DoesNotContain("free", PortView().Classes);
            view.SetPortConnected(output, false);
            Assert.Contains("free", PortView().Classes);
        } finally {
            window.Close();
        }
    }
}
