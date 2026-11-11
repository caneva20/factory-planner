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
        await CalculationVisualTestSupport.WaitForStatus(fixture.View, "Incomplete plan");
        var view = RecipeView(fixture);
        view.SetCalculation(PlanningMode.CapacityDriven, null, []);
        var node = (RecipeNode)view.Node;
        var original = node.MachineCount;
        var changes = 0;
        view.OnMachineCountChanged = () => changes++;
        var count = view.FindControl<TextBox>("CountBox")!;
        fixture.Flush();
        count.Focus();
        count.Text = "not a count";
        view.MachineSlot.Focus();
        fixture.Flush();

        Assert.Equal("not a count", count.Text);
        Assert.Contains("invalid", count.Classes);
        Assert.True(view.FindControl<Border>("CountError")!.IsVisible);
        Assert.True(view.FindControl<Border>("ManualCountIndicator")!.IsVisible);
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
        Assert.DoesNotContain("invalid", count.Classes);
        Assert.False(view.FindControl<Border>("CountError")!.IsVisible);
        Assert.True(view.FindControl<Border>("ManualCountIndicator")!.IsVisible);
        Assert.Equal(original.ToString(System.Globalization.CultureInfo.InvariantCulture), count.Text);
    }

    [AvaloniaFact]
    public async Task EnterAndBlurCommitOnceWithoutRoundingAuthoredPrecision() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Light);
        await CalculationVisualTestSupport.WaitForStatus(fixture.View, "Incomplete plan");
        var view = RecipeView(fixture);
        view.SetCalculation(PlanningMode.CapacityDriven, null, []);
        var node = (RecipeNode)view.Node;
        var changes = 0;
        view.OnMachineCountChanged = () => changes++;
        var count = view.FindControl<TextBox>("CountBox")!;
        fixture.Flush();
        count.Focus();
        count.Text = "2.1234567890123456789";
        fixture.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null);
        fixture.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null);
        view.MachineSlot.Focus();
        view.Rebuild();
        count.Focus();
        view.MachineSlot.Focus();

        Assert.Equal(2.1234567890123456789m, node.MachineCount);
        Assert.Equal("2.1234567890123456789", count.Text);
        Assert.Equal(1, changes);
        count.Focus();
        count.Text = "3.5";
        view.MachineSlot.Focus();
        Assert.Equal(3.5m, node.MachineCount);
        Assert.Equal(2, changes);
    }

    [AvaloniaFact]
    public async Task SwitchingToComputedCountDoesNotCommitFocusedDraft() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForStatus(fixture.View, "Incomplete plan");
        var view = RecipeView(fixture);
        view.SetCalculation(PlanningMode.CapacityDriven, null, []);
        var node = (RecipeNode)view.Node;
        var original = node.MachineCount;
        var changes = 0;
        view.OnMachineCountChanged = () => changes++;
        fixture.Flush();
        var count = view.FindControl<TextBox>("CountBox")!;
        count.Focus();
        count.Text = "17.25";
        view.SetCalculation(PlanningMode.TargetDriven, 4.5m, []);
        view.MachineSlot.Focus();
        fixture.Flush();

        Assert.Equal(original, node.MachineCount);
        Assert.Equal(0, changes);
        Assert.False(count.IsVisible);
        Assert.False(view.FindControl<Grid>("AuthoredCountField")!.IsVisible);
        Assert.False(view.FindControl<Border>("ManualCountIndicator")!.IsVisible);
        var computed = view.FindControl<TextBlock>("ComputedCountText")!;
        Assert.True(computed.IsVisible);
        Assert.True(computed.Focusable);
        Assert.Equal("4.5", computed.Text);
    }

    private static NodeView RecipeView(PlanEditorStateFixture fixture) => fixture.View
        .GetVisualDescendants().OfType<NodeView>().Single(view => view.Node.Label == "Smelt iron");

    [AvaloniaFact]
    public async Task ReassigningTheViewClearsCountDraftAndComputedState() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForStatus(fixture.View, "Incomplete plan");
        var view = RecipeView(fixture);
        view.SetCalculation(PlanningMode.CapacityDriven, null, []);
        fixture.Flush();
        var count = view.FindControl<TextBox>("CountBox")!;
        count.Focus();
        count.Text = "invalid";
        view.MachineSlot.Focus();
        Assert.Contains("invalid", count.Classes);
        view.SetCalculation(PlanningMode.TargetDriven, 4.5m, []);

        view.Node = new RecipeNode("other-machine", "other-recipe", default) { MachineCount = 7.25m };
        fixture.Flush();

        Assert.True(count.IsVisible);
        Assert.True(view.FindControl<Border>("ManualCountIndicator")!.IsVisible);
        Assert.Equal("7.25", count.Text);
        Assert.DoesNotContain("invalid", count.Classes);
        Assert.False(view.FindControl<Border>("CountError")!.IsVisible);
        var computed = view.FindControl<TextBlock>("ComputedCountText")!;
        Assert.False(computed.IsVisible);
        view.SetCalculation(PlanningMode.TargetDriven, null, []);
        Assert.Equal("…", computed.Text);
    }

    [AvaloniaFact]
    public async Task DefaultAuthoredCountIsMarkedWithoutChangingLayoutInEveryOrientation() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForStatus(fixture.View, "Incomplete plan");
        var view = RecipeView(fixture);
        var node = (RecipeNode)view.Node;
        node.MachineCount = 1;
        view.SetCalculation(PlanningMode.CapacityDriven, null, []);
        var count = view.FindControl<TextBox>("CountBox")!;
        var indicator = view.FindControl<Border>("ManualCountIndicator")!;

        foreach (var orientation in Enum.GetValues<NodeOrientation>()) {
            node.Orientation = orientation;
            view.Rebuild();
            fixture.Flush();
            Assert.Equal("1", count.Text);
            Assert.True(indicator.IsVisible);
            Assert.False(indicator.IsHitTestVisible);
            Assert.Equal("Manually set", ToolTip.GetTip(count));
            var countBounds = count.Bounds;
            var bodyBounds = view.TileHost.Bounds;
            indicator.IsVisible = false;
            fixture.Flush();
            Assert.Equal(countBounds, count.Bounds);
            Assert.Equal(bodyBounds, view.TileHost.Bounds);
            view.Rebuild();
            Assert.True(indicator.IsVisible);
        }
    }

    [AvaloniaFact]
    public async Task CountTemplateUsesGraphiteRestHoverFocusAndInvalidStatesInBothThemes() {
        foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light }) {
            using var fixture = PlanEditorStateFixture.Open(1100, 720, theme);
            await CalculationVisualTestSupport.WaitForStatus(fixture.View, "Incomplete plan");
            var view = RecipeView(fixture);
            view.SetCalculation(PlanningMode.CapacityDriven, null, []);
            fixture.Flush();
            var count = view.FindControl<TextBox>("CountBox")!;
            var border = count.GetVisualDescendants().OfType<Border>()
                .Single(item => item.Name == "PART_BorderElement");
            view.MachineSlot.Focus();
            fixture.Window.MouseMove(new Avalonia.Point(1, 1));
            fixture.Flush();
            Assert.Equal(Colors.Transparent, ((ISolidColorBrush)border.BorderBrush!).Color);
            Assert.Equal(28, count.Height);
            Assert.Equal(18, count.FontSize);

            fixture.Window.MouseMove(fixture.Center(count));
            fixture.Flush();
            Assert.True(count.IsPointerOver);
            AssertBrushResource(count, "NodeSeparatorBrush", border.BorderBrush);

            count.Focus();
            fixture.Flush();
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
            AssertBrushResource(count, "NodeBorderBrush", border.BorderBrush);
        }
    }

    private static void AssertBrushResource(Control control, string key, IBrush? actual) {
        Assert.True(control.TryFindResource(key, control.ActualThemeVariant, out var expected));
        Assert.Equal(((ISolidColorBrush)expected!).Color, ((ISolidColorBrush)actual!).Color);
    }
}
