using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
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
        var recipe = Assert.IsType<RecipeNode>(node);
        Assert.Equal(("smelter", "smelt"), (recipe.MachineId, recipe.RecipeId));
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
        Assert.Equal("smelt", Assert.IsType<RecipeNode>(node).RecipeId);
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
        app.Application.ActiveWorkspace!.UpdatePlanSettings(Plan(app).Id, new PlanSettings {
            Mode = PlanningMode.CapacityDriven,
            Objective = PlanningObjective.MaximizeTargetOutput
        });
        AddNodeAt(app, new Point(300, 300));
        var count = NodeViews(app)[0].FindControl<TextBox>("CountBox")!;
        app.Click(count);
        count.Text = "2.5";
        app.Click(NodeViews(app)[0].FindControl<Control>("HeaderBar")!);
        Assert.Equal(2.5m, Assert.IsType<RecipeNode>(Plan(app).Nodes[0]).MachineCount);
        Assert.Empty(app.Window.OwnedWindows);
    }

    [AvaloniaFact]
    public void DisablingSnapToGridLetsNodesLandOffTheGrid() {
        using var app = OpenEditor();
        app.Settings.SnapToGrid = false;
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
        Assert.Equal(1, app.Find<ListBox>("BoundaryList").SelectedIndex);
        app.Press(Key.Up);
        Assert.Equal(0, app.Find<ListBox>("BoundaryList").SelectedIndex);
        app.Press(Key.Up);
        Assert.Equal(list.Items.Count - 1, list.SelectedIndex);
        app.Press(Key.Down);
        Assert.Equal(0, app.Find<ListBox>("BoundaryList").SelectedIndex);
        app.Press(Key.Down);
        Assert.Equal(1, app.Find<ListBox>("BoundaryList").SelectedIndex);
        app.Press(Key.Down);
        Assert.Equal(0, list.SelectedIndex);
        app.Press(Key.Down);
        Assert.Equal(1, list.SelectedIndex);
        var selected = Assert.IsType<RecipeChoice>(list.SelectedItem);
        app.Press(Key.Enter);
        Assert.Equal(selected.RecipeId, Assert.IsType<RecipeNode>(Assert.Single(Plan(app).Nodes)).RecipeId);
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
        Assert.Equal(1, app.Find<ListBox>("BoundaryList").SelectedIndex);
        app.Press(Key.Up);
        app.Press(Key.Up);
        Assert.Equal(list.Items.Count - 1, list.SelectedIndex);
        app.Press(Key.Down);
        app.Press(Key.Down);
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
        Assert.Empty(picker.FindControl<ListBox>("BoundaryList")!.Items);
        app.Click(app.Find<Control>("PickerLayer"));
        Assert.Empty(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        Assert.Same(node, Assert.Single(Plan(app).Nodes));
        Assert.Equal("smelt", Assert.IsType<RecipeNode>(node).RecipeId);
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
    public void SetTargetUsesTheRightClickedOutputAndConvertsDisplayRates() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var recipe = Assert.IsType<RecipeNode>(Assert.Single(Plan(app).Nodes));
        var output = NodeViews(app)[0].GetVisualDescendants().OfType<NodePortView>().Single(port => !port.IsInput);
        var point = CenterOf(app, output);
        app.Window.MouseMove(point);
        app.Window.MouseDown(point, MouseButton.Right);
        app.Window.MouseUp(point, MouseButton.Right);
        AppHarness.Settle();
        var editor = app.Window.GetVisualDescendants().OfType<PlanEditor>().Single();
        var menu = editor.FindControl<ContextMenu>("EditorContextMenu")!;
        var action = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Set _target"));
        action.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        AppHarness.Settle();

        var dialog = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        Assert.False(app.Find<ComboBox>("ItemInput", dialog).IsEnabled);
        Assert.Equal("plate", dialog.Model.SelectedItem!.Id);
        app.Find<TextBox>("RateInput", dialog).Text = "120";
        app.Click(app.FindByText<AppButton>("Save", dialog));

        var target = Assert.Single(Plan(app).Nodes.OfType<TargetNode>());
        Assert.Equal("plate", target.ItemId);
        Assert.Equal(2, target.Rate);
        var connection = Assert.Single(Plan(app).Connections);
        Assert.Same(recipe.OutputPorts[0], connection.OutputPort);
        Assert.Same(target.InputPorts[0], connection.InputPort);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoundaryDialogCannotAddToAClosedEditor(bool detach) {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var editor = app.Window.GetVisualDescendants().OfType<PlanEditor>().Single();
        var input = NodeViews(app)[0].GetVisualDescendants().OfType<NodePortView>().Single(port => port.IsInput);
        app.Drag(CenterOf(app, input), CanvasPoint(app, new Point(250, 250)));
        ChooseBoundary(app);
        var dialog = Assert.IsType<BoundaryEditorDialog>(app.Dialog);

        if (detach) app.Find<ContentControl>("EditorHost").Content = null;
        else editor.Dispose();
        app.Click(app.FindByText<AppButton>("Save", dialog));

        Assert.Single(Plan(app).Nodes);
        Assert.Empty(Plan(app).Connections);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoundaryDialogRevalidatesItsSourceBeforeAdding(bool remove) {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var recipe = Assert.IsType<RecipeNode>(Assert.Single(Plan(app).Nodes));
        var input = NodeViews(app)[0].GetVisualDescendants().OfType<NodePortView>().Single(port => port.IsInput);
        app.Drag(CenterOf(app, input), CanvasPoint(app, new Point(250, 250)));
        ChooseBoundary(app);
        var dialog = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        if (remove) Plan(app).Nodes.Remove(recipe);
        else {
            var recipes = app.Application.ActiveWorkspace!.Recipes;
            recipes.ChangeRecipe(recipe, recipes.Choices.Single(choice => choice.RecipeId == "smelt"));
        }

        app.Click(app.FindByText<AppButton>("Save", dialog));

        Assert.Equal(remove ? 0 : 1, Plan(app).Nodes.Count);
        Assert.Empty(Plan(app).Connections);
    }

    [AvaloniaFact]
    public void ConnectionPickerCannotAddARecipeAfterItsSourcePortWasRemoved() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var recipe = Assert.IsType<RecipeNode>(Assert.Single(Plan(app).Nodes));
        var input = NodeViews(app)[0].GetVisualDescendants().OfType<NodePortView>().Single(port => port.IsInput);
        app.Drag(CenterOf(app, input), CanvasPoint(app, new Point(250, 250)));
        var recipes = app.Application.ActiveWorkspace!.Recipes;
        recipes.ChangeRecipe(recipe, recipes.Choices.Single(choice => choice.RecipeId == "smelt"));

        app.Click(app.Find<AppButton>("SelectButton"));

        Assert.Single(Plan(app).Nodes);
        Assert.Empty(Plan(app).Connections);
        Assert.False(input.IsPending);
    }

    [AvaloniaTheory]
    [InlineData(true, "detach")]
    [InlineData(true, "dispose")]
    [InlineData(true, "remove")]
    [InlineData(false, "detach")]
    [InlineData(false, "dispose")]
    [InlineData(false, "remove")]
    public void BoundaryEditCannotChangeAnObsoleteNode(bool supply, string invalidate) {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var port = NodeViews(app)[0].GetVisualDescendants().OfType<NodePortView>()
            .Single(candidate => candidate.IsInput == supply);
        app.Drag(CenterOf(app, port), CanvasPoint(app, new Point(supply ? 250 : 1000, 250)));
        ChooseBoundary(app);
        var add = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        app.Find<TextBox>("RateInput", add).Text = "60";
        app.Click(app.FindByText<AppButton>("Save", add));

        var boundary = Plan(app).Nodes.Single(node => supply ? node is SupplyNode : node is TargetNode);
        var editor = app.Window.GetVisualDescendants().OfType<PlanEditor>().Single();
        editor.FitToContent();
        AppHarness.Settle();
        var boundaryView = NodeViews(app).Single(view => ReferenceEquals(view.Node, boundary));
        app.Click(boundaryView.TileHost);
        var edit = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        app.Find<TextBox>("RateInput", edit).Text = "120";

        switch (invalidate) {
            case "detach": app.Find<ContentControl>("EditorHost").Content = null; break;
            case "dispose": editor.Dispose(); break;
            case "remove": Plan(app).Nodes.Remove(boundary); break;
        }
        app.Click(app.FindByText<AppButton>("Save", edit));

        if (boundary is SupplyNode external) Assert.Equal(1d, external.MaximumRate);
        else Assert.Equal(1d, ((TargetNode)boundary).Rate);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoundaryRejectsASecondRecipeConnection(bool supply) {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var firstView = NodeViews(app).Single();
        var firstPort = firstView.GetVisualDescendants().OfType<NodePortView>()
            .Single(port => port.IsInput == supply);
        app.Drag(CenterOf(app, firstPort), CanvasPoint(app, new Point(supply ? 250 : 1000, 250)));
        ChooseBoundary(app);
        var dialog = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        app.Find<TextBox>("RateInput", dialog).Text = "60";
        app.Click(app.FindByText<AppButton>("Save", dialog));
        var original = Assert.Single(Plan(app).Connections);

        AddNodeAt(app, new Point(550, 650), "Press");
        var secondView = NodeViews(app).Single(view =>
            view.Node is RecipeNode && !ReferenceEquals(view.Node, firstView.Node));
        var secondPort = secondView.GetVisualDescendants().OfType<NodePortView>()
            .Single(port => port.IsInput == supply);
        var boundaryView = NodeViews(app).Single(view => supply ? view.Node is SupplyNode : view.Node is TargetNode);
        var boundaryPort = boundaryView.GetVisualDescendants().OfType<NodePortView>().Single();

        app.Drag(CenterOf(app, supply ? boundaryPort : secondPort),
            CenterOf(app, supply ? secondPort : boundaryPort));

        Assert.Same(original, Assert.Single(Plan(app).Connections));
        Assert.Equal(3, Plan(app).Nodes.Count);
        Assert.Empty(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        Assert.Empty(app.Window.OwnedWindows);
    }

    [AvaloniaTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void ConnectedBoundaryPickerClearsPendingStateAndHonorsCancellation(bool supply, bool cancel) {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var port = NodeViews(app)[0].GetVisualDescendants().OfType<NodePortView>()
            .Single(candidate => candidate.IsInput == supply);
        var paths = app.Window.GetVisualDescendants().OfType<ConnectionPathView>().Count();
        app.Drag(CenterOf(app, port), CanvasPoint(app, new Point(supply ? 250 : 1000, 250)));
        ChooseBoundary(app);
        var dialog = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        Assert.Empty(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        Assert.False(port.IsPending);
        Assert.Equal(paths, app.Window.GetVisualDescendants().OfType<ConnectionPathView>().Count());
        if (!supply) app.Find<TextBox>("RateInput", dialog).Text = "60";

        app.Click(app.FindByText<AppButton>(cancel ? "Cancel" : "Save", dialog));

        Assert.False(port.IsPending);
        Assert.Equal(cancel ? 1 : 2, Plan(app).Nodes.Count);
        Assert.Equal(cancel ? 0 : 1, Plan(app).Connections.Count);
        if (!cancel) {
            if (supply) Assert.Single(Plan(app).Nodes.OfType<SupplyNode>());
            else Assert.Single(Plan(app).Nodes.OfType<TargetNode>());
        }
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
        Assert.False(input.IsPending);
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

    private static void ChooseBoundary(AppHarness app) {
        var list = app.Find<ListBox>("BoundaryList");
        list.SelectedItem = Assert.Single(list.Items);
        app.Click(app.Find<AppButton>("SelectButton"));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void EmptyCanvasPickerAddsSupplyAndTargetAtTheClickedPosition(bool supply) {
        using var app = OpenEditor();
        app.DoubleClick(CanvasPoint(app, new Point(500, 400)));
        var list = app.Find<ListBox>("BoundaryList");
        Assert.Equal(2, list.Items.Count);
        var recipes = app.Find<ListBox>("ChoiceList");
        Assert.True(list.TranslatePoint(new Point(0, list.Bounds.Height), app.Window)!.Value.Y
            <= recipes.TranslatePoint(default, app.Window)!.Value.Y);
        app.Type(supply ? "Supply" : "Target");
        Assert.Single(list.Items);
        Assert.Empty(app.Find<ListBox>("ChoiceList").Items);
        app.Press(Key.Enter);

        var dialog = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        Assert.True(app.Find<ComboBox>("ItemInput", dialog).IsEnabled);
        app.Find<ComboBox>("ItemInput", dialog).SelectedIndex = 0;
        app.Find<TextBox>("RateInput", dialog).Text = "60";
        app.Click(app.FindByText<AppButton>("Save", dialog));

        var node = Assert.Single(Plan(app).Nodes);
        Assert.Equal(supply, node is SupplyNode);
        Assert.Equal(!supply, node is TargetNode);
        Assert.Empty(Plan(app).Connections);
        var size = NodeLayout.GetSize(node);
        Assert.InRange(Math.Abs(node.Position.X + size.Width / 2 - 500), 0, GridSpacing / 2);
        Assert.InRange(Math.Abs(node.Position.Y + size.Height / 2 - 400), 0, GridSpacing / 2);
    }
}
