using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.E2E;

public sealed class CanvasEditingTests {
    private const double GridSpacing = 25;

    [AvaloniaFact]
    public void DoubleClickingTheCanvasAddsASnappedNode() {
        using var app = OpenEditor();

        AddNodeAt(app, new Point(300, 300));

        var node = Assert.Single(Plan(app).Nodes);
        Assert.Equal("Smelt", node.Label);
        Assert.Equal(("smelter", "smelt"), (node.MachineId, node.RecipeId));
        Assert.Equal(0, node.Position.X % GridSpacing);
        Assert.Equal(0, node.Position.Y % GridSpacing);
        Assert.Single(NodeViews(app));
    }

    [AvaloniaFact]
    public void CancellingTheRecipePickerAddsNoNode() {
        using var app = OpenEditor();

        app.DoubleClick(CanvasPoint(app, new Point(300, 300)));
        app.Press(Key.Escape);

        Assert.Empty(Plan(app).Nodes);
    }

    [AvaloniaFact]
    public void SearchingTheRecipePickerFiltersTheChoices() {
        using var app = OpenEditor();

        app.DoubleClick(CanvasPoint(app, new Point(300, 300)));
        app.Find<TextBox>("SearchInput").Text = "pre";
        AppHarness.Settle();

        var choice = Assert.Single(app.Find<ListBox>("ChoiceList").Items.OfType<RecipeChoice>());
        Assert.Equal("Press", choice.RecipeName);
    }

    [AvaloniaFact]
    public void ClickingTheNodeIconChangesItsRecipeAndDropsStaleConnections() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(250, 250));
        AddNodeAt(app, new Point(750, 250), "Press");
        var views = NodeViews(app);
        var ports = views.SelectMany(view => view.GetVisualDescendants().OfType<NodePortView>()).ToList();
        var output = ports.First(port => !port.IsInput && port.GetVisualAncestors().Contains(views[0]));
        var input = ports.First(port => port.IsInput && port.GetVisualAncestors().Contains(views[1]));
        app.Drag(CenterOf(app, output), CenterOf(app, input));
        Assert.Single(Plan(app).Connections);

        app.Click(views[1].FindControl<Control>("TileHost")!);
        PickRecipe(app, "Smelt");

        var node = Plan(app).Nodes[1];
        Assert.Equal("smelt", node.RecipeId);
        Assert.Empty(node.InputPorts);
        Assert.Empty(Plan(app).Connections);
    }

    [AvaloniaFact]
    public void PortsOfDifferentItemsCannotBeConnected() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(250, 250), "Press");
        AddNodeAt(app, new Point(550, 250), "Press");
        var views = NodeViews(app);
        var ports = views.SelectMany(view => view.GetVisualDescendants().OfType<NodePortView>()).ToList();
        var output = ports.First(port => !port.IsInput && port.GetVisualAncestors().Contains(views[0]));
        var input = ports.First(port => port.IsInput && port.GetVisualAncestors().Contains(views[1]));

        app.Drag(CenterOf(app, output), CenterOf(app, input));

        Assert.Empty(Plan(app).Connections);
        Assert.Equal(2, Plan(app).Nodes.Count);
    }

    [AvaloniaFact]
    public void DroppingAConnectionOnTheCanvasOffersOnlyMatchingRecipes() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var view = NodeViews(app)[0];
        var input = view.GetVisualDescendants().OfType<NodePortView>().First(port => port.IsInput);

        app.Drag(CenterOf(app, input), CanvasPoint(app, new Point(250, 250)));

        var choice = Assert.Single(app.Find<ListBox>("ChoiceList").Items.OfType<RecipeChoice>());
        Assert.Equal("Smelt", choice.RecipeName);

        app.Click(app.Find<AppButton>("SelectButton"));

        Assert.Equal(2, Plan(app).Nodes.Count);
        Assert.Single(Plan(app).Connections);
    }

    [AvaloniaFact]
    public void DraggingANodeMovesItOntoTheGrid() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(300, 300));
        var node = Plan(app).Nodes[0];
        var before = node.Position;

        var center = CenterOf(app, NodeViews(app)[0]);
        app.Drag(center, center + new Point(110, 60));

        Assert.NotEqual(before, node.Position);
        Assert.Equal(0, node.Position.X % GridSpacing);
        Assert.Equal(0, node.Position.Y % GridSpacing);
    }

    [AvaloniaFact]
    public void SelectingANodeThenPressingDeleteRemovesIt() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(300, 300));

        app.Click(NodeViews(app)[0].FindControl<Control>("HeaderBar")!);
        app.Press(Key.Delete);

        Assert.Empty(Plan(app).Nodes);
        Assert.Empty(NodeViews(app));
    }

    [AvaloniaFact]
    public void PressingRRotatesTheSelectedNode() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(300, 300));
        var node = Plan(app).Nodes[0];
        app.Click(NodeViews(app)[0].FindControl<Control>("HeaderBar")!);
        foreach (var expected in new[] { NodeOrientation.Vertical, NodeOrientation.Left, NodeOrientation.Up, NodeOrientation.Horizontal }) {
            app.Press(Key.R);
            Assert.Equal(expected, node.Orientation);
        }
    }

    [AvaloniaFact]
    public void DragSelectingNodesAndPressingCtrlGGroupsThem() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(300, 300));
        AddNodeAt(app, new Point(800, 300));

        var origin = CanvasPoint(app, new Point(200, 200));
        app.Drag(origin, CanvasPoint(app, new Point(1250, 550)));
        app.Press(Key.G, RawInputModifiers.Control);

        var group = Assert.Single(Plan(app).Groups);
        Assert.Equal(2, group.Nodes.Count);
    }

    [AvaloniaFact]
    public void SavedNodesSurviveClosingAndReopeningTheFactory() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(300, 300));
        AddNodeAt(app, new Point(800, 300));
        var positions = Plan(app).Nodes.Select(node => node.Position).ToList();

        app.Press(Key.S, RawInputModifiers.Control);
        app.InvokeMenuItem("CloseFactoryMenuItem");
        app.Click(app.FindByText<FactoryPlanner.UI.Controls.AppButton>("Continue"));

        var reopened = Plan(app).Nodes;
        Assert.Equal(positions, reopened.Select(node => node.Position));
        Assert.Equal(2, NodeViews(app).Count);
    }

    [AvaloniaTheory]
    [InlineData(NodeOrientation.Horizontal)]
    [InlineData(NodeOrientation.Vertical)]
    [InlineData(NodeOrientation.Left)]
    [InlineData(NodeOrientation.Up)]
    public void DraggingFromAnOutputPortToAnInputPortConnectsTheNodes(NodeOrientation orientation) {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(250, 250));
        AddNodeAt(app, new Point(750, 250), "Press");
        var views = NodeViews(app);
        foreach (var view in views) {
            view.Node.Orientation = orientation;
            view.Rebuild();
        }
        AppHarness.Settle();
        var ports = views.SelectMany(view => view.GetVisualDescendants().OfType<NodePortView>()).ToList();
        var output = ports.First(port => !port.IsInput && port.GetVisualAncestors().Contains(views[0]));
        var input = ports.First(port => port.IsInput && port.GetVisualAncestors().Contains(views[1]));

        app.Drag(CenterOf(app, output), CenterOf(app, input));

        Assert.Single(Plan(app).Connections);
    }

    [AvaloniaFact]
    public void MachineCountEditsCommitWithoutOpeningTheRecipePicker() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(300, 300));
        var count = NodeViews(app)[0].FindControl<TextBox>("CountBox")!;
        app.Click(count);
        count.Text = "2.5";
        app.Click(NodeViews(app)[0].FindControl<Control>("HeaderBar")!);
        Assert.Equal(2.5m, Plan(app).Nodes[0].MachineCount);
        Assert.Empty(app.Window.OwnedWindows);
    }

    [AvaloniaFact]
    public void DisablingSnapToGridLetsNodesLandOffTheGrid() {
        using var app = OpenEditor();
        app.InvokeMenuItem("SnapToGridMenuItem");
        AddNodeAt(app, new Point(313, 307));
        var node = Plan(app).Nodes[0];
        var center = CenterOf(app, NodeViews(app)[0]);

        app.Drag(center, center + new Point(13, 7));

        Assert.NotEqual(0, node.Position.X % GridSpacing);
    }

    [AvaloniaFact]
    public void ZoomStripButtonsChangeTheZoomLevel() {
        using var app = OpenEditor();
        var level = app.Find<Button>("ZoomLevelButton");
        var initial = level.Content;

        app.Click(app.Find<Control>("ZoomInButton"));
        Assert.NotEqual(initial, level.Content);

        app.Click(level);
        Assert.Equal(initial, level.Content);
    }

    private static AppHarness OpenEditor() {
        var app = new AppHarness();
        app.Window.Width = 1600;
        app.Window.Height = 1000;
        AppHarness.Settle();
        app.CreateFactory("Alpha");
        app.CreatePlan("Main");

        return app;
    }

    private static Plan Plan(AppHarness app) => app.Application.ActiveWorkspace!.SelectedPlan!.Plan;

    private static List<NodeView> NodeViews(AppHarness app) =>
        app.Window.GetVisualDescendants().OfType<NodeView>().ToList();

    private static Point CanvasPoint(AppHarness app, Point offsetInViewport) {
        var viewport = app.Find<Control>("NodeViewport");

        return viewport.TranslatePoint(offsetInViewport, app.Window)!.Value;
    }

    private static Point CenterOf(AppHarness app, Control control) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), app.Window)!.Value;

    private static void AddNodeAt(AppHarness app, Point offsetInViewport, string recipe = "Smelt") {
        app.DoubleClick(CanvasPoint(app, offsetInViewport));
        PickRecipe(app, recipe);
    }

    [AvaloniaFact]
    public void PickerKeepsTheCanvasVisibleAndRetainsPreviewBetweenOpenings() {
        using var app = OpenEditor();
        app.DoubleClick(CanvasPoint(app, new Point(300, 300)));
        var picker = Assert.Single(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        Assert.Empty(app.Window.OwnedWindows);
        Assert.False(picker.Model.PreviewEnabled);
        Assert.True(app.Find<Control>("NodeViewport").IsEffectivelyVisible);
        app.Click(app.Find<ToggleSwitch>("PreviewSwitch"));
        Assert.True(picker.Model.PreviewEnabled);
        var previewWidth = picker.Bounds.Width;
        app.Press(Key.Escape);
        Assert.Empty(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        app.DoubleClick(CanvasPoint(app, new Point(300, 300)));
        picker = Assert.Single(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        Assert.True(picker.Model.PreviewEnabled);
        Assert.Equal(previewWidth, picker.Bounds.Width);
    }

    [AvaloniaFact]
    public void PickerArrowKeysWrapAndEnterAddsTheSelectedRecipe() {
        using var app = OpenEditor();
        app.DoubleClick(CanvasPoint(app, new Point(300, 300)));
        var list = app.Find<ListBox>("ChoiceList");
        Assert.True(app.Find<TextBox>("SearchInput").IsFocused);
        app.Press(Key.Up);
        Assert.Equal(list.Items.Count - 1, list.SelectedIndex);
        app.Press(Key.Down);
        Assert.Equal(0, list.SelectedIndex);
        app.Press(Key.Down);
        Assert.Equal(1, list.SelectedIndex);
        var selected = Assert.IsType<RecipeChoice>(list.SelectedItem);
        app.Press(Key.Enter);
        Assert.Equal(selected.RecipeId, Assert.Single(Plan(app).Nodes).RecipeId);
        Assert.Empty(app.Window.GetVisualDescendants().OfType<RecipePicker>());
    }

    [AvaloniaFact]
    public void PickerListNavigationWrapsAndCloseRestoresEditorFocus() {
        using var app = OpenEditor();
        var editor = app.Window.GetVisualDescendants().OfType<PlanEditor>().Single();
        editor.Focus();
        app.DoubleClick(CanvasPoint(app, new Point(300, 300)));
        var list = app.Find<ListBox>("ChoiceList");
        list.Focus();
        app.Press(Key.Up);
        Assert.Equal(list.Items.Count - 1, list.SelectedIndex);
        app.Press(Key.Down);
        Assert.Equal(0, list.SelectedIndex);
        app.Click(app.Find<Button>("CloseButton"));
        Assert.Empty(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        Assert.True(editor.IsFocused);
        Assert.Empty(Plan(app).Nodes);
    }

    [AvaloniaFact]
    public void PickerTabNavigationStaysInsideThePicker() {
        using var app = OpenEditor();
        app.DoubleClick(CanvasPoint(app, new Point(300, 300)));
        var picker = Assert.Single(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        for (var i = 0; i < 12; i++) {
            app.Press(Key.Tab);
            var focused = Assert.IsAssignableFrom<Visual>(app.Window.FocusManager!.GetFocusedElement());
            Assert.True(picker.IsVisualAncestorOf(focused));
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClosingEditorCancelsConnectionPickerAndClearsPendingPort(bool detach) {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var input = NodeViews(app)[0].GetVisualDescendants().OfType<NodePortView>().First(port => port.IsInput);
        app.Drag(CenterOf(app, input), CanvasPoint(app, new Point(250, 250)));
        Assert.True(input.IsPending);
        var editor = app.Window.GetVisualDescendants().OfType<PlanEditor>().Single();
        if (detach) app.Find<ContentControl>("EditorHost").Content = null;
        else editor.Dispose();
        AppHarness.Settle();
        Assert.Empty(editor.GetVisualDescendants().OfType<RecipePicker>());
        Assert.False(input.IsPending);
        Assert.Empty(editor.GetVisualDescendants().OfType<ConnectionPathView>());
        Assert.Single(Plan(app).Nodes);
        Assert.Empty(Plan(app).Connections);
    }

    [AvaloniaFact]
    public void EmptySearchDisablesSelectionAndCanBeCleared() {
        using var app = OpenEditor();
        app.DoubleClick(CanvasPoint(app, new Point(300, 300)));
        app.Type("no such recipe");
        Assert.Empty(app.Find<ListBox>("ChoiceList").Items);
        Assert.False(app.Find<AppButton>("SelectButton").IsEnabled);
        app.Press(Key.Enter);
        Assert.Empty(Plan(app).Nodes);
        app.Click(app.FindByText<Button>("Clear search"));
        Assert.NotEmpty(app.Find<ListBox>("ChoiceList").Items);
        Assert.True(app.Find<TextBox>("SearchInput").IsFocused);
    }

    [AvaloniaFact]
    public void OutsideClickDismissesWithoutChangingTheGraph() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(250, 250));
        var node = Plan(app).Nodes[0];
        app.Click(NodeViews(app)[0].FindControl<Control>("TileHost")!);
        var picker = Assert.Single(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        Assert.Equal("Change recipe", picker.Model.Title);
        app.Click(app.Find<Control>("PickerLayer"));
        Assert.Empty(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        Assert.Same(node, Assert.Single(Plan(app).Nodes));
        Assert.Equal("smelt", node.RecipeId);
    }

    [AvaloniaFact]
    public void PickerDoesNotRunCanvasDeleteOrRotationShortcuts() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(250, 250));
        app.Click(NodeViews(app)[0].FindControl<Control>("TileHost")!);
        var node = Plan(app).Nodes[0];
        var orientation = node.Orientation;
        app.Find<ListBox>("ChoiceList").Focus();
        app.Press(Key.Delete);
        app.Press(Key.R);
        Assert.Same(node, Assert.Single(Plan(app).Nodes));
        Assert.Equal(orientation, node.Orientation);
    }

    [AvaloniaFact]
    public void CancellingConnectionPickerRemovesThePendingCue() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var input = NodeViews(app)[0].GetVisualDescendants().OfType<NodePortView>().First(port => port.IsInput);
        var pathCount = app.Window.GetVisualDescendants().OfType<ConnectionPathView>().Count();
        app.Drag(CenterOf(app, input), CanvasPoint(app, new Point(250, 250)));
        var picker = Assert.Single(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        Assert.StartsWith("Produces ", picker.Model.Context);
        Assert.Equal(pathCount + 1, app.Window.GetVisualDescendants().OfType<ConnectionPathView>().Count());
        app.Press(Key.Escape);
        Assert.Equal(pathCount, app.Window.GetVisualDescendants().OfType<ConnectionPathView>().Count());
        Assert.Single(Plan(app).Nodes);
        Assert.Empty(Plan(app).Connections);
    }

    [Theory]
    [InlineData(100, 100, 1000, 650, false)]
    [InlineData(990, 640, 1000, 650, true)]
    [InlineData(350, 200, 400, 300, true)]
    public void PickerBoundsRemainInsideTheEditor(double x, double y, double width, double height, bool preview) {
        var bounds = PlanEditor.GetRecipePickerBounds(new Point(x, y), new Size(width, height), preview);
        Assert.True(bounds.X >= 8 && bounds.Y >= 8);
        Assert.True(bounds.Right <= width - 8 && bounds.Bottom <= height - 8);
        Assert.Equal(Math.Min(preview ? 575 : 350, width - 16), bounds.Width);
    }

    private static void PickRecipe(AppHarness app, string recipe) {
        var list = app.Find<ListBox>("ChoiceList");
        list.SelectedItem = list.Items.OfType<RecipeChoice>().Single(choice => choice.RecipeName == recipe);
        app.Click(app.Find<AppButton>("SelectButton"));
    }
}
