using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.GraphitePreview;
using Xunit;

namespace FactoryPlanner.GraphitePreview.Tests;

public sealed class NodeComponentTests {
    [AvaloniaTheory]
    [InlineData(NodeFlow.LeftToRight)]
    [InlineData(NodeFlow.RightToLeft)]
    [InlineData(NodeFlow.TopToBottom)]
    [InlineData(NodeFlow.BottomToTop)]
    public void FlowAndSelectionPreserveBodyAndPortGeometry(NodeFlow flow) {
        var node = new NodeComponent { Specimen = NodeSpecimen.Circuits, Flow = flow };
        var window = new Window { Width = 700, Height = 550, Content = node };
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(4, Parts(node, "NodePort").Length);
            Assert.Equal(new Size(225, 200), Parts(node, "NodeBody").Single().Bounds.Size);
            var body = Position(node, Parts(node, "NodeBody").Single());
            var ports = Parts(node, "NodePort").Select(p => Position(node, p)).ToArray();
            var vertical = flow is NodeFlow.TopToBottom or NodeFlow.BottomToTop;
            var reverse = flow is NodeFlow.RightToLeft or NodeFlow.BottomToTop;
            Assert.All(Parts(node, "NodePort"), p => Assert.Equal(vertical ? new Size(75, 75) : new Size(100, 50), p.Bounds.Size));
            for (var i = 0; i < ports.Length; i++) {
                var leading = i < 3 ? !reverse : reverse;
                if (vertical) Assert.Equal(leading ? body.Top - 75 : body.Bottom, ports[i].Top);
                else Assert.Equal(leading ? body.Left - 100 : body.Right, ports[i].Left);
            }
            var before = node.Bounds.Size;
            node.IsSelected = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(before, node.Bounds.Size);
            Assert.Equal(body, Position(node, Parts(node, "NodeBody").Single()));
            Assert.Equal(ports, Parts(node, "NodePort").Select(p => Position(node, p)).ToArray());
            Assert.Equal(new Thickness(2), Parts(node, "NodeBody").Single().GetVisualChildren().OfType<Border>().Single().BorderThickness);
            Assert.Equal("12.5", node.GetVisualDescendants().OfType<TextBox>().Single().Text);
            Assert.All(node.GetVisualDescendants().OfType<Image>(), image => Assert.NotNull(image.Source));
            Capture(window, $"node-circuits-{flow}");
        } finally { window.Close(); }
    }

    [AvaloniaFact]
    public void WindowControlsUpdateMountedNode() {
        var window = new NodesWindow();
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var node = window.GetVisualDescendants().OfType<NodeComponent>().Single();
            var combos = window.GetVisualDescendants().OfType<ComboBox>().ToArray();
            combos.Single(c => c.Name == "NodeSample").SelectedIndex = 2;
            combos.Single(c => c.Name == "NodeFlow").SelectedIndex = 2;
            window.GetVisualDescendants().OfType<ToggleSwitch>().Single(t => t.Name == "NodeSelection").IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Same(NodeSpecimen.LongNames, node.Specimen);
            Assert.Equal(NodeFlow.TopToBottom, node.Flow);
            Assert.True(node.IsSelected);
            Assert.Contains(node.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == NodeSpecimen.LongNames.Recipe);
            Assert.Equal("99999.125", node.GetVisualDescendants().OfType<TextBox>().Single().Text);
            Assert.Equal(4, Parts(node, "NodePort").Length);
            Capture(window, "nodes-long-names");
        } finally { window.Close(); }
    }

    private static Control[] Parts(NodeComponent node, string name) =>
        node.GetVisualDescendants().OfType<Control>().Where(c => c.Name == name).ToArray();

    private static Rect Position(NodeComponent node, Control part) =>
        new(part.TranslatePoint(default, node) ?? throw new InvalidOperationException("Node part is not mounted."), part.Bounds.Size);

    private static void Capture(Window window, string name) {
        var directory = Path.Combine(Path.GetTempPath(), "opencode", "graphite-preview");
        Directory.CreateDirectory(directory);
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.Save(Path.Combine(directory, name + ".png"), PngBitmapEncoderOptions.Default);
    }
}
