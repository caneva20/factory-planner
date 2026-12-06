using Avalonia;
using FactoryPlanner.UI.Controls;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class NodeLayoutTests {
    [AvaloniaFact]
    public void ComputedCountsRemainSeparateFromAuthoredCapacity() {
        var node = new RecipeNode("machine", "recipe", default) { MachineCount = 99.75m };
        var view = new NodeView { Node = node, OnPortPositionUpdated = (_, _) => { } };
        var canvas = new Canvas();
        canvas.Children.Add(view);
        var window = new Window { Content = canvas };
        window.Show();
        try {
            view.SetCalculation(PlanningMode.CapacityDriven, null, []);
            var countLabel = view.Find<Border>("CountLabel")!;
            view.SetCalculation(PlanningMode.TargetDriven, 1.25m, []);
            var computed = view.Find<TextBlock>("ComputedCountText")!;
            Assert.False(countLabel.IsEffectivelyVisible);
            Assert.True(computed.IsVisible);
            Assert.Equal("~1.3", computed.Text);
            Assert.Equal("1.25", ToolTip.GetTip(computed));
            Assert.Equal(99.75m, node.MachineCount);

            view.SetCalculation(PlanningMode.TargetDriven, 0, []);
            Assert.Equal("0", computed.Text);
            view.SetCalculation(PlanningMode.TargetDriven, null, []);
            // While the next result is missing, the last computed count stays visible.
            Assert.Equal("0", computed.Text);
            view.SetCalculation(PlanningMode.CapacityDriven, 1.25m, []);
            Assert.True(countLabel.IsEffectivelyVisible);
            Assert.False(computed.IsVisible);
            Assert.Equal(99.75m, node.MachineCount);
        } finally {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ComputedCountsShowPendingOnlyBeforeTheFirstValue() {
        var node = new RecipeNode("machine", "recipe", default);
        var view = new NodeView { Node = node, OnPortPositionUpdated = (_, _) => { } };
        var canvas = new Canvas();
        canvas.Children.Add(view);
        var window = new Window { Content = canvas };
        window.Show();
        try {
            view.SetCalculation(PlanningMode.TargetDriven, null, []);
            var computed = view.Find<TextBlock>("ComputedCountText")!;
            Assert.Equal("…", computed.Text);

            view.SetCalculation(PlanningMode.TargetDriven, 24m, []);
            Assert.Equal("24", computed.Text);

            view.SetCalculation(PlanningMode.TargetDriven, 0.003m, []);
            Assert.Equal("~0.1", computed.Text);
            view.SetCalculation(PlanningMode.TargetDriven, 9.95m, []);
            Assert.Equal("~10", computed.Text);
            view.SetCalculation(PlanningMode.TargetDriven, 24.01m, []);
            Assert.Equal("~25", computed.Text);

            view.SetCalculation(PlanningMode.TargetDriven, null, []);
            Assert.Equal("~25", computed.Text);
        } finally {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void CalculationDiagnosticsClearWithoutChangingAuthoredErrorsOrPortLabels() {
        var input = new InputPort("Ore");
        var node = new RecipeNode("machine", "recipe", default) { InputPorts = [input], Error = "Authored error" };
        var view = new NodeView { Node = node, OnPortPositionUpdated = (_, _) => { } };
        var canvas = new Canvas();
        canvas.Children.Add(view);
        var window = new Window { Content = canvas };
        window.Show();
        try {
            var portView = Assert.Single(view.GetVisualDescendants().OfType<NodePortView>());
            view.SetCalculation(PlanningMode.TargetDriven, null, [new PlanDiagnostic(
                PlanDiagnosticCodes.MissingSupply, PlanDiagnosticSeverity.Warning, "Input has no supply.",
                [new PlanElementReference(node.Id, input.Id)])]);
        Assert.DoesNotContain("calculation-warning", view.NodeRoot.Classes);
        Assert.Contains("calculation-warning", portView.Classes);
            Assert.Equal("Input has no supply.", Assert.Single(portView.Diagnostics).Message);
            Assert.True(portView.FindControl<PathIcon>("ProductIcon")!.IsVisible);
            Assert.True(portView.DiagnosticAnchor.IsVisible);
            Assert.Equal("Authored error", node.Error);

            view.SetCalculation(PlanningMode.TargetDriven, null, []);
            Assert.False(portView.DiagnosticAnchor.IsVisible);
            Assert.DoesNotContain("calculation-warning", portView.Classes);
            Assert.DoesNotContain("calculation-warning", view.NodeRoot.Classes);
            Assert.Equal("Ore", ToolTip.GetTip(portView));
            Assert.Equal("Authored error", node.Error);
            Assert.True(view.TryFindResource("AppDangerBrush", view.ActualThemeVariant, out var resource));
            var danger = Assert.IsAssignableFrom<IBrush>(resource);
            Assert.All(view.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("node-edge")),
                border => Assert.Equal(danger, border.BorderBrush));
            portView.ProductName = "Iron ore";
            Assert.Equal("Iron ore", ToolTip.GetTip(portView));
        } finally {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ProductionGeometryUsesWholeGridCellsAndMeasuredOuterAnchors() {
        foreach (var orientation in Enum.GetValues<NodeOrientation>()) {
            var portCounts = from inputs in Enumerable.Range(0, 6)
                             from outputs in Enumerable.Range(0, 6)
                             select (inputs, outputs);
            foreach (var (inputCount, outputCount) in portCounts) {
                var node = new RecipeNode("machine", "recipe", new Position(13, 27)) { Orientation = orientation };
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
        var node = new RecipeNode("machine", "recipe", default);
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

    [Fact]
    public void MirroringReversesPortOrderAlongTheSide() {
        var node = new RecipeNode("machine", "recipe", default);
        node.InputPorts.Add(new InputPort("Ore"));
        node.InputPorts.Add(new InputPort("Coal"));
        node.InputPorts.Add(new InputPort("Water"));

        var first = NodeLayout.GetPortBounds(node, node.InputPorts[0]);
        var last = NodeLayout.GetPortBounds(node, node.InputPorts[2]);
        Assert.True(last.Top > first.Top);

        node.Mirrored = true;

        Assert.Equal(last.Top, NodeLayout.GetPortBounds(node, node.InputPorts[0]).Top);
        Assert.Equal(first.Top, NodeLayout.GetPortBounds(node, node.InputPorts[2]).Top);
    }

    [Fact]
    public void MirroringLeavesTheNodeSizeAndPortEndsUnchanged() {
        var node = new RecipeNode("machine", "recipe", default) { Orientation = NodeOrientation.Vertical };
        node.InputPorts.Add(new InputPort("Ore"));
        var normal = NodeLayout.GetSize(node);
        var port = NodeLayout.GetPortAnchorOffset(node, node.InputPorts[0]);

        node.Mirrored = true;

        Assert.Equal(normal, NodeLayout.GetSize(node));
        Assert.Equal(port, NodeLayout.GetPortAnchorOffset(node, node.InputPorts[0]));
    }
}
