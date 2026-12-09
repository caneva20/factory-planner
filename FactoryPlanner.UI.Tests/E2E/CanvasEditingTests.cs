using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.ViewModels;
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

        var choice = Assert.Single(app.Find<ListBox>("ChoiceList").Items.OfType<RecipeOption>());
        Assert.Equal("Press", choice.RecipeName);
    }

    [AvaloniaFact]
    public void ClickingTheNodeIconChangesItsRecipeAndOffersOnlyRecipesThatKeepConnections() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(250, 250));
        AddNodeAt(app, new Point(750, 250), "Press");
        var views = NodeViews(app);
        var ports = views.SelectMany(view => view.GetVisualDescendants().OfType<NodePortView>()).ToList();
        var output = ports.First(port => !port.IsInput && port.GetVisualAncestors().Contains(views[0]));
        var input = ports.First(port => port.IsInput && port.GetVisualAncestors().Contains(views[1]));
        app.Drag(CenterOf(app, output), CenterOf(app, input));
        Assert.Single(Plan(app).Connections);

        app.Click(views[1].MachineSlot);
        var offered = app.Find<ListBox>("ChoiceList").Items.OfType<RecipeOption>().Select(choice => choice.RecipeName);
        Assert.DoesNotContain("Smelt", offered);
        app.Press(Key.Escape);

        Assert.Single(Plan(app).Connections);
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

        var choice = Assert.Single(app.Find<ListBox>("ChoiceList").Items.OfType<RecipeOption>());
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
    public void PressingShiftRFipsTheSelectedNode() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(300, 300));
        var node = Plan(app).Nodes[0];
        app.Click(NodeViews(app)[0].FindControl<Control>("HeaderBar")!);

        app.Press(Key.R, RawInputModifiers.Shift);
        Assert.Equal(NodeOrientation.Left, node.Orientation);

        app.Press(Key.R, RawInputModifiers.Shift);
        Assert.Equal(NodeOrientation.Horizontal, node.Orientation);
    }

    [AvaloniaFact]
    public void PressingMMirrorsTheSelectedNode() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(300, 300));
        var node = Plan(app).Nodes[0];
        app.Click(NodeViews(app)[0].FindControl<Control>("HeaderBar")!);

        app.Press(Key.M);
        Assert.True(node.Mirrored);

        app.Press(Key.M);
        Assert.False(node.Mirrored);
    }

    [AvaloniaFact]
    public void NewNodesUseTheConfiguredOrientationAndMirroring() {
        using var app = OpenEditor();
        app.Settings.DefaultNodeOrientation = NodeOrientation.Vertical;
        app.Settings.DefaultNodeMirror = true;

        AddNodeAt(app, new Point(300, 300));

        var node = Plan(app).Nodes[0];
        Assert.Equal(NodeOrientation.Vertical, node.Orientation);
        Assert.True(node.Mirrored);
    }

    [AvaloniaFact]
    public void DragSelectingNodesAndPressingCtrlGGroupsThem() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(300, 300));
        AddNodeAt(app, new Point(800, 300));

        // Start on empty canvas, not the first node's top-left header edge at (200, 200).
        var origin = CanvasPoint(app, new Point(150, 150));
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
        app.Click(NodeViews(app)[0].Find<Border>("CountLabel")!);
        var count = NodeViews(app)[0].Find<TextBox>("CountBox")!;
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
    public void PickerKeepsTheCanvasVisible() {
        using var app = OpenEditor();
        app.DoubleClick(CanvasPoint(app, new Point(300, 300)));
        Assert.Single(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        Assert.Empty(app.Window.OwnedWindows);
        Assert.True(app.Find<Control>("NodeViewport").IsEffectivelyVisible);
        app.Press(Key.Escape);
        Assert.Empty(app.Window.GetVisualDescendants().OfType<RecipePicker>());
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
        var selected = Assert.IsType<RecipeOption>(list.SelectedItem);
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
        Assert.Empty(PickerModel(app).Matches);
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
        app.Click(NodeViews(app)[0].MachineSlot);
        var picker = Assert.Single(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        Assert.Equal("Change recipe", picker.Model.Title);
        Assert.Empty(picker.FindControl<ListBox>("BoundaryList")!.Items);
        var outside = app.Find<Control>("PickerLayer").TranslatePoint(new Point(8, 8), app.Window)!.Value;
        var pickerOrigin = picker.TranslatePoint(default, app.Window)!.Value;
        Assert.False(new Rect(pickerOrigin, picker.Bounds.Size).Contains(outside));
        app.Window.MouseMove(outside);
        app.Window.MouseDown(outside, MouseButton.Left);
        app.Window.MouseUp(outside, MouseButton.Left);
        AppHarness.Settle();
        Assert.Empty(app.Window.GetVisualDescendants().OfType<RecipePicker>());
        Assert.Same(node, Assert.Single(Plan(app).Nodes));
        Assert.Equal("smelt", Assert.IsType<RecipeNode>(node).RecipeId);
    }

    [AvaloniaFact]
    public void PickerDoesNotRunCanvasDeleteOrRotationShortcuts() {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(250, 250));
        app.Click(NodeViews(app)[0].MachineSlot);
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
        var action = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Set production _goal"));
        action.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        AppHarness.Settle();

        var dialog = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        Assert.False(dialog.Model.CanChooseItem);
        Assert.Single(app.Find<ListBox>("ItemInput", dialog).Items);
        Assert.Equal("plate", dialog.Model.SelectedItem!.Id);
        SetRate(app, dialog, 120);
        app.Click(app.FindByText<AppButton>("Select", dialog));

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
        app.Click(app.FindByText<AppButton>("Select", dialog));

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

        app.Click(app.FindByText<AppButton>("Select", dialog));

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
        SetRate(app, add, 60);
        app.Click(app.FindByText<AppButton>("Select", add));

        var boundary = Plan(app).Nodes.Single(node => supply ? node is SupplyNode : node is TargetNode);
        var editor = app.Window.GetVisualDescendants().OfType<PlanEditor>().Single();
        editor.FitToContent();
        AppHarness.Settle();
        var boundaryView = NodeViews(app).Single(view => ReferenceEquals(view.Node, boundary));
        app.Click(boundaryView.BoundaryItemButton);
        var edit = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        SetRate(app, edit, 120);

        switch (invalidate) {
            case "detach": app.Find<ContentControl>("EditorHost").Content = null; break;
            case "dispose": editor.Dispose(); break;
            case "remove": Plan(app).Nodes.Remove(boundary); break;
        }
        app.Click(app.FindByText<AppButton>("Select", edit));

        if (boundary is SupplyNode external) Assert.Equal(1d, external.MaximumRate);
        else Assert.Equal(1d, ((TargetNode)boundary).Rate);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoundaryAcceptsASecondRecipeConnection(bool supply) {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var firstView = NodeViews(app).Single();
        var firstPort = firstView.GetVisualDescendants().OfType<NodePortView>()
            .Single(port => port.IsInput == supply);
        app.Drag(CenterOf(app, firstPort), CanvasPoint(app, new Point(supply ? 250 : 1000, 250)));
        ChooseBoundary(app);
        var dialog = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        SetRate(app, dialog, 60);
        app.Click(app.FindByText<AppButton>("Select", dialog));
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

        Assert.Equal(2, Plan(app).Connections.Count);
        Assert.Contains(original, Plan(app).Connections);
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
        if (!supply) SetRate(app, dialog, 60);

        app.Click(app.FindByText<AppButton>(cancel ? "Cancel" : "Select", dialog));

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
    [InlineData(100, 100, 1000, 650)]
    [InlineData(990, 640, 1000, 650)]
    [InlineData(350, 200, 400, 300)]
    public void PickerBoundsRemainInsideTheEditor(double x, double y, double width, double height) {
        var bounds = PlanEditor.GetRecipePickerBounds(new Point(x, y), new Size(width, height));
        Assert.True(bounds.X >= 8 && bounds.Y >= 8);
        Assert.True(bounds.Right <= width - 8 && bounds.Bottom <= height - 8);
        Assert.Equal(Math.Min(560, width - 16), bounds.Width);
    }

    private static RecipePickerViewModel PickerModel(AppHarness app) =>
        app.Window.GetVisualDescendants().OfType<RecipePicker>().Single().Model;

    private static void SetRate(AppHarness app, BoundaryEditorDialog dialog, double rate) =>
        app.Find<ValueSlider>("RateSlider", dialog).Value = rate;

    private static void PickRecipe(AppHarness app, string recipe) {
        var list = app.Find<ListBox>("ChoiceList");
        list.SelectedItem = list.Items.OfType<RecipeOption>().Single(choice => choice.RecipeName == recipe);
        app.Click(app.Find<AppButton>("SelectButton"));
    }

    [AvaloniaTheory]
    [InlineData(true, "cancel")]
    [InlineData(false, "cancel")]
    [InlineData(true, "escape")]
    [InlineData(false, "escape")]
    public void BoundaryDialogDismissalLeavesThePlanUnchanged(bool supply, string action) {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var port = NodeViews(app)[0].GetVisualDescendants().OfType<NodePortView>()
            .Single(candidate => candidate.IsInput == supply);
        app.Drag(CenterOf(app, port), CanvasPoint(app, new Point(supply ? 250 : 1000, 250)));
        ChooseBoundary(app);
        var dialog = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        var rate = app.Find<ValueSlider>("RateSlider", dialog);
        Assert.False(dialog.Model.CanChooseItem);
        Assert.Single(app.Find<ListBox>("ItemInput", dialog).Items);
        if (supply) {
            Assert.True(app.Find<ToggleSwitch>("UnlimitedInput", dialog).IsFocused);
            Assert.Equal("∞", dialog.Model.RateText);
            Assert.True(dialog.Model.IsUnlimited);
            Assert.False(rate.IsEnabled);
        } else {
            Assert.True(rate.IsKeyboardFocusWithin);
        }
        SetRate(app, dialog, 120);

        switch (action) {
            case "cancel": app.Click(app.FindByText<AppButton>("Cancel", dialog)); break;
            case "escape":
                dialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                app.Window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                AppHarness.Settle();
                break;
        }

        Assert.Empty(app.Window.OwnedWindows);
        Assert.Single(Plan(app).Nodes);
        Assert.Empty(Plan(app).Connections);
        Assert.False(port.IsPending);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoundaryDialogEnterValidatesAndSavesTheDisplayedRate(bool supply) {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var port = NodeViews(app)[0].GetVisualDescendants().OfType<NodePortView>()
            .Single(candidate => candidate.IsInput == supply);
        app.Drag(CenterOf(app, port), CanvasPoint(app, new Point(supply ? 250 : 1000, 250)));
        ChooseBoundary(app);
        var dialog = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        dialog.Model.RateText = "-1";
        Assert.False(dialog.Model.CanSelect);
        dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        dialog.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        AppHarness.Settle();
        Assert.Same(dialog, Assert.Single(app.Window.OwnedWindows));

        SetRate(app, dialog, 120);
        dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        app.Window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        AppHarness.Settle();

        Assert.Empty(app.Window.OwnedWindows);
        Assert.Single(Plan(app).Connections);
        if (supply) Assert.Equal(2d, Assert.Single(Plan(app).Nodes.OfType<SupplyNode>()).MaximumRate);
        else Assert.Equal(2d, Assert.Single(Plan(app).Nodes.OfType<TargetNode>()).Rate);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void LockedBoundaryItemDoubleClickValidatesAndConfirmsThePreselectedItem(bool supply) {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var port = NodeViews(app)[0].GetVisualDescendants().OfType<NodePortView>()
            .Single(candidate => candidate.IsInput == supply);
        app.Drag(CenterOf(app, port), CanvasPoint(app, new Point(supply ? 250 : 1000, 250)));
        ChooseBoundary(app);
        var dialog = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        Assert.False(dialog.Model.CanChooseItem);
        var items = app.Find<ListBox>("ItemInput", dialog);
        var item = Assert.Single(items.Items);
        Assert.Same(item, dialog.Model.SelectedItem);
        var tile = Assert.IsType<ListBoxItem>(items.ContainerFromIndex(0));
        var icon = tile.GetVisualDescendants().OfType<RecipeItemIcon>().Single();
        dialog.Model.RateText = "-1";

        app.DoubleClick(icon);

        Assert.Same(dialog, Assert.Single(app.Window.OwnedWindows));
        Assert.Equal("Enter a non-negative rate.", dialog.Model.Error);
        Assert.Empty(Plan(app).Connections);
        SetRate(app, dialog, 120);

        app.DoubleClick(icon);

        Assert.Empty(app.Window.OwnedWindows);
        Assert.Single(Plan(app).Connections);
        if (supply) Assert.Equal(2d, Assert.Single(Plan(app).Nodes.OfType<SupplyNode>()).MaximumRate);
        else Assert.Equal(2d, Assert.Single(Plan(app).Nodes.OfType<TargetNode>()).Rate);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoundaryDialogFilteringAndRateControlsKeepStableBounds(bool supply) {
        using var app = OpenEditor();
        app.DoubleClick(CanvasPoint(app, new Point(500, 400)));
        var boundaries = app.Find<ListBox>("BoundaryList");
        app.Type(supply ? "External supply" : "Production goal");
        boundaries.SelectedItem = Assert.Single(boundaries.Items);
        app.Click(app.Find<AppButton>("SelectButton"));
        var dialog = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        var bounds = dialog.Bounds;
        var items = app.Find<ListBox>("ItemInput", dialog);
        items.SelectedIndex = 0;
        var selected = dialog.Model.SelectedItem;
        app.Find<TextBox>("SearchInput", dialog).Text = "no matching item";
        AppHarness.Settle();
        Assert.Empty(items.Items);
        Assert.Same(selected, dialog.Model.SelectedItem);
        Assert.Equal(bounds, dialog.Bounds);
        app.Find<TextBox>("SearchInput", dialog).Text = "";
        AppHarness.Settle();
        Assert.NotEmpty(items.Items);
        var slider = app.Find<ValueSlider>("RateSlider", dialog);
        if (supply) {
            Assert.True(dialog.Model.IsUnlimited);
            Assert.False(slider.IsEnabled);
            app.Click(app.Find<ToggleSwitch>("UnlimitedInput", dialog));
            Assert.False(dialog.Model.IsUnlimited);
            Assert.True(slider.IsEnabled);
        }
        app.Click(slider.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, "240")));
        Assert.Equal("240", dialog.Model.RateText);
        Assert.Equal(240, slider.Value);
        slider.Value = 117;
        AppHarness.Settle();
        Assert.Equal("117", dialog.Model.RateText);
        slider.Value = 117.25;
        AppHarness.Settle();
        Assert.Equal("117.25", dialog.Model.RateText);
        Assert.Equal(117.25, slider.Value);
        dialog.Model.RateText = "1500";
        AppHarness.Settle();
        Assert.Equal(600, dialog.Model.SliderValue);
        if (supply) {
            app.Click(app.Find<ToggleSwitch>("UnlimitedInput", dialog));
            Assert.Equal("∞", dialog.Model.RateText);
            Assert.False(slider.IsEnabled);
        }
        Assert.Equal(bounds, dialog.Bounds);
        app.Click(app.FindByText<AppButton>("Cancel", dialog));
    }

    private static void ChooseBoundary(AppHarness app) {
        var list = app.Find<ListBox>("BoundaryList");
        list.SelectedItem = Assert.Single(list.Items);
        app.Click(app.Find<AppButton>("SelectButton"));
    }

    [AvaloniaTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void BoundaryItemDoubleClickConfirmsTheClickedItemAndCurrentRate(bool supply, bool icon) {
        using var app = OpenEditor();
        var dialog = OpenBoundaryDialog(app, supply);
        var items = app.Find<ListBox>("ItemInput", dialog);
        items.SelectedIndex = 0;
        if (!supply) dialog.Model.RateText = "1500";
        AppHarness.Settle();
        var tile = Assert.IsType<ListBoxItem>(items.ContainerFromIndex(1));
        var item = Assert.IsType<DefinitionItemDocument>(tile.DataContext);
        Control clicked = icon
            ? tile.GetVisualDescendants().OfType<RecipeItemIcon>().Single()
            : tile.GetVisualDescendants().OfType<TextBlock>().Single(label => label.Text == item.Name);

        app.DoubleClick(clicked);

        Assert.Empty(app.Window.OwnedWindows);
        if (supply) {
            var node = Assert.Single(Plan(app).Nodes.OfType<SupplyNode>());
            Assert.Equal(item.Id, node.ItemId);
            Assert.Null(node.MaximumRate);
        } else {
            var node = Assert.Single(Plan(app).Nodes.OfType<TargetNode>());
            Assert.Equal(item.Id, node.ItemId);
            Assert.Equal(25d, node.Rate);
        }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoundaryItemDoubleClickConfirmsAnAlreadySelectedSingleSearchResult(bool supply) {
        using var app = OpenEditor();
        var dialog = OpenBoundaryDialog(app, supply);
        var items = app.Find<ListBox>("ItemInput", dialog);
        items.SelectedIndex = 0;
        var selected = Assert.IsType<DefinitionItemDocument>(dialog.Model.SelectedItem);
        app.Find<TextBox>("SearchInput", dialog).Text = selected.Name;
        AppHarness.Settle();
        Assert.Same(selected, Assert.Single(items.Items));
        var tile = Assert.IsType<ListBoxItem>(items.ContainerFromIndex(0));

        app.DoubleClick(tile.GetVisualDescendants().OfType<RecipeItemIcon>().Single());

        Assert.Empty(app.Window.OwnedWindows);
        var node = Assert.Single(Plan(app).Nodes);
        Assert.Equal(selected.Id, supply ? ((SupplyNode)node).ItemId : ((TargetNode)node).ItemId);
    }

    [AvaloniaFact]
    public void BoundaryItemSingleClickSelectsWithoutConfirming() {
        using var app = OpenEditor();
        var dialog = OpenBoundaryDialog(app, true);
        var items = app.Find<ListBox>("ItemInput", dialog);
        var tile = Assert.IsType<ListBoxItem>(items.ContainerFromIndex(1));

        app.Click(tile.GetVisualDescendants().OfType<RecipeItemIcon>().Single());

        Assert.Same(tile.DataContext, dialog.Model.SelectedItem);
        Assert.Same(dialog, Assert.Single(app.Window.OwnedWindows));
        Assert.Empty(Plan(app).Nodes);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoundaryItemDoubleClickUsesPrimaryButtonValidation(bool supply) {
        using var app = OpenEditor();
        var dialog = OpenBoundaryDialog(app, supply);
        dialog.Model.RateText = "-1";
        var items = app.Find<ListBox>("ItemInput", dialog);
        var tile = Assert.IsType<ListBoxItem>(items.ContainerFromIndex(0));

        app.DoubleClick(tile.GetVisualDescendants().OfType<RecipeItemIcon>().Single());

        Assert.Same(dialog, Assert.Single(app.Window.OwnedWindows));
        Assert.Equal("Enter a non-negative rate.", dialog.Model.Error);
        Assert.Empty(Plan(app).Nodes);
    }

    [AvaloniaFact]
    public void BoundaryGridEmptySpaceDoubleClickDoesNotConfirm() {
        using var app = OpenEditor();
        var dialog = OpenBoundaryDialog(app, true);
        app.Find<ListBox>("ItemInput", dialog).SelectedIndex = 0;

        app.DoubleClick(app.Find<ListBox>("ItemInput", dialog));

        Assert.Same(dialog, Assert.Single(app.Window.OwnedWindows));
        Assert.Empty(Plan(app).Nodes);
    }

    private static BoundaryEditorDialog OpenBoundaryDialog(AppHarness app, bool supply) {
        app.DoubleClick(CanvasPoint(app, new Point(500, 400)));
        app.Type(supply ? "External supply" : "Production goal");
        ChooseBoundary(app);
        return Assert.IsType<BoundaryEditorDialog>(app.Dialog);
    }

    [AvaloniaTheory]
    [InlineData(true, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void BoundaryProductCanChangeAfterCreationAndSurvivesReopening(bool supply, bool connected, bool unlimited) {
        using var app = OpenEditor();
        BoundaryEditorDialog add;
        if (connected) {
            AddNodeAt(app, new Point(550, 250), "Press");
            var source = NodeViews(app).Single().GetVisualDescendants().OfType<NodePortView>()
                .Single(port => port.IsInput == supply);
            app.Drag(CenterOf(app, source), CanvasPoint(app, new Point(supply ? 250 : 1000, 250)));
            ChooseBoundary(app);
            add = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
            Assert.False(add.Model.CanChooseItem);
        } else {
            add = OpenBoundaryDialog(app, supply);
            app.Find<ListBox>("ItemInput", add).SelectedIndex = 0;
        }
        if (!unlimited) SetRate(app, add, 117.25);
        app.Click(app.FindByText<AppButton>("Select", add));
        var node = Plan(app).Nodes.Single(candidate => supply ? candidate is SupplyNode : candidate is TargetNode);
        var id = node.Id;
        var position = node.Position;
        var port = supply ? node.OutputPorts.Cast<FactoryPlanner.Abstractions.IPort>().Single() : node.InputPorts.Single();
        var editor = app.Window.GetVisualDescendants().OfType<PlanEditor>().Single();
        editor.FitToContent();
        AppHarness.Settle();
        app.Click(NodeViews(app).Single(view => ReferenceEquals(view.Node, node)).BoundaryItemButton);
        var edit = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        if (connected) {
            Assert.False(edit.Model.CanChooseItem);
            app.Click(app.FindByText<AppButton>("Cancel", edit));
            Assert.Single(Plan(app).Connections);
            Assert.Equal(2, Plan(app).Nodes.Count);
            return;
        }
        Assert.True(edit.Model.CanChooseItem);
        var replacement = edit.Model.Items.First(item => item.Id != edit.Model.SelectedItem!.Id);
        app.Find<TextBox>("SearchInput", edit).Text = replacement.Name;
        AppHarness.Settle();
        var items = app.Find<ListBox>("ItemInput", edit);
        var tile = Assert.IsType<ListBoxItem>(items.ContainerFromIndex(items.Items.IndexOf(replacement)));

        app.DoubleClick(tile.GetVisualDescendants().OfType<RecipeItemIcon>().Single());

        Assert.Empty(app.Window.OwnedWindows);
        Assert.Empty(Plan(app).Connections);
        Assert.Single(Plan(app).Nodes);
        Assert.Contains(node, Plan(app).Nodes);
        Assert.Equal(position, node.Position);
        Assert.Same(port, supply ? node.OutputPorts.Single() : node.InputPorts.Cast<FactoryPlanner.Abstractions.IPort>().Single());
        Assert.Equal(replacement.Id, Assert.IsAssignableFrom<FactoryPlanner.Models.Ports.NodePort>(port).ItemId);
        Assert.Equal(replacement.Name, node.Label);
        Assert.Equal(replacement.Icon, node.IconId);
        AssertBoundaryRate(node, supply, unlimited);

        app.Press(Key.S, RawInputModifiers.Control);
        app.InvokeMenuItem("CloseFactoryMenuItem");
        app.Click(app.FindByText<AppButton>("Continue"));
        var reopened = Plan(app).Nodes.Single(candidate => candidate.Id == id);
        Assert.Equal(replacement.Id, supply ? ((SupplyNode)reopened).ItemId : ((TargetNode)reopened).ItemId);
        Assert.Equal(position, reopened.Position);
        Assert.Empty(Plan(app).Connections);
        AssertBoundaryRate(reopened, supply, unlimited);
    }

    private static void AssertBoundaryRate(Node node, bool supply, bool unlimited) {
        if (supply) Assert.Equal(unlimited ? null : 117.25 / 60, ((SupplyNode)node).MaximumRate);
        else Assert.Equal(117.25 / 60, ((TargetNode)node).Rate);
    }

    [AvaloniaTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void BoundaryEditsPreserveConnectionsUnlessAProductChangeIsConfirmed(bool supply, bool cancel) {
        using var app = OpenEditor();
        AddNodeAt(app, new Point(550, 250), "Press");
        var source = NodeViews(app).Single().GetVisualDescendants().OfType<NodePortView>()
            .Single(port => port.IsInput == supply);
        app.Drag(CenterOf(app, source), CanvasPoint(app, new Point(supply ? 250 : 1000, 250)));
        ChooseBoundary(app);
        var add = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        SetRate(app, add, 60);
        app.Click(app.FindByText<AppButton>("Select", add));
        var connection = Assert.Single(Plan(app).Connections);
        var node = Plan(app).Nodes.Single(candidate => supply ? candidate is SupplyNode : candidate is TargetNode);
        var originalItem = supply ? ((SupplyNode)node).ItemId : ((TargetNode)node).ItemId;
        var editor = app.Window.GetVisualDescendants().OfType<PlanEditor>().Single();
        editor.FitToContent();
        AppHarness.Settle();
        app.Click(NodeViews(app).Single(view => ReferenceEquals(view.Node, node)).BoundaryItemButton);
        var edit = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        if (cancel) app.Find<ListBox>("ItemInput", edit).SelectedItem = edit.Model.Items.First(item => item.Id != originalItem);
        SetRate(app, edit, 120);

        app.Click(app.FindByText<AppButton>(cancel ? "Cancel" : "Select", edit));

        Assert.Same(connection, Assert.Single(Plan(app).Connections));
        Assert.Equal(originalItem, supply ? ((SupplyNode)node).ItemId : ((TargetNode)node).ItemId);
        if (supply) Assert.Equal(cancel ? 1d : 2d, ((SupplyNode)node).MaximumRate);
        else Assert.Equal(cancel ? 1d : 2d, ((TargetNode)node).Rate);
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
        app.Type(supply ? "External supply" : "Production goal");
        Assert.Single(list.Items);
        Assert.Empty(PickerModel(app).Matches);
        app.Press(Key.Enter);

        var dialog = Assert.IsType<BoundaryEditorDialog>(app.Dialog);
        Assert.True(app.Find<ListBox>("ItemInput", dialog).IsEnabled);
        app.Find<ListBox>("ItemInput", dialog).SelectedIndex = 0;
        SetRate(app, dialog, 60);
        app.Click(app.FindByText<AppButton>("Select", dialog));

        var node = Assert.Single(Plan(app).Nodes);
        Assert.Equal(supply, node is SupplyNode);
        Assert.Equal(!supply, node is TargetNode);
        Assert.Empty(Plan(app).Connections);
        var size = NodeLayout.GetSize(node);
        Assert.InRange(Math.Abs(node.Position.X + size.Width / 2 - 500), 0, GridSpacing / 2);
        Assert.InRange(Math.Abs(node.Position.Y + size.Height / 2 - 400), 0, GridSpacing / 2);
    }
}
