using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Views;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Tests.VisualTests;

/// <summary>Machine setup summary, flyout, undo and Apply to all on the mounted editor.</summary>
public sealed class EditorMachineSetupStateTests {
    private static RecipeNode Node(PlanEditorStateFixture fixture, int index) =>
        (RecipeNode)fixture.Session.SelectedPlan!.Plan.Nodes[index];

    private static AppButton SetupButton(PlanEditorStateFixture fixture, Node node) =>
        fixture.Editor.GetVisualDescendants().OfType<NodeView>().Single(view => view.Node == node).GetVisualDescendants().OfType<AppButton>().Single(button => button.Name == "SetupButton");

    private static string Summary(PlanEditorStateFixture fixture, Node node) =>
        Avalonia.Automation.AutomationProperties.GetName(SetupButton(fixture, node));

    private static MachineSetupEditor OpenEditor(PlanEditorStateFixture fixture, Node node) {
        var button = SetupButton(fixture, node);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        fixture.Flush();
        return fixture.Editor.OpenMachineSetupEditor!;
    }

    private static void Close(PlanEditorStateFixture fixture, MachineSetupEditor editor) {
        fixture.Click(new Avalonia.Point(2, 2));
        Assert.Null(fixture.Editor.OpenMachineSetupEditor);
    }

    private static AppButton Named(MachineSetupEditor editor, string name) =>
        editor.GetLogicalDescendants().OfType<AppButton>().Single(button => Avalonia.Automation.AutomationProperties.GetName(button) == name);

    private static NumericUpDown Module(MachineSetupEditor editor, string name) =>
        editor.GetLogicalDescendants().OfType<NumericUpDown>().Single(input => Avalonia.Automation.AutomationProperties.GetName(input) == name);

    private static void Undo(PlanEditorStateFixture fixture) {
        fixture.Window.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, null);
        fixture.Flush();
    }

    [AvaloniaFact]
    public void SetupButtonSummarizesTheNodesSetup() {
        using var fixture = PlanEditorStateFixture.Open(1500, 720, ThemeVariant.Dark, machineSetup: true);

        Assert.Equal("Machine setup: 150% clock · 2× output", Summary(fixture, Node(fixture, 0)));
        Assert.Equal("Machine setup", Summary(fixture, Node(fixture, 1)));
        Assert.Equal("Machine setup: +40% speed", Summary(fixture, Node(fixture, 3)));
        Assert.All(fixture.Session.SelectedPlan!.Plan.Nodes, node => Assert.True(SetupButton(fixture, node).IsVisible));
    }

    [AvaloniaFact]
    public void EditingFollowsTheNodeAndUndoesAsOneStep() {
        using var fixture = PlanEditorStateFixture.Open(1500, 720, ThemeVariant.Dark, machineSetup: true);
        var node = Node(fixture, 1);
        var editor = OpenEditor(fixture, node);

        editor.GetLogicalDescendants().OfType<ValueSlider>().Single().Value = 200;
        fixture.Flush();
        Assert.Equal(2m, node.Clock);
        Assert.Equal("Machine setup: 200% clock", Summary(fixture, node));
        Assert.Contains(editor.GetLogicalDescendants().OfType<AppText>(), text => text.Text == "×2");

        Module(editor, "Somersloop").Value = 1;
        fixture.Flush();
        Assert.Equal(new Dictionary<string, int> { ["somersloop"] = 1 }, node.Modules);
        Assert.Equal("Machine setup: 200% clock · 2× output", Summary(fixture, node));
        Assert.False(fixture.Editor.CanUndo);

        Close(fixture, editor);
        Assert.True(fixture.Editor.CanUndo);

        Undo(fixture);
        Assert.Equal(1m, node.Clock);
        Assert.Empty(node.Modules);
        Assert.Equal("Machine setup", Summary(fixture, node));
        Assert.False(fixture.Editor.CanUndo);

        fixture.Window.KeyPress(Key.Y, RawInputModifiers.Control, PhysicalKey.Y, null);
        fixture.Flush();
        Assert.Equal(2m, node.Clock);
        Assert.Equal("Machine setup: 200% clock · 2× output", Summary(fixture, node));
    }

    [AvaloniaFact]
    public void ResetReturnsTheClockToOneHundredPercent() {
        using var fixture = PlanEditorStateFixture.Open(1500, 720, ThemeVariant.Dark, machineSetup: true);
        var node = Node(fixture, 0);
        var editor = OpenEditor(fixture, node);
        var reset = Named(editor, "Reset clock to 100%");
        Assert.True(reset.IsEnabled);

        reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        fixture.Flush();

        Assert.Equal(1m, node.Clock);
        Assert.False(reset.IsEnabled);
        Assert.Equal("Machine setup: 2× output", Summary(fixture, node));
    }

    [AvaloniaFact]
    public void ApplyToAllCopiesTheSetupToTheCategoryAsOneUndoStep() {
        using var fixture = PlanEditorStateFixture.Open(1500, 720, ThemeVariant.Dark, machineSetup: true);
        var (plain, foundry, assembler) = (Node(fixture, 1), Node(fixture, 2), Node(fixture, 3));
        var editor = OpenEditor(fixture, Node(fixture, 0));
        var apply = editor.GetLogicalDescendants().OfType<AppButton>().Single(button => button.Content as string == "Apply to all Smelter nodes");
        Assert.True(apply.IsVisible);

        apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        fixture.Flush();

        Assert.All(new[] { plain, foundry }, node => {
            Assert.Equal(1.5m, node.Clock);
            Assert.Equal(new Dictionary<string, int> { ["somersloop"] = 1 }, node.Modules);
        });
        Assert.Equal(1m, assembler.Clock);
        Assert.Equal("Machine setup: 150% clock · +50% output", Summary(fixture, foundry));

        Undo(fixture);
        Assert.All(new[] { plain, foundry }, node => {
            Assert.Equal(1m, node.Clock);
            Assert.Empty(node.Modules);
        });
        Assert.False(fixture.Editor.CanUndo);
    }

    [AvaloniaFact]
    public void AMachineWithoutAClockOffersOnlyModules() {
        using var fixture = PlanEditorStateFixture.Open(1500, 720, ThemeVariant.Dark, machineSetup: true);
        var editor = OpenEditor(fixture, Node(fixture, 3));

        Assert.Empty(editor.GetLogicalDescendants().OfType<ValueSlider>());
        Assert.Equal(["Somersloop", "Speed module"],
            editor.GetLogicalDescendants().OfType<NumericUpDown>().Select(input => Avalonia.Automation.AutomationProperties.GetName(input)));
        Assert.Contains(editor.GetLogicalDescendants().OfType<AppText>(), text => text.Text == "2 / 2");
        Assert.Contains(editor.GetLogicalDescendants().OfType<AppText>(), text => text.Text == "+20% speed");
    }
}
