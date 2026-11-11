using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Views;
using System.Linq;

namespace FactoryPlanner.UI.Tests.VisualTests;

/// <summary>Undo and redo through the mounted editor's keyboard shortcuts.</summary>
public sealed class EditorUndoStateTests {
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

        Press(fixture, Key.Z, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.Z);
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
