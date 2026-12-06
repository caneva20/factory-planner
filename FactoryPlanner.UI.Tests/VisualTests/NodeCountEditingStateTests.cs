using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.VisualTests;

public sealed class NodeCountEditingStateTests {
    [AvaloniaFact]
    public async Task InvalidDraftSurvivesBlurAndRebuildUntilEscape() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForCalculation(fixture.View);
        var view = RecipeView(fixture);
        view.SetCalculation(PlanningMode.CapacityDriven, null, []);
        var node = (RecipeNode)view.Node;
        var original = node.MachineCount;
        var changes = 0;
        view.OnMachineCountChanged = _ => changes++;
        var count = view.BeginCountEdit();
        fixture.Flush();
        count.Text = "not a count";
        view.MachineSlot.Focus();
        fixture.Flush();

        Assert.Equal("not a count", count.Text);
        Assert.Contains("invalid", count.Classes);
        Assert.True(view.Find<Border>("CountError")!.IsVisible);
        Assert.True(view.Find<Border>("ManualCountIndicator")!.IsVisible);
        Assert.Contains("Manually set", AutomationProperties.GetHelpText(count));
        view.Rebuild();
        fixture.Flush();
        Assert.Equal("not a count", count.Text);
        Assert.Contains("invalid", count.Classes);
        Assert.Equal(original, node.MachineCount);
        Assert.Equal(0, changes);

        count.Focus();
        fixture.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
        fixture.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Null(view.Find<TextBox>("CountBox"));
        Assert.False(view.Find<Border>("CountError")!.IsVisible);
        Assert.True(view.Find<Border>("ManualCountIndicator")!.IsVisible);
        Assert.Equal($"Manually set: {original.ToString(System.Globalization.CultureInfo.InvariantCulture)}",
            ToolTip.GetTip(view.Find<Border>("CountLabel")!));
    }

    [AvaloniaFact]
    public async Task ClickingTheLabelStartsEditingAndEscapeRestoresIt() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForCalculation(fixture.View);
        var view = RecipeView(fixture);
        view.SetCalculation(PlanningMode.CapacityDriven, null, []);
        fixture.Flush();
        var label = view.Find<Border>("CountLabel")!;

        Assert.Null(view.Find<TextBox>("CountBox"));
        fixture.Window.MouseDown(fixture.Center(label), MouseButton.Left);
        fixture.Window.MouseUp(fixture.Center(label), MouseButton.Left);
        fixture.Flush();

        var count = view.Find<TextBox>("CountBox")!;
        Assert.False(label.IsVisible);
        Assert.True(count.IsFocused);
        Assert.Equal(count.Text, count.SelectedText);

        fixture.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
        fixture.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
        fixture.Flush();

        Assert.Null(view.Find<TextBox>("CountBox"));
        Assert.True(label.IsVisible);
        Assert.True(label.IsFocused);
    }

    [AvaloniaFact]
    public async Task EnterAndBlurCommitOnceWithoutRoundingAuthoredPrecision() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Light);
        await CalculationVisualTestSupport.WaitForCalculation(fixture.View);
        var view = RecipeView(fixture);
        view.SetCalculation(PlanningMode.CapacityDriven, null, []);
        var node = (RecipeNode)view.Node;
        var changes = 0;
        view.OnMachineCountChanged = _ => changes++;
        fixture.Flush();
        var picker = view.FindControl<Border>("MachineChip")!;
        var pickerBounds = picker.Bounds;
        var count = view.BeginCountEdit();
        fixture.Flush();
        count.Text = "2.1234567890123456789";
        fixture.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null);
        fixture.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null);
        view.MachineSlot.Focus();
        view.Rebuild();

        Assert.Null(view.Find<TextBox>("CountBox"));
        Assert.Equal(2.1234567890123456789m, node.MachineCount);
        Assert.Equal("~2.2", view.Find<TextBlock>("CountLabelText")!.Text);
        Assert.Equal("Manually set: 2.1234567890123456789", ToolTip.GetTip(view.Find<Border>("CountLabel")!));
        fixture.Flush();
        Assert.Equal(pickerBounds, picker.Bounds);
        Assert.Equal(1, changes);
        count = view.BeginCountEdit();
        Assert.Equal("2.1234567890123456789", count.Text);
        fixture.Flush();
        Assert.Equal(pickerBounds, picker.Bounds);
        count.Text = "3.5";
        view.MachineSlot.Focus();
        Assert.Null(view.Find<TextBox>("CountBox"));
        Assert.Equal(3.5m, node.MachineCount);
        Assert.Equal(2, changes);

        view.SetCalculation(PlanningMode.TargetDriven, 1_000_000m, []);
        fixture.Flush();
        var computed = view.Find<TextBlock>("ComputedCountText")!;
        Assert.Equal("1000000", computed.Text);
        Assert.Equal("1000000", ToolTip.GetTip(computed));
        Assert.Equal(pickerBounds, picker.Bounds);
    }

    [AvaloniaFact]
    public async Task SwitchingToComputedCountDoesNotCommitFocusedDraft() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForCalculation(fixture.View);
        var view = RecipeView(fixture);
        view.SetCalculation(PlanningMode.CapacityDriven, null, []);
        var node = (RecipeNode)view.Node;
        var original = node.MachineCount;
        var changes = 0;
        view.OnMachineCountChanged = _ => changes++;
        fixture.Flush();
        var count = view.BeginCountEdit();
        count.Text = "17.25";
        view.SetCalculation(PlanningMode.TargetDriven, 4.5m, []);
        view.MachineSlot.Focus();
        fixture.Flush();

        Assert.Equal(original, node.MachineCount);
        Assert.Equal(0, changes);
        Assert.Null(view.Find<TextBox>("CountBox"));
        Assert.False(view.Find<Grid>("AuthoredCountField")!.IsVisible);
        Assert.False(view.Find<Border>("ManualCountIndicator")!.IsVisible);
        var computed = view.Find<TextBlock>("ComputedCountText")!;
        Assert.True(computed.IsVisible);
        Assert.True(computed.Focusable);
        Assert.Equal("4.5", computed.Text);
    }

    private static NodeView RecipeView(PlanEditorStateFixture fixture) => fixture.View
        .GetVisualDescendants().OfType<NodeView>().Single(view => view.Node.Label == "Smelt iron");

    [AvaloniaFact]
    public async Task ReassigningTheViewClearsCountDraftAndComputedState() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForCalculation(fixture.View);
        var view = RecipeView(fixture);
        view.SetCalculation(PlanningMode.CapacityDriven, null, []);
        fixture.Flush();
        var count = view.BeginCountEdit();
        count.Text = "invalid";
        view.MachineSlot.Focus();
        Assert.Contains("invalid", count.Classes);
        Assert.True(view.Find<Border>("CountError")!.IsVisible);

        view.Node = new RecipeNode("other-machine", "other-recipe", default) { MachineCount = 7.25m };
        fixture.Flush();

        Assert.Null(view.Find<TextBox>("CountBox"));
        Assert.Equal("~7.3", view.Find<TextBlock>("CountLabelText")!.Text);
        Assert.False(view.Find<Border>("CountError")!.IsVisible);
        view.SetCalculation(PlanningMode.TargetDriven, 4.5m, []);
        var computed = view.Find<TextBlock>("ComputedCountText")!;
        Assert.Equal("4.5", computed.Text);
        view.Node = new RecipeNode("another-machine", "another-recipe", default) { MachineCount = 2 };
        Assert.Equal("…", computed.Text);
    }

    [AvaloniaFact]
    public async Task DefaultAuthoredCountIsMarkedWithoutChangingLayoutInEveryOrientation() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForCalculation(fixture.View);
        var view = RecipeView(fixture);
        var node = (RecipeNode)view.Node;
        node.MachineCount = 1;
        view.SetCalculation(PlanningMode.CapacityDriven, null, []);
        var label = view.Find<Border>("CountLabel")!;
        var labelText = view.Find<TextBlock>("CountLabelText")!;
        var indicator = view.Find<Border>("ManualCountIndicator")!;

        foreach (var orientation in Enum.GetValues<NodeOrientation>()) {
            node.Orientation = orientation;
            view.Rebuild();
            fixture.Flush();
            Assert.Equal("1", labelText.Text);
            Assert.True(indicator.IsVisible);
            Assert.False(indicator.IsHitTestVisible);
            Assert.Equal("Manually set: 1", ToolTip.GetTip(label));
            var countBounds = label.Bounds;
            var bodyBounds = view.TileHost.Bounds;
            indicator.IsVisible = false;
            fixture.Flush();
            Assert.Equal(countBounds, label.Bounds);
            Assert.Equal(bodyBounds, view.TileHost.Bounds);
            view.Rebuild();
            Assert.True(indicator.IsVisible);
        }
    }

    [AvaloniaFact]
    public async Task CountTemplateUsesGraphiteRestHoverFocusAndInvalidStatesInBothThemes() {
        foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light }) {
            using var fixture = PlanEditorStateFixture.Open(1100, 720, theme);
            await CalculationVisualTestSupport.WaitForCalculation(fixture.View);
            var view = RecipeView(fixture);
            view.SetCalculation(PlanningMode.CapacityDriven, null, []);
            fixture.Flush();
            var label = view.Find<Border>("CountLabel")!;
            view.MachineSlot.Focus();
            fixture.Window.MouseMove(new Avalonia.Point(1, 1));
            fixture.Flush();
            Assert.Equal(Colors.Transparent, ((ISolidColorBrush)label.BorderBrush!).Color);
            Assert.Equal(28, label.Height);
            Assert.Equal(18, view.Find<TextBlock>("CountLabelText")!.FontSize);

            fixture.Window.MouseMove(fixture.Center(label));
            fixture.Flush();
            Assert.True(label.IsPointerOver);
            AssertBrushResource(label, "NodeSeparatorBrush", label.BorderBrush);

            var count = view.BeginCountEdit();
            fixture.Flush();
            var border = count.GetVisualDescendants().OfType<Border>()
                .Single(item => item.Name == "PART_BorderElement");
            Assert.Equal(28, count.Height);
            Assert.Equal(18, count.FontSize);
            AssertBrushResource(count, "NodeFieldBrush", border.Background);
            AssertBrushResource(count, "NodeBorderBrush", border.BorderBrush);
            Assert.NotNull(count.FocusAdorner);

            count.Text = "invalid";
            view.MachineSlot.Focus();
            fixture.Flush();
            AssertBrushResource(count, "NodeCountErrorBrush", border.BorderBrush);
            count.Focus();
            fixture.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
            fixture.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
            fixture.Flush();
            Assert.Null(view.Find<TextBox>("CountBox"));
        }
    }

    private static void AssertBrushResource(Control control, string key, IBrush? actual) {
        Assert.True(control.TryFindResource(key, control.ActualThemeVariant, out var expected));
        Assert.Equal(((ISolidColorBrush)expected!).Color, ((ISolidColorBrush)actual!).Color);
    }
}
