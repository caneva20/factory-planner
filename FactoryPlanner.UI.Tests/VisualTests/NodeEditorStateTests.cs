using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FactoryPlanner.UI;
using FactoryPlanner.UI.Views;
using System.Linq;

namespace FactoryPlanner.UI.Tests.VisualTests;

/// <summary>
/// Node rendering state, converted from the former Nodes_Minimum and
/// Nodes_Detail snapshot tests.
/// </summary>
public sealed class NodeEditorStateTests {
    [AvaloniaFact]
    public async Task MinimumWindowFitsTheWholeGraphByScalingBelowFullZoom() {
        using var fixture = PlanEditorStateFixture.Open(720, 480, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForStatus(fixture.View, "Incomplete plan");

        var viewport = fixture.Viewport;
        Assert.InRange(viewport.Zoom, EditorConstants.MinimumZoom, EditorConstants.DefaultZoom);
        Assert.True(viewport.Zoom < EditorConstants.DefaultZoom,
            "The seeded graph should not fit a 720x480 window at full zoom.");

        foreach (var node in fixture.View.GetVisualDescendants().OfType<NodeView>()) {
            var topLeft = node.TranslatePoint(new Point(0, 0), viewport)!.Value;
            var bottomRight = node.TranslatePoint(new Point(node.Bounds.Width, node.Bounds.Height), viewport)!.Value;
            Assert.InRange(topLeft.X, -1, viewport.Bounds.Width + 1);
            Assert.InRange(bottomRight.X, -1, viewport.Bounds.Width + 1);
            Assert.InRange(topLeft.Y, -1, viewport.Bounds.Height + 1);
            Assert.InRange(bottomRight.Y, -1, viewport.Bounds.Height + 1);
        }

        // Per-line solving zeroes every affected line instead of leaving counts pending.
        var smelter = fixture.View.GetVisualDescendants().OfType<NodeView>()
            .Single(view => view.Node.Label == "Smelt iron");
        var computed = smelter.FindControl<TextBlock>("ComputedCountText")!;
        Assert.True(computed.IsVisible);
        Assert.Equal("0", computed.Text);
    }

    [AvaloniaFact]
    public async Task DetailStateSelectsTheSmelterAndDecoratesItsPorts() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForStatus(fixture.View, "Incomplete plan");

        var view = fixture.View.GetVisualDescendants().OfType<NodeView>()
            .Single(candidate => candidate.Node.Label == "Smelt iron");
        view.Node.InputPorts[0].ValueLabel = "2032";
        view.Node.OutputPorts[0].ValueLabel = "1016";
        view.Rebuild();
        view.IsSelected = true;
        view.SetPortConnected(view.Node.OutputPorts[0], false);
        view.SetPortPending(view.Node.OutputPorts[0], true);
        fixture.Flush();

        Assert.True(view.NodeRoot.Classes.Contains("selected"));
        Assert.True(view.IsSelected);
        var computed = view.FindControl<TextBlock>("ComputedCountText")!;
        Assert.True(computed.IsVisible);
        Assert.Equal("0", computed.Text);

        var ports = view.GetVisualDescendants().OfType<NodePortView>().ToList();
        var input = ports.Single(candidate => candidate.IsInput);
        var output = ports.Single(candidate => !candidate.IsInput);
        Assert.Equal("2032", input.ValueLabel);
        Assert.Equal("1016", output.ValueLabel);
        Assert.False(output.IsConnected);
        Assert.True(output.Classes.Contains("free"));
        Assert.True(output.Classes.Contains("pending"));

        fixture.Viewport.SetViewport(-450, 100, 1);
        fixture.Flush();
        Assert.Equal(new Point(-450, 100), fixture.Viewport.PanOffset);
        Assert.Equal(1, fixture.Viewport.Zoom);
    }
}
