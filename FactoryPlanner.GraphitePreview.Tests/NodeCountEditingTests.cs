using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.GraphitePreview;
using Xunit;

namespace FactoryPlanner.GraphitePreview.Tests;

public sealed class NodeCountEditingTests {
    [AvaloniaFact]
    public void ManualIndicatorTracksCommittedOverrideWithoutMovingEditor() {
        using var fixture = new CountFixture();
        fixture.Editor.Focus();
        fixture.Next.Focus();
        fixture.Flush();
        Assert.False(fixture.ManualIndicator.IsVisible);
        fixture.Editor.Focus();
        fixture.Editor.Text = "3.125";
        Assert.False(fixture.ManualIndicator.IsVisible);
        fixture.Press(Key.Enter);
        Assert.True(fixture.ManualIndicator.IsVisible);
        Assert.Equal("Manually set", ToolTip.GetTip(fixture.Editor));
        var markedBounds = fixture.Editor.Bounds;
        fixture.ManualIndicator.IsVisible = false;
        fixture.Flush();
        Assert.Equal(markedBounds, fixture.Editor.Bounds);
        fixture.ManualIndicator.IsVisible = true;
        fixture.Next.Focus();
        fixture.Capture("node-count-manually-set");
        fixture.Node.IsSelected = true;
        Assert.True(fixture.ManualIndicator.IsVisible);
        fixture.Node.Flow = NodeFlow.TopToBottom;
        fixture.Flush();
        Assert.True(fixture.ManualIndicator.IsVisible);
        fixture.Editor.Focus();
        fixture.Editor.Text = "0";
        fixture.Press(Key.Enter);
        Assert.True(fixture.ManualIndicator.IsVisible);
        fixture.Press(Key.Escape);
        Assert.True(fixture.ManualIndicator.IsVisible);
        fixture.Editor.Text = "2.6670";
        fixture.Press(Key.Enter);
        Assert.False(fixture.ManualIndicator.IsVisible);
        Assert.Null(ToolTip.GetTip(fixture.Editor));
        fixture.Editor.Text = "9";
        fixture.Press(Key.Enter);
        fixture.Node.Specimen = NodeSpecimen.Circuits;
        fixture.Flush();
        Assert.False(fixture.ManualIndicator.IsVisible);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void EnterAndBlurCommitFullPrecisionWithoutRebuilding(bool enter) {
        using var fixture = new CountFixture();
        var editor = fixture.Editor;
        var body = fixture.Node.GetVisualDescendants().OfType<Grid>().Single(c => c.Name == "NodeBody");
        var before = body.Bounds;
        editor.Focus();
        editor.Text = "2.1234567890123456789";
        if (enter) fixture.Press(Key.Enter);
        fixture.Next.Focus();
        fixture.Flush();
        Assert.Equal("2.1234567890123456789", fixture.Node.MachineCount);
        Assert.Equal(fixture.Node.MachineCount, editor.Text);
        Assert.Same(editor, fixture.Editor);
        Assert.True(fixture.Next.IsFocused);
        Assert.Equal(before, body.Bounds);
        Assert.False(fixture.Error.IsVisible);
        fixture.Node.IsSelected = true;
        Assert.Same(editor, fixture.Editor);
        fixture.Node.Flow = NodeFlow.TopToBottom;
        fixture.Flush();
        Assert.Equal("2.1234567890123456789", fixture.Editor.Text);
    }

    [AvaloniaTheory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1000000.001")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("wrong")]
    public void InvalidDraftSurvivesBlurAndFlowChangeThenEscapeRestoresCommit(string draft) {
        using var fixture = new CountFixture();
        fixture.Editor.Focus();
        fixture.Editor.Text = "4.25";
        fixture.Press(Key.Enter);
        fixture.Editor.Text = draft;
        fixture.Next.Focus();
        fixture.Flush();
        Assert.Equal("4.25", fixture.Node.MachineCount);
        Assert.Equal(draft, fixture.Editor.Text);
        Assert.Contains("invalid", fixture.Editor.Classes);
        Assert.True(fixture.Error.IsVisible);
        fixture.Node.Flow = NodeFlow.RightToLeft;
        fixture.Flush();
        Assert.Equal(draft, fixture.Editor.Text);
        Assert.True(fixture.Error.IsVisible);
        fixture.Editor.Focus();
        fixture.Press(Key.Escape);
        Assert.Equal("4.25", fixture.Editor.Text);
        Assert.DoesNotContain("invalid", fixture.Editor.Classes);
        Assert.False(fixture.Error.IsVisible);
    }

    [AvaloniaFact]
    public void KeyboardEntryRevertsAndNewSpecimenResetsCount() {
        using var fixture = new CountFixture();
        fixture.Editor.Focus();
        fixture.Editor.SelectAll();
        fixture.Window.KeyTextInput("1000000");
        fixture.Press(Key.Enter);
        Assert.Equal("1000000", fixture.Node.MachineCount);
        fixture.Editor.SelectAll();
        fixture.Window.KeyTextInput("10");
        fixture.Press(Key.Escape);
        Assert.Equal("1000000", fixture.Editor.Text);
        fixture.Node.Specimen = NodeSpecimen.Circuits;
        fixture.Flush();
        Assert.Equal("12.5", fixture.Node.MachineCount);
        Assert.Equal("12.5", fixture.Editor.Text);
        Assert.False(fixture.Error.IsVisible);
        fixture.Editor.Focus(NavigationMethod.Tab);
        fixture.Flush();
        fixture.Capture("node-count-focused");
        fixture.Editor.Text = "0";
        fixture.Press(Key.Enter);
        Assert.False(fixture.Node.ClipToBounds);
        Assert.True(fixture.Error.Bounds.Height > 0);
        fixture.Capture("node-count-invalid");
    }

    private sealed class CountFixture : IDisposable {
        public NodeComponent Node { get; } = new();
        public Button Next { get; } = new() { Content = "Next control" };
        public Window Window { get; }
        public TextBox Editor => Node.GetVisualDescendants().OfType<TextBox>().Single();
        public Border Error => Node.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "CountError");
        public Border ManualIndicator => Node.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "ManualCountIndicator");

        public CountFixture() {
            var layout = new DockPanel();
            DockPanel.SetDock(Next, Dock.Bottom);
            layout.Children.Add(Next);
            layout.Children.Add(Node);
            Window = new Window { Width = 700, Height = 550, Content = layout };
            Window.Show();
            Flush();
        }

        public void Press(Key key) {
            Window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            Window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Flush();
        }

        public void Flush() => Dispatcher.UIThread.RunJobs();

        public void Capture(string name) {
            Flush();
            var directory = Path.Combine(Path.GetTempPath(), "opencode", "graphite-preview");
            Directory.CreateDirectory(directory);
            using var frame = Window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            frame.Save(Path.Combine(directory, name + ".png"), PngBitmapEncoderOptions.Default);
        }

        public void Dispose() => Window.Close();
    }
}
