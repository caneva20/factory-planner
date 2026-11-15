using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FactoryPlanner.UI;
using FactoryPlanner.UI.Views;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Definitions;
using FactoryPlanner.Calculation;
using FactoryPlanner.UI.Controls;
using SkiaSharp;
using System.Linq;

namespace FactoryPlanner.UI.Tests.VisualTests;

/// <summary>
/// Node rendering state, converted from the former Nodes_Minimum and
/// Nodes_Detail snapshot tests.
/// </summary>
public sealed class NodeEditorStateTests {
    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void PortRatesComeFromTheCalculationWithoutChangingTheModel(string theme) {
        using var fixture = PlanEditorStateFixture.Open(1100, 720,
            theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light);
        var view = fixture.View.GetVisualDescendants().OfType<NodeView>()
            .Single(candidate => candidate.Node.Label == "Smelt iron");
        var modelPort = (NodePort)view.Node.InputPorts[0];
        modelPort.ValueLabel = null;
        view.Rebuild();
        view.SetPortRates(new Dictionary<Guid, double>());
        fixture.Flush();
        var unrated = view.GetVisualDescendants().OfType<NodePortView>().Single(port => port.IsInput);
        Assert.Null(unrated.ValueLabel);
        Assert.False(unrated.FindControl<TextBlock>("ValueText")!.IsVisible);

        view.SetPortRates(new Dictionary<Guid, double> { [modelPort.Id] = 1.5 });
        foreach (var (unit, label) in new[] { (RateUnit.Second, "1.5/s"), (RateUnit.Minute, "90/min"), (RateUnit.Hour, "5400/h") }) {
            view.RateUnit = unit;
            fixture.Flush();
            var port = view.GetVisualDescendants().OfType<NodePortView>().Single(port => port.IsInput);
            Assert.Equal(label, port.ValueLabel);
            Assert.True(port.FindControl<TextBlock>("ValueText")!.IsVisible);
            Assert.Null(modelPort.ValueLabel);
        }
        modelPort.ValueLabel = "23.5/min";
        view.Rebuild();
        view.RateUnit = RateUnit.Second;
        fixture.Flush();
        var supplied = view.GetVisualDescendants().OfType<NodePortView>().Single(port => port.IsInput);
        Assert.Equal("23.5/min", supplied.ValueLabel);
    }

    [AvaloniaTheory]
    [InlineData(NodeOrientation.Horizontal, "Dark")]
    [InlineData(NodeOrientation.Vertical, "Light")]
    [InlineData(NodeOrientation.Left, "Light")]
    [InlineData(NodeOrientation.Up, "Dark")]
    public void PortTintAndThickerSocketsPreserveAnchorsAndStateOutlines(NodeOrientation orientation, string theme) {
        using var fixture = PlanEditorStateFixture.Open(1100, 720,
            theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light);
        var view = fixture.View.GetVisualDescendants().OfType<NodeView>()
            .Single(candidate => candidate.Node.Label == "Smelt iron");
        view.Node.Orientation = orientation;
        view.Rebuild();
        fixture.Flush();
        var vertical = orientation is NodeOrientation.Vertical or NodeOrientation.Up;
        foreach (var port in view.GetVisualDescendants().OfType<NodePortView>()) {
            var tint = port.FindControl<Avalonia.Controls.Shapes.Path>("ItemTint")!;
            Assert.Equal(port.ItemBrush, tint.Fill);
            Assert.Equal(.22, tint.Opacity);
            var socket = port.FindControl<Border>("Socket")!;
            Assert.Equal(new Size(vertical ? 20 : 10, vertical ? 10 : 20), socket.Bounds.Size);
            Assert.Equal(new Thickness(3), socket.BorderThickness);
            var center = socket.TranslatePoint(new Point(socket.Bounds.Width / 2, socket.Bounds.Height / 2), port)!.Value;
            Assert.Equal(port.AnchorOffset, center);
            var outline = port.FindControl<Avalonia.Controls.Shapes.Path>("Outline")!;
            port.Classes.Add("selected");
            fixture.Flush();
            Assert.Equal(2, outline.StrokeThickness);
            var selectionBrush = outline.Stroke;
            port.Classes.Add("calculation-error");
            fixture.Flush();
            Assert.Equal(2, outline.StrokeThickness);
            Assert.Equal(selectionBrush, outline.Stroke);
            Assert.Equal(port.ItemBrush, tint.Fill);
        }
    }

    [AvaloniaTheory]
    [InlineData(NodeOrientation.Horizontal)]
    [InlineData(NodeOrientation.Vertical)]
    [InlineData(NodeOrientation.Left)]
    [InlineData(NodeOrientation.Up)]
    public void SelectionUsesOnlyTheBodyAndEmptyPortGapsCanStartAMarquee(NodeOrientation orientation) {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var view = fixture.View.GetVisualDescendants().OfType<NodeView>()
            .Single(candidate => candidate.Node.Label == "Smelt iron");
        view.Node.Orientation = orientation;
        view.Rebuild();
        fixture.Flush();
        var body = NodeLayout.GetBodyBounds(view.Node);
        Point Screen(Point local) => view.TranslatePoint(local, fixture.Window)!.Value;
        var start = Screen(new Point(-10, -10));
        var portOnlyEnd = body.X > 0 ? new Point(body.Left - 10, body.Bottom + 10)
            : new Point(body.Right + 10, body.Top - 10);
        fixture.Drag(start, Screen(portOnlyEnd));
        Assert.Empty(fixture.View.GetVisualDescendants().OfType<RecipePicker>());
        Assert.False(view.IsSelected);
        fixture.Drag(Screen(new Point(-50, -50)), Screen(body.Center));
        Assert.Empty(fixture.View.GetVisualDescendants().OfType<RecipePicker>());
        Assert.True(view.IsSelected);
        var position = view.Node.Position;
        var gap = body.X > 0 ? new Point(10, 10) : new Point(body.Right - 10, 10);
        fixture.Click(Screen(gap));
        Assert.False(view.IsSelected);
        var dragGap = body.X > 0 ? new Point(40, 10) : new Point(body.Right - 40, 10);
        fixture.Drag(Screen(dragGap), Screen(body.Center));
        Assert.True(view.IsSelected);
        Assert.Equal(position, view.Node.Position);
        Assert.Empty(fixture.View.GetVisualDescendants().OfType<RecipePicker>());
    }

    [AvaloniaFact]
    public async Task PortRateSuffixKeepsOriginalContentAndUpdatesToBareOrMissingLabels() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForCalculation(fixture.View);
        var port = fixture.View.GetVisualDescendants().OfType<NodePortView>().First();
        var text = port.FindControl<TextBlock>("ValueText")!;

        port.ValueLabel = "60.125/min";
        fixture.Flush();
        Assert.Equal("60.125/min", text.Text);
        var runs = text.Inlines!.OfType<Run>().ToArray();
        Assert.Equal(2, runs.Length);
        Assert.Equal("60.125", runs[0].Text);
        Assert.Equal("/min", runs[1].Text);
        Assert.Equal(9, runs[1].FontSize);
        Assert.Equal(13, runs[0].FontSize);

        port.ValueLabel = "2032";
        fixture.Flush();
        Assert.Equal("2032", text.Text);
        Assert.True(text.IsVisible);
        port.ValueLabel = null;
        fixture.Flush();
        Assert.False(text.IsVisible);
        Assert.True(string.IsNullOrEmpty(text.Text));
    }

    [AvaloniaFact]
    public async Task LongNamesAndRasterArtworkKeepTheStudyHierarchyWithoutChangingAnchors() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForCalculation(fixture.View);
        using var bitmap = new SKBitmap(64, 64);
        bitmap.Erase(SKColors.SteelBlue);
        using var image = SKImage.FromBitmap(bitmap);
        var icon = new DefinitionIcon(IconFormat.Png, image.Encode(SKEncodedImageFormat.Png, 100).ToArray());
        EditorIconLibrary.Current = new EditorIconLibrary(location => location == "assembler.png" ? icon : null);

        var view = fixture.View.GetVisualDescendants().OfType<NodeView>()
            .Single(candidate => candidate.Node.Label == "Smelt iron");
        view.Node = new RecipeNode("assembler-2", "advanced-circuit", default) {
            Label = "Advanced circuit",
            Machine = new NodeMachine("assembler-2", "Assembling machine 2") { IconId = "assembler.png" },
            InputPorts = [new InputPort("Electronic circuit"), new InputPort("Plastic bar"), new InputPort("Copper cable")],
            OutputPorts = [new OutputPort("Advanced circuit")]
        };
        view.SetCalculation(PlanningMode.TargetDriven, 5.333333333m, []);
        fixture.Flush();

        var header = view.FindControl<TextBlock>("MachineName")!;
        var recipe = view.FindControl<TextBlock>("RecipeName")!;
        Assert.Equal("Assembling machine 2", header.Text);
        Assert.Equal("Advanced circuit", recipe.Text);
        Assert.True(view.FindControl<Border>("HeaderBar")!.IsVisualAncestorOf(header));
        Assert.True(view.TileHost.IsVisualAncestorOf(recipe));
        Assert.Equal(16, recipe.FontSize);
        Assert.Equal("", view.FindControl<TextBlock>("MachineSubtitle")!.Text);
        Assert.Null(view.FindControl<TextBlock>("RecipeAction"));
        Assert.Equal("Change recipe", ToolTip.GetTip(view.MachineSlot));
        Assert.Equal("5.333", view.Find<TextBlock>("ComputedCountText")!.Text);
        var slot = view.FindControl<Border>("MachineSlot")!;
        Assert.Equal(new Size(96, 96), slot.Bounds.Size);
        Assert.IsType<ImageBrush>(view.FindControl<PathIcon>("SlotIcon")!.Background);
        Assert.IsType<ImageBrush>(view.FindControl<PathIcon>("HeaderIcon")!.Background);
        var recipeBounds = recipe.Bounds;
        var anchors = view.GetVisualDescendants().OfType<NodePortView>().Select(port => port.AnchorOffset).ToArray();
        view.IsSelected = true;
        fixture.Flush();
        Assert.Equal(recipeBounds, recipe.Bounds);
        Assert.Equal(anchors, view.GetVisualDescendants().OfType<NodePortView>().Select(port => port.AnchorOffset).ToArray());
        Assert.Equal(3, view.GetVisualDescendants().OfType<NodePortView>().Count(port => port.IsInput));
    }

    [AvaloniaFact]
    public async Task ProductOverflowAndUnresolvedStateRemainAccessible() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Light);
        await CalculationVisualTestSupport.WaitForCalculation(fixture.View);
        var view = fixture.View.GetVisualDescendants().OfType<NodeView>()
            .Single(candidate => candidate.Node.Label == "Smelt iron");
        view.Node = new RecipeNode("missing", "missing", default) {
            Label = "Unresolved recipe",
            Error = "Recipe could not be resolved.",
            OutputPorts = [new OutputPort("Iron"), new OutputPort("Copper"),
                new OutputPort("Steel"), new OutputPort("Water")]
        };
        fixture.Flush();

        Assert.Contains("errored", view.NodeRoot.Classes);
        Assert.DoesNotContain("empty", view.NodeRoot.Classes);
        Assert.Equal("Unresolved machine", view.FindControl<TextBlock>("MachineName")!.Text);
        var products = view.FindControl<StackPanel>("ProductPreview")!;
        Assert.Equal(4, products.Children.Count);
        var overflow = Assert.IsType<TextBlock>(products.Children[3]);
        Assert.Equal("+1", overflow.Text);
        Assert.Equal("Water", ToolTip.GetTip(overflow));
        Assert.Equal(4, view.GetVisualDescendants().OfType<NodePortView>().Count());

        var requests = 0;
        view.OnRecipeRequested = () => requests++;
        Assert.True(view.MachineSlot.Focus());
        fixture.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null);
        fixture.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Equal(1, requests);

        view.Node = new RecipeNode("", "", default);
        fixture.Flush();
        Assert.Contains("empty", view.NodeRoot.Classes);
        Assert.DoesNotContain("errored", view.NodeRoot.Classes);
        Assert.Equal("Choose recipe", view.FindControl<TextBlock>("MachineName")!.Text);
        Assert.Empty(products.Children);
    }

    [AvaloniaFact]
    public async Task MinimumWindowFitsTheWholeGraphByScalingBelowFullZoom() {
        using var fixture = PlanEditorStateFixture.Open(720, 480, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForCalculation(fixture.View);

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
        var computed = smelter.Find<TextBlock>("ComputedCountText")!;
        Assert.True(computed.IsVisible);
        Assert.Equal("0", computed.Text);
    }

    [AvaloniaFact]
    public async Task DetailStateSelectsTheSmelterAndDecoratesItsPorts() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForCalculation(fixture.View);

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
        Assert.Equal("Smelt iron", view.FindControl<TextBlock>("RecipeName")!.Text);
        Assert.Equal(((FactoryPlanner.Models.RecipeNode)view.Node).Machine!.Name,
            view.FindControl<TextBlock>("MachineName")!.Text);
        Assert.NotEmpty(view.FindControl<StackPanel>("ProductPreview")!.Children);
        var computed = view.Find<TextBlock>("ComputedCountText")!;
        Assert.True(computed.IsVisible);
        Assert.Equal("0", computed.Text);

        var ports = view.GetVisualDescendants().OfType<NodePortView>().ToList();
        var input = ports.Single(candidate => candidate.IsInput);
        var output = ports.Single(candidate => !candidate.IsInput);
        Assert.All(ports, port => Assert.Contains("selected", port.Classes));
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
