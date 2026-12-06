using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Views;
using System.Linq;

namespace FactoryPlanner.UI.Tests.VisualTests;

/// <summary>Undo and redo through the mounted editor's keyboard shortcuts.</summary>
public sealed class EditorUndoStateTests {
    [AvaloniaFact]
    public async Task MachineCountValidationPreservesUndoAndRedo() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        await CalculationVisualTestSupport.WaitForCalculation(fixture.View);
        var view = fixture.Editor.GetVisualDescendants().OfType<NodeView>()
            .Single(candidate => candidate.Node.Label == "Smelt iron");
        var node = (RecipeNode)view.Node;
        var original = node.MachineCount;
        view.SetCalculation(PlanningMode.CapacityDriven, null, []);
        fixture.Flush();
        var count = view.BeginCountEdit();
        count.Text = "invalid";
        view.MachineSlot.Focus();
        fixture.Flush();
        Assert.Equal(original, node.MachineCount);
        Assert.False(fixture.Editor.CanUndo);

        count.Focus();
        count.Text = original.ToString(System.Globalization.CultureInfo.InvariantCulture);
        view.MachineSlot.Focus();
        fixture.Flush();
        Assert.False(fixture.Editor.CanUndo);

        count = view.BeginCountEdit();
        count.Text = "2.1234567890123456789";
        view.MachineSlot.Focus();
        fixture.Flush();
        Assert.Equal(2.1234567890123456789m, node.MachineCount);
        Assert.True(fixture.Editor.CanUndo);

        Press(fixture, Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
        Assert.Equal(original, node.MachineCount);
        Assert.Equal($"Manually set: {original.ToString(System.Globalization.CultureInfo.InvariantCulture)}",
            ToolTip.GetTip(view.Find<Border>("CountLabel")!));
        Assert.False(fixture.Editor.CanUndo);

        Press(fixture, Key.Y, RawInputModifiers.Control, PhysicalKey.Y);
        Assert.Equal(2.1234567890123456789m, node.MachineCount);
        Assert.Equal("~2.2", view.Find<TextBlock>("CountLabelText")!.Text);
        Assert.Equal("Manually set: 2.1234567890123456789", ToolTip.GetTip(view.Find<Border>("CountLabel")!));
    }

    [AvaloniaFact]
    public void RotateUndoesAndRedoes() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var plan = fixture.Session.SelectedPlan!.Plan;
        var node = plan.Nodes[1];
        var before = node.Orientation;

        Select(fixture, node);
        fixture.Window.KeyPress(Key.R, RawInputModifiers.None, PhysicalKey.R, null);
        fixture.Flush();
        var rotated = node.Orientation;
        Assert.NotEqual(before, rotated);

        Press(fixture, Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
        Assert.Equal(before, node.Orientation);

        Press(fixture, Key.Y, RawInputModifiers.Control, PhysicalKey.Y);
        Assert.Equal(rotated, node.Orientation);
    }

    [AvaloniaFact]
    public void FlipUndoesAndRedoesInOneStep() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var node = fixture.Session.SelectedPlan!.Plan.Nodes[1];
        var before = node.Orientation;
        var flipped = before switch {
            NodeOrientation.Horizontal => NodeOrientation.Left,
            NodeOrientation.Vertical => NodeOrientation.Up,
            NodeOrientation.Left => NodeOrientation.Horizontal,
            _ => NodeOrientation.Vertical
        };

        Select(fixture, node);
        fixture.Window.KeyPress(Key.R, RawInputModifiers.Shift, PhysicalKey.R, null);
        fixture.Flush();
        Assert.Equal(flipped, node.Orientation);

        Press(fixture, Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
        Assert.Equal(before, node.Orientation);
        Assert.False(fixture.Editor.CanUndo);

        Press(fixture, Key.Y, RawInputModifiers.Control, PhysicalKey.Y);
        Assert.Equal(flipped, node.Orientation);
    }

    [AvaloniaFact]
    public void MirrorUndoesAndRedoes() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var node = fixture.Session.SelectedPlan!.Plan.Nodes[1];
        Assert.False(node.Mirrored);

        Select(fixture, node);
        fixture.Window.KeyPress(Key.M, RawInputModifiers.None, PhysicalKey.M, null);
        fixture.Flush();
        Assert.True(node.Mirrored);

        Press(fixture, Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
        Assert.False(node.Mirrored);
        Assert.False(fixture.Editor.CanUndo);

        Press(fixture, Key.Y, RawInputModifiers.Control, PhysicalKey.Y);
        Assert.True(node.Mirrored);
    }

    [AvaloniaFact]
    public void DeleteUndoRestoresNodeAndConnections() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var plan = fixture.Session.SelectedPlan!.Plan;
        var node = plan.Nodes[1];
        var nodeCount = plan.Nodes.Count;
        var connectionCount = plan.Connections.Count;

        Select(fixture, node);
        fixture.Window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
        fixture.Flush();
        Assert.Equal(nodeCount - 1, plan.Nodes.Count);
        Assert.True(plan.Connections.Count < connectionCount);

        Press(fixture, Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
        Assert.Equal(nodeCount, plan.Nodes.Count);
        Assert.Equal(connectionCount, plan.Connections.Count);
        Assert.Contains(node, plan.Nodes);
        Assert.Contains(fixture.Editor.GetVisualDescendants().OfType<NodeView>(), view => view.Node == node);

        Press(fixture, Key.Y, RawInputModifiers.Control, PhysicalKey.Y);
        Assert.Equal(nodeCount - 1, plan.Nodes.Count);
    }

    [AvaloniaFact]
    public void MoveDragUndoesToOrigin() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var node = fixture.Session.SelectedPlan!.Plan.Nodes[1];
        var origin = node.Position;
        var view = fixture.Editor.GetVisualDescendants().OfType<NodeView>().Single(v => v.Node == node);

        var start = fixture.Center(view);
        fixture.Drag(start, start + new Avalonia.Vector(80, 60));
        Assert.NotEqual(origin, node.Position);

        Press(fixture, Key.Z, RawInputModifiers.Control, PhysicalKey.Z);
        Assert.Equal(origin, node.Position);
        Assert.True(fixture.Editor.CanRedo);
    }

    [AvaloniaFact]
    public void UndoWithoutHistoryDoesNothing() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var plan = fixture.Session.SelectedPlan!.Plan;
        var positions = plan.Nodes.Select(node => node.Position).ToList();

        Press(fixture, Key.Z, RawInputModifiers.Control, PhysicalKey.Z);

        Assert.False(fixture.Editor.CanUndo);
        Assert.Equal(positions, plan.Nodes.Select(node => node.Position));
    }

    private static void Select(PlanEditorStateFixture fixture, Node node) {
        var view = fixture.Editor.GetVisualDescendants().OfType<NodeView>().Single(v => v.Node == node);
        fixture.Click(fixture.Center(view));
        fixture.Editor.Focus();
        fixture.Flush();
    }

    private static void Press(PlanEditorStateFixture fixture, Key key, RawInputModifiers modifiers, PhysicalKey physical) {
        fixture.Editor.Focus();
        fixture.Window.KeyPress(key, modifiers, physical, null);
        fixture.Flush();
    }
}
