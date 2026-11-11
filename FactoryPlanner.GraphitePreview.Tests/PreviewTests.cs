using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.GraphitePreview;
using Xunit;

namespace FactoryPlanner.GraphitePreview.Tests;

public sealed class PreviewTests {
    private static readonly string CaptureDirectory = Path.Combine(Path.GetTempPath(), "opencode", "graphite-preview");

    [AvaloniaTheory]
    [InlineData("controls", 1000, 860)]
    [InlineData("controls", 720, 480)]
    [InlineData("containers", 1000, 860)]
    [InlineData("containers", 720, 480)]
    [InlineData("dialogs", 1000, 860)]
    [InlineData("dialogs", 720, 480)]
    [InlineData("nodes", 1000, 860)]
    [InlineData("nodes", 720, 480)]
    public void WindowsRender(string specimen, int width, int height) {
        using var scope = new WindowScope(CreateWindow(specimen));
        var window = scope.Window;
        window.Width = width;
        window.Height = height;
        window.Show();
        Capture(window, $"{specimen}-{width}");
        Assert.Equal(width, window.ClientSize.Width);
        Assert.NotEmpty(window.GetVisualDescendants().OfType<TextBlock>());
        if (specimen == "containers")
            Assert.Equal(0, window.GetLogicalDescendants().OfType<ListBox>().Single().SelectedIndex);
        var scroll = window.GetVisualDescendants().OfType<ScrollViewer>().First();
        scroll.ScrollToEnd();
        Capture(window, $"{specimen}-{width}-bottom");
    }

    [AvaloniaFact]
    public void SwitchSupportsKeyboardAndPointer() {
        using var scope = new WindowScope(new ControlsWindow());
        var window = scope.Window;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var toggle = window.GetLogicalDescendants().OfType<ToggleSwitch>().First();
        toggle.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        Assert.True(toggle.IsChecked);
        toggle.Focus();
        Press(window, Key.Space);
        Assert.False(toggle.IsChecked);
        var point = toggle.TranslatePoint(new Point(18, toggle.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Assert.True(toggle.IsChecked);
        Capture(window, "switch-on");
    }

    [AvaloniaFact]
    public void SliderSynchronizesNumericInputAndNavigatesMarks() {
        var specimen = new SliderSpecimen("Zoom", 25, 200, 100, [25, 50, 100, 150, 200], true, "%");
        using var scope = new WindowScope(new Window { Width = 600, Height = 200, Content = specimen });
        var window = scope.Window;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var numeric = specimen.GetLogicalDescendants().OfType<NumericUpDown>().Single();
        var slider = specimen.GetLogicalDescendants().OfType<Slider>().Single();
        numeric.Value = 123;
        Assert.Equal(123, specimen.Value);
        slider.Focus();
        Press(window, Key.Right);
        Assert.Equal(150, specimen.Value);
        Assert.Equal(150m, numeric.Value);
        Press(window, Key.Left);
        Assert.Equal(100, specimen.Value);
        Press(window, Key.Home);
        Assert.Equal(25, specimen.Value);
        Press(window, Key.End);
        Assert.Equal(200, specimen.Value);
        var mark = specimen.GetLogicalDescendants().OfType<Button>().Single(x => Equals(x.Content, "50"));
        mark.Focus();
        Press(window, Key.Space);
        Assert.Equal(50, specimen.Value);
        var reset = specimen.GetLogicalDescendants().OfType<Button>().Single(x => Equals(x.Content, "Reset"));
        reset.Focus();
        Press(window, Key.Space);
        Assert.Equal(100, specimen.Value);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ModalDismissesWithEscape(bool forget) {
        using var ownerScope = new WindowScope(new DialogsWindow());
        ownerScope.Window.Show();
        using var dialogScope = new WindowScope(new PreviewDialog(forget));
        var closed = dialogScope.Window.ShowDialog(ownerScope.Window);
        Capture(dialogScope.Window, forget ? "forget-modal" : "settings-modal");
        dialogScope.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        ownerScope.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        await closed;
        Assert.False(dialogScope.Window.IsVisible);
    }

    [AvaloniaFact]
    public void DropdownAndMenuRenderOpen() {
        using var controls = new WindowScope(new ControlsWindow());
        controls.Window.Show();
        var combo = controls.Window.GetLogicalDescendants().OfType<ComboBox>().Single();
        combo.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        combo.IsDropDownOpen = true;
        Capture(controls.Window, "dropdown-open");
        Assert.True(combo.IsDropDownOpen);
        Assert.Contains(combo.GetVisualDescendants().OfType<Popup>(), popup => popup.IsUsingOverlayLayer);
        combo.IsDropDownOpen = false;

        using var dialogs = new WindowScope(new DialogsWindow());
        dialogs.Window.Show();
        var actions = dialogs.Window.GetLogicalDescendants().OfType<Button>().Single(x => x.ContextMenu is not null);
        actions.ContextMenu!.Open(actions);
        Capture(dialogs.Window, "context-menu-open");
        Assert.True(actions.ContextMenu.IsOpen);
        actions.ContextMenu.Close();
    }

    [AvaloniaFact]
    public void SliderSnapsWhileDragging() {
        var specimen = new SliderSpecimen("Zoom", 25, 200, 100, [25, 50, 100, 150, 200], true, "%");
        using var scope = new WindowScope(new Window { Width = 600, Height = 200, Content = specimen });
        var window = scope.Window;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var slider = specimen.GetLogicalDescendants().OfType<Slider>().Single();
        var thumb = slider.GetVisualDescendants().OfType<Thumb>().Single();
        var start = thumb.TranslatePoint(new Point(thumb.Bounds.Width / 2, thumb.Bounds.Height / 2), window)!.Value;
        var end = start + new Vector(60, 0);
        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        Assert.Contains(specimen.Value, new double[] { 25, 50, 100, 150, 200 });
        Assert.NotEqual(100, specimen.Value);
        Assert.Equal((decimal)specimen.Value, specimen.GetLogicalDescendants().OfType<NumericUpDown>().Single().Value);
        var draggedValue = specimen.Value;
        window.MouseUp(end, MouseButton.Left);
        Assert.Equal(draggedValue, specimen.Value);
    }

    [AvaloniaFact]
    public void ButtonContentIsCenteredAtEverySize() {
        using var scope = new WindowScope(new ControlsWindow());
        scope.Window.Show();
        Dispatcher.UIThread.RunJobs();
        foreach (var size in new[] { ("Compact · 28", 28), ("Standard · 36", 36), ("Large · 40", 40) }) {
            var button = scope.Window.GetLogicalDescendants().OfType<Button>().Single(x => Equals(x.Content, size.Item1));
            Assert.Equal(size.Item2, button.Bounds.Height);
            Assert.Equal(HorizontalAlignment.Center, button.HorizontalContentAlignment);
            Assert.Equal(VerticalAlignment.Center, button.VerticalContentAlignment);
            var presenter = button.GetVisualDescendants().OfType<ContentPresenter>().Single();
            Assert.Equal(VerticalAlignment.Center, presenter.VerticalContentAlignment);
        }
    }

    [AvaloniaFact]
    public void SliderMarksFollowThumbTravelAndHoverWithoutBlocks() {
        var specimen = new SliderSpecimen("Zoom", 25, 200, 100, [25, 50, 100, 150, 200], true, "%");
        using var scope = new WindowScope(new Window { Width = 600, Height = 200, Content = specimen });
        var window = scope.Window;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var slider = specimen.GetLogicalDescendants().OfType<Slider>().Single();
        var track = slider.GetVisualDescendants().OfType<Track>().Single();
        var marks = specimen.GetLogicalDescendants().OfType<Button>().Where(x => x.Classes.Contains("slider-mark")).ToArray();
        foreach (var width in new[] { 600, 400 }) {
            window.Width = width;
            Dispatcher.UIThread.RunJobs();
            foreach (var mark in marks) {
                var value = double.Parse((string)mark.Content!);
                var expected = track.TranslatePoint(default, window)!.Value.X + track.Thumb!.Bounds.Width / 2
                    + (track.Bounds.Width - track.Thumb.Bounds.Width) * (value - 25) / 175;
                var actual = mark.TranslatePoint(new Point(mark.Bounds.Width / 2, 0), window)!.Value.X;
                Assert.InRange(Math.Abs(expected - actual), 0, 0.5);
            }
        }
        var preset = marks.Single(x => Equals(x.Content, "50"));
        var originalBounds = preset.Bounds;
        window.MouseMove(preset.TranslatePoint(new Point(18, 14), window)!.Value);
        Dispatcher.UIThread.RunJobs();
        Assert.True(preset.IsPointerOver);
        Assert.Equal(originalBounds, preset.Bounds);
        Assert.Equal(Color.Parse("#E2BC77"), Assert.IsAssignableFrom<ISolidColorBrush>(preset.Foreground).Color);
        Assert.DoesNotContain(preset.GetVisualDescendants().OfType<Border>(),
            border => border.Bounds.Width > 1 && border.Background is ISolidColorBrush brush && brush.Color.A != 0);
        Capture(window, "slider-mark-hover");
    }

    [AvaloniaFact]
    public void MenuHighlightsRowsAndPreservesDestructiveText() {
        using var scope = new WindowScope(new DialogsWindow());
        var window = scope.Window;
        window.Show();
        var actions = window.GetLogicalDescendants().OfType<Button>().Single(x => x.ContextMenu is not null);
        var menu = actions.ContextMenu!;
        menu.Open(actions);
        Dispatcher.UIThread.RunJobs();
        Assert.True(menu.Bounds.Width >= 190);
        foreach (var item in menu.Items.OfType<MenuItem>()) {
            window.MouseMove(item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), window)!.Value);
            Dispatcher.UIThread.RunJobs();
            Assert.True(item.IsPointerOver);
            var background = item.GetVisualDescendants().OfType<Border>().Single(x => x.Name == "PART_LayoutRoot");
            Assert.Equal(Color.Parse("#53636D"), Assert.IsAssignableFrom<ISolidColorBrush>(background.Background).Color);
            var header = item.GetVisualDescendants().OfType<ContentPresenter>().Single(x => x.Name == "PART_HeaderPresenter");
            Assert.Equal(Color.Parse(item.Classes.Contains("danger") ? "#FFC0AC" : "#EFEEE7"),
                Assert.IsAssignableFrom<ISolidColorBrush>(header.Foreground).Color);
            Capture(window, $"context-menu-{item.Header}-hover");
        }
        menu.Close();
    }

    private static void Press(Window window, Key key) {
        window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static Window CreateWindow(string specimen) => specimen switch {
        "controls" => new ControlsWindow(),
        "containers" => new ContainersWindow(),
        "dialogs" => new DialogsWindow(),
        "nodes" => new NodesWindow(),
        _ => throw new ArgumentOutOfRangeException(nameof(specimen))
    };

    private static void Capture(Window window, string name) {
        Dispatcher.UIThread.RunJobs();
        Directory.CreateDirectory(CaptureDirectory);
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.Save(Path.Combine(CaptureDirectory, name + ".png"), PngBitmapEncoderOptions.Default);
    }

    private sealed class WindowScope(Window window) : IDisposable {
        public Window Window { get; } = window;
        public void Dispose() => Window.Close();
    }
}
