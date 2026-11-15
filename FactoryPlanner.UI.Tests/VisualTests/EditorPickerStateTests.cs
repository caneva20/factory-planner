using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;
using System.Linq;

namespace FactoryPlanner.UI.Tests.VisualTests;

/// <summary>
/// Recipe-picker state on the mounted editor, converted from the former
/// Picker_* snapshot tests.
/// </summary>
public sealed class EditorPickerStateTests {
    private const string MinerLabel = "Mine iron";
    private const string SmelterLabel = "Smelt iron";

    [AvaloniaFact]
    public void DoubleTapOnEmptyCanvasOpensPickerWithBoundaryEntries() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var anchor = new Point(fixture.Editor.Bounds.Width - 20, fixture.Editor.Bounds.Height - 80);
        var click = fixture.Editor.TranslatePoint(anchor, fixture.Window)!.Value;
        fixture.Click(click);
        fixture.Click(click);

        var picker = OpenedPicker(fixture);
        Assert.Equal("Add node", picker.Model.Title);
        Assert.Equal(fixture.Session!.Recipes.Choices.Select(choice => choice.RecipeId).Distinct().Count(),
            picker.Model.Matches.Count);
        Assert.Equal(["External supply", "Production goal"],
            picker.Model.BoundaryMatches.Select(boundary => boundary.Name));
        Assert.Equal("Add recipe", picker.Model.SelectLabel);
        Assert.Equal(560, picker.Width);
        Assert.True(picker.Height >= Math.Min(580, fixture.Editor.Bounds.Height - 16));
        // The pointer sits near the editor's right edge, so the picker flips over to its left.
        Assert.True(Canvas.GetLeft(picker) + picker.Width < anchor.X);
        Assert.InRange(Canvas.GetLeft(picker), 8, fixture.Editor.Bounds.Width - 8 - picker.Width);
        Assert.InRange(Canvas.GetTop(picker), 8, fixture.Editor.Bounds.Height - 8 - picker.Height);
    }

    [AvaloniaFact]
    public void SelectingARecipeFillsTheRecipeCard() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var anchor = new Point(fixture.Editor.Bounds.Width - 20, fixture.Editor.Bounds.Height - 80);
        var click = fixture.Editor.TranslatePoint(anchor, fixture.Window)!.Value;
        fixture.Click(click);
        fixture.Click(click);

        var picker = OpenedPicker(fixture);
        var card = picker.GetVisualDescendants().OfType<Grid>().Single(grid => grid.Name == "RecipeCard");
        Assert.True(card.IsVisible);
        Assert.NotNull(picker.Model.Preview);
        Assert.Equal(picker.Model.Matches[0], picker.Model.SelectedOption);
        Assert.Equal(picker.Model.SelectedOption!.Choices[0], picker.Model.SelectedChoice);
        Assert.EndsWith("s per craft", picker.Model.PreviewSummary);
        Assert.True(Canvas.GetLeft(picker) + picker.Width < anchor.X);
        Assert.InRange(Canvas.GetLeft(picker), 8, fixture.Editor.Bounds.Width - 8 - picker.Width);
        Assert.InRange(Canvas.GetTop(picker), 8, fixture.Editor.Bounds.Height - 8 - picker.Height);
    }

    [AvaloniaFact]
    public void MachineFilterNarrowsTheRecipes() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var anchor = new Point(fixture.Editor.Bounds.Width - 20, fixture.Editor.Bounds.Height - 80);
        var click = fixture.Editor.TranslatePoint(anchor, fixture.Window)!.Value;
        fixture.Click(click);
        fixture.Click(click);

        var picker = OpenedPicker(fixture);
        var all = picker.Model.Matches.Count;
        Assert.Equal("All machines", picker.Model.SelectedMachine.Label);
        picker.Model.SelectedMachine = picker.Model.MachineFilters[1];
        fixture.Flush();

        Assert.InRange(picker.Model.Matches.Count, 1, all - 1);
        Assert.All(picker.Model.Matches, option =>
            Assert.Contains(option.Choices, choice => choice.MachineId == picker.Model.SelectedMachine.MachineId));
        Assert.Equal(picker.Model.SelectedMachine.MachineId, picker.Model.SelectedChoice!.MachineId);
        Assert.NotNull(picker.Model.SelectedChoice);
    }

    [AvaloniaFact]
    public void SearchWithoutMatchesEmptiesTheListAndDeselects() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var anchor = fixture.Editor.TranslatePoint(
            new Point(fixture.Editor.Bounds.Width - 20, fixture.Editor.Bounds.Height - 80), fixture.Window)!.Value;
        fixture.Click(anchor);
        fixture.Click(anchor);

        var picker = OpenedPicker(fixture);
        picker.Model!.Search = "no such recipe";
        fixture.Flush();

        Assert.True(picker.Model.IsEmpty);
        Assert.Empty(picker.Model.Matches);
        Assert.Null(picker.Model.SelectedChoice);
        Assert.Null(picker.Model.SelectedBoundary);
        var empty = picker.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Text == "No recipes match");
        Assert.True(empty.IsVisible);
    }

    [AvaloniaFact]
    public void ClickingOnlyTheMachineIconOpensTheRecipePickerForThatNode() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Light);
        var view = fixture.View.GetVisualDescendants().OfType<NodeView>()
            .Single(view => view.Node.Label == MinerLabel);
        fixture.Click(fixture.Center(view.FindControl<TextBlock>("RecipeName")!));
        Assert.Empty(fixture.View.GetVisualDescendants().OfType<RecipePicker>());
        Assert.True(view.IsSelected);
        fixture.Click(fixture.Center(view.MachineSlot));

        var picker = OpenedPicker(fixture);
        Assert.Equal("Change recipe", picker.Model.Title);
        Assert.Equal($"Current: {MinerLabel}", picker.Model.Context);
        Assert.Equal(fixture.Session!.Recipes.Choices.Select(choice => choice.RecipeId).Distinct().Count(),
            picker.Model.Matches.Count);
        Assert.Equal("Mine iron", picker.Model.SelectedChoice!.RecipeName);
        Assert.Equal(560, picker.Width);
    }

    [AvaloniaFact]
    public void DraggingFromTheMachineBayMovesTheNodeWithoutOpeningThePicker() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var view = fixture.View.GetVisualDescendants().OfType<NodeView>()
            .Single(view => view.Node.Label == MinerLabel);
        var position = view.Node.Position;
        var start = fixture.Center(view.MachineSlot);
        fixture.Drag(start, start + new Vector(60, 40));

        Assert.NotEqual(position, view.Node.Position);
        Assert.True(view.IsSelected);
        Assert.Empty(fixture.View.GetVisualDescendants().OfType<RecipePicker>());
    }

    [AvaloniaFact]
    public void DraggingFromAnOutputPortScopesChoicesToTheDraggedItem() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var port = fixture.View.GetVisualDescendants().OfType<NodeView>()
            .Single(view => view.Node.Label == MinerLabel)
            .GetVisualDescendants().OfType<NodePortView>()
            .Single(view => !view.IsInput);
        fixture.Drag(fixture.Center(port),
            fixture.Editor.TranslatePoint(new Point(250, 350), fixture.Window)!.Value);

        var picker = OpenedPicker(fixture);
        Assert.Equal("Add node", picker.Model.Title);
        Assert.Equal("Uses Iron ore", picker.Model.Context);
        var choice = Assert.Single(picker.Model.Matches);
        Assert.Equal("Smelt iron", choice.RecipeName);
        var boundary = Assert.Single(picker.Model.BoundaryMatches);
        Assert.Equal("Production goal", boundary.Name);
    }

    [AvaloniaFact]
    public void DraggingFromAnInputPortOffersExternalSupply() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Light);
        var port = fixture.View.GetVisualDescendants().OfType<NodeView>()
            .Single(view => view.Node.Label == SmelterLabel)
            .GetVisualDescendants().OfType<NodePortView>()
            .Single(view => view.IsInput);
        fixture.Drag(fixture.Center(port),
            fixture.Editor.TranslatePoint(new Point(250, 350), fixture.Window)!.Value);

        var picker = OpenedPicker(fixture);
        Assert.Equal("Produces Iron ore", picker.Model.Context);
        Assert.Equal("Mine iron", Assert.Single(picker.Model.Matches).RecipeName);
        Assert.Equal("External supply", Assert.Single(picker.Model.BoundaryMatches).Name);
    }

    [AvaloniaFact]
    public void AConstrainedViewportFlipsAndClampsThePickerInsideTheCanvas() {
        using var fixture = PlanEditorStateFixture.Open(720, 480, ThemeVariant.Dark);
        var anchor = new Point(fixture.Editor.Bounds.Width - 20, fixture.Editor.Bounds.Height - 80);
        var click = fixture.Editor.TranslatePoint(anchor, fixture.Window)!.Value;
        fixture.Click(click);
        fixture.Click(click);

        var picker = OpenedPicker(fixture);

        // The picker shrinks to the editor when the canvas is narrow.
        Assert.Equal(Math.Min(560, Math.Max(0, fixture.Editor.Bounds.Width - 16)), picker.Width);
        Assert.Equal(Math.Min(580, fixture.Editor.Bounds.Height - 16), picker.Height);
        Assert.True(Canvas.GetLeft(picker) < anchor.X);
        Assert.True(Canvas.GetTop(picker) < anchor.Y);
        Assert.InRange(Canvas.GetLeft(picker), 8, fixture.Editor.Bounds.Width - 8 - picker.Width);
        Assert.InRange(Canvas.GetTop(picker), 8, fixture.Editor.Bounds.Height - 8 - picker.Height);
    }

    private static RecipePicker OpenedPicker(PlanEditorStateFixture fixture) =>
        Assert.Single(fixture.View.GetVisualDescendants().OfType<RecipePicker>());
}
