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
using Avalonia.Styling;
using Avalonia.VisualTree;
using FactoryPlanner.GraphitePreview;
using FactoryPlanner.UI.Controls;
using Xunit;

namespace FactoryPlanner.GraphitePreview.Tests;

public sealed class PreviewTests {
    private static readonly string CaptureDirectory = Path.Combine(Path.GetTempPath(), "opencode", "graphite-preview");

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void GhostButtonKeepsUnframedStatesWithoutChangingSecondary(bool light) {
        using var scope = new WindowScope(new ControlsWindow(), light);
        var window = scope.Window;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var buttons = window.GetLogicalDescendants().OfType<AppButton>().ToArray();
        var ghost = buttons.Single(button => button.Variant == AppButtonVariant.Ghost);
        var secondary = buttons.Single(button => Equals(button.Content, "Open folder"));
        Assert.Equal(AppButtonVariant.Secondary, secondary.Variant);
        var presenter = ghost.GetVisualDescendants().OfType<ContentPresenter>()
            .Single(control => control.Name == "PART_ContentPresenter");
        var secondaryPresenter = secondary.GetVisualDescendants().OfType<ContentPresenter>()
            .Single(control => control.Name == "PART_ContentPresenter");

        Assert.Equal(Color.Parse(light ? "#EDF0F4" : "#313E46"),
            Assert.IsAssignableFrom<ISolidColorBrush>(secondaryPresenter.Background).Color);
        Assert.Equal(Colors.Transparent, Assert.IsAssignableFrom<ISolidColorBrush>(ghost.Background).Color);
        Assert.Equal(Colors.Transparent, Assert.IsAssignableFrom<ISolidColorBrush>(ghost.BorderBrush).Color);
        Assert.Equal(new Thickness(0), ghost.BorderThickness);
        AssertFrame(Colors.Transparent);

        var point = ghost.TranslatePoint(new Point(ghost.Bounds.Width / 2, ghost.Bounds.Height / 2), window)!.Value;
        window.MouseMove(point);
        Dispatcher.UIThread.RunJobs();
        Assert.True(ghost.IsPointerOver);
        AssertFrame(Color.Parse(light ? "#E9EDF3" : "#53636D"));
        Capture(window, "ghost-hover");
        window.MouseDown(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.True(ghost.IsPressed);
        AssertFrame(Color.Parse(light ? "#D7DCE4" : "#26323A"));
        Capture(window, "ghost-pressed");
        window.MouseUp(point, MouseButton.Left);
        ghost.IsEnabled = false;
        Dispatcher.UIThread.RunJobs();
        AssertFrame(Colors.Transparent);
        Assert.Equal(Color.Parse(light ? "#687180" : "#929DA5"),
            Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Foreground).Color);
        Capture(window, "ghost-disabled");
        window.MouseMove(new Point(1, 1));
        ghost.IsEnabled = true;
        Dispatcher.UIThread.RunJobs();
        AssertFrame(Colors.Transparent);

        void AssertFrame(Color background) {
            Assert.Equal(background, Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background).Color);
            Assert.Equal(Colors.Transparent, Assert.IsAssignableFrom<ISolidColorBrush>(presenter.BorderBrush).Color);
            Assert.Equal(new Thickness(0), presenter.BorderThickness);
        }
    }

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
        var app = Assert.IsType<PreviewApp>(Application.Current);
        var previousTheme = app.RequestedThemeVariant;
        try {
            foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light }) {
                app.RequestedThemeVariant = theme;
                using var scope = new WindowScope(CreateWindow(specimen));
                var window = scope.Window;
                window.RequestedThemeVariant = theme;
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
        } finally {
            app.RequestedThemeVariant = previousTheme;
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SwitchSupportsKeyboardAndPointer(bool light) {
        using var scope = new WindowScope(new ControlsWindow(), light);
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

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SliderSynchronizesNumericInputAndNavigatesMarks(bool light) {
        var specimen = ZoomSlider();
        using var scope = new WindowScope(new Window { Width = 600, Height = 200, Content = specimen }, light);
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
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ModalDismissesWithEscape(bool forget, bool light) {
        using var ownerScope = new WindowScope(new DialogsWindow(), light);
        ownerScope.Window.Show();
        using var dialogScope = new WindowScope(new PreviewDialog(forget), light);
        var closed = dialogScope.Window.ShowDialog(ownerScope.Window);
        Capture(dialogScope.Window, forget ? "forget-modal" : "settings-modal");
        dialogScope.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        ownerScope.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        await closed;
        Assert.False(dialogScope.Window.IsVisible);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DropdownAndMenuRenderOpen(bool light) {
        using var controls = new WindowScope(new ControlsWindow(), light);
        controls.Window.Show();
        var combo = controls.Window.GetLogicalDescendants().OfType<ComboBox>().Single();
        combo.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        combo.IsDropDownOpen = true;
        Capture(controls.Window, "dropdown-open");
        Assert.True(combo.IsDropDownOpen);
        Assert.Contains(combo.GetVisualDescendants().OfType<Popup>(), popup => popup.IsUsingOverlayLayer);
        combo.IsDropDownOpen = false;

        using var dialogs = new WindowScope(new DialogsWindow(), light);
        dialogs.Window.Show();
        var actions = dialogs.Window.GetLogicalDescendants().OfType<Button>().Single(x => x.ContextMenu is not null);
        actions.ContextMenu!.Open(actions);
        Capture(dialogs.Window, "context-menu-open");
        Assert.True(actions.ContextMenu.IsOpen);
        actions.ContextMenu.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SliderSnapsWhileDragging(bool light) {
        var specimen = ZoomSlider();
        using var scope = new WindowScope(new Window { Width = 600, Height = 200, Content = specimen }, light);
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

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ButtonContentIsCenteredAtEverySize(bool light) {
        using var scope = new WindowScope(new ControlsWindow(), light);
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

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SliderMarksFollowThumbTravelAndHoverWithoutBlocks(bool light) {
        var specimen = ZoomSlider();
        using var scope = new WindowScope(new Window { Width = 600, Height = 200, Content = specimen }, light);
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
        Assert.Equal(Color.Parse(light ? "#9A6B23" : "#E2BC77"), Assert.IsAssignableFrom<ISolidColorBrush>(preset.Foreground).Color);
        Assert.DoesNotContain(preset.GetVisualDescendants().OfType<Border>(),
            border => border.Bounds.Width > 1 && border.Background is ISolidColorBrush brush && brush.Color.A != 0);
        Capture(window, "slider-mark-hover");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MenuHighlightsRowsAndPreservesDestructiveText(bool light) {
        using var scope = new WindowScope(new DialogsWindow(), light);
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
            Assert.Equal(BrushColor(window, "GraphiteHoverBrush"), Assert.IsAssignableFrom<ISolidColorBrush>(background.Background).Color);
            var header = item.GetVisualDescendants().OfType<ContentPresenter>().Single(x => x.Name == "PART_HeaderPresenter");
            Assert.Equal(BrushColor(window, item.Classes.Contains("danger") ? "GraphiteErrorBrush" : "GraphiteTextBrush"),
                Assert.IsAssignableFrom<ISolidColorBrush>(header.Foreground).Color);
            Capture(window, $"context-menu-{item.Header}-hover");
        }
        menu.Close();
    }

    private static Color BrushColor(Window window, string key) =>
        Assert.IsAssignableFrom<ISolidColorBrush>(window.FindResource(window.ActualThemeVariant, key)).Color;

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompactNoticesFollowSeverityAndLiveThemeChanges(bool light) {
        var panel = new StackPanel();
        foreach (var severity in Enum.GetValues<NoticeSeverity>())
            panel.Children.Add(new InlineNotice { Message = severity.ToString(), Severity = severity });
        using var scope = new WindowScope(new Window { Width = 500, Height = 300, Content = panel }, light);
        var window = scope.Window;
        window.Show();
        foreach (var theme in new[] { light ? ThemeVariant.Light : ThemeVariant.Dark, light ? ThemeVariant.Dark : ThemeVariant.Light }) {
            window.RequestedThemeVariant = theme;
            Dispatcher.UIThread.RunJobs();
            foreach (var notice in panel.Children.OfType<InlineNotice>()) {
                var message = notice.GetVisualDescendants().OfType<TextBlock>().Single(x => x.Classes.Contains("notice-message"));
                var key = notice.Severity switch {
                    NoticeSeverity.Information => "GraphiteMutedBrush",
                    NoticeSeverity.Success => "GraphiteSuccessBrush",
                    NoticeSeverity.Error => "GraphiteErrorBrush",
                    _ => "WorkspaceWarningForegroundBrush"
                };
                Assert.Equal(BrushColor(window, key), Assert.IsAssignableFrom<ISolidColorBrush>(message.Foreground).Color);
            }
            Capture(window, "compact-notices");
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SliderDisplaysFractionalValuesAndKeepsUnitsWithoutNumericInput(bool light) {
        var specimen = new ValueSlider {
            Label = "Speed", Unit = "x", Minimum = 0, Maximum = 1, Value = 0.25,
            Marks = [0, 0.25, 0.5, 1]
        };
        using var scope = new WindowScope(new Window { Width = 600, Height = 200, Content = specimen }, light);
        scope.Window.Show();
        Dispatcher.UIThread.RunJobs();
        var preset = specimen.GetLogicalDescendants().OfType<Button>()
            .Single(x => Equals(x.Content, 0.25.ToString("0.################", System.Globalization.CultureInfo.CurrentCulture)));
        Assert.Contains("current", preset.Classes);
        var numeric = specimen.GetLogicalDescendants().OfType<NumericUpDown>().Single();
        Assert.Equal(0.25m, numeric.Value);
        Assert.Equal("0.################", numeric.FormatString);
        specimen.ShowNumeric = false;
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(specimen.GetVisualDescendants().OfType<TextBlock>(), x => x.Text == "Speed · x");
        Capture(scope.Window, "fractional-slider");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ButtonsPreserveThemedInteractionStates(bool light) {
        using var scope = new WindowScope(new ControlsWindow(), light);
        var window = scope.Window;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        foreach (var caption in new[] { "Create plan", "Open folder", "Compact · 28", "Forget" }) {
            var button = window.GetLogicalDescendants().OfType<AppButton>().Single(x => Equals(x.Content, caption));
            var prefix = $"AppButton{button.Variant}";
            var presenter = button.GetVisualDescendants().OfType<ContentPresenter>()
                .Single(x => x.Name == "PART_ContentPresenter");
            var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
            window.MouseMove(point);
            Dispatcher.UIThread.RunJobs();
            Assert.True(button.IsPointerOver);
            var hoverKey = button.Variant == AppButtonVariant.Neutral ? "AppButtonSecondaryHover" : prefix + "Hover";
            Assert.Equal(BrushColor(window, hoverKey), Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background).Color);
            window.MouseDown(point, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            Assert.True(button.IsPressed);
            var pressedKey = prefix + (button.Variant == AppButtonVariant.Danger ? "Hover" : "Pressed");
            Assert.Equal(BrushColor(window, pressedKey), Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background).Color);
            window.MouseUp(point, MouseButton.Left);
            button.Focus(NavigationMethod.Tab);
            Assert.True(button.IsKeyboardFocusWithin);
            button.IsEnabled = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(BrushColor(window, "AppButtonDisabledBackground"),
                Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background).Color);
            Assert.Equal(BrushColor(window, "AppButtonDisabledForeground"),
                Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Foreground).Color);
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void GalleryUsesProductionComponentsAndExposesValidation(bool light) {
        using var scope = new WindowScope(new ControlsWindow(), light);
        scope.Window.Show();
        Dispatcher.UIThread.RunJobs();
        var controls = scope.Window.GetLogicalDescendants().ToArray();
        foreach (var expected in new[] {
                     ("Create plan", AppButtonVariant.Primary), ("Open folder", AppButtonVariant.Secondary),
                     ("Forget", AppButtonVariant.Danger), ("Unavailable", AppButtonVariant.Neutral)
                 }) {
            var button = controls.OfType<AppButton>().Single(x => Equals(x.Content, expected.Item1));
            Assert.Equal(expected.Item2, button.Variant);
            Assert.Equal(expected.Item1 != "Unavailable", button.IsEnabled);
        }
        var invalid = controls.OfType<FormField>().Single(x => x.Label == "Required value");
        Assert.Equal("A plan name is required.", invalid.ValidationMessage);
        Assert.Contains(invalid.GetVisualDescendants().OfType<TextBlock>(),
            x => x.Text == invalid.ValidationMessage && x.IsVisible);
        Assert.Contains("invalid", Assert.IsType<TextBox>(invalid.FieldContent).Classes);
        var sliders = controls.OfType<ValueSlider>().ToArray();
        Assert.Equal(3, sliders.Length);
        var pan = sliders.Single(x => x.Label == "Pan speed");
        Assert.False(pan.ShowNumeric);
        Assert.Empty(pan.GetLogicalDescendants().OfType<NumericUpDown>());
        var volume = sliders.Single(x => x.Label == "Volume");
        Assert.Empty(volume.Marks);
        Assert.DoesNotContain(volume.GetLogicalDescendants().OfType<Button>(), x => x.Classes.Contains("slider-mark"));

        using var containers = new WindowScope(new ContainersWindow(), light);
        containers.Window.Show();
        Dispatcher.UIThread.RunJobs();
        var notices = containers.Window.GetLogicalDescendants().OfType<InlineNotice>().ToArray();
        Assert.Equal(Enum.GetValues<NoticeSeverity>().Order(), notices.Select(x => x.Severity).Order());
        foreach (var notice in notices) {
            var title = notice.GetVisualDescendants().OfType<TextBlock>().Single(x => x.Classes.Contains("notice-title"));
            Assert.True(title.IsVisible);
            Assert.Equal(notice.Title, title.Text);
            Assert.Contains(notice.GetVisualDescendants().OfType<TextBlock>(), x => x.Text == notice.Message);
        }
        Assert.Equal("No plans yet", containers.Window.GetLogicalDescendants().OfType<EmptyState>().Single().Title);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SliderPreservesTwoWayBindingThroughConfigurationChanges(bool light) {
        var source = new Slider { Minimum = 0, Maximum = 300, Value = 100 };
        var specimen = ZoomSlider();
        specimen.Bind(ValueSlider.ValueProperty, new Avalonia.Data.Binding(nameof(Slider.Value)) { Source = source });
        using var scope = new WindowScope(new Window { Width = 600, Height = 200, Content = specimen }, light);
        scope.Window.Show();
        Dispatcher.UIThread.RunJobs();
        var numeric = specimen.GetLogicalDescendants().OfType<NumericUpDown>().Single();
        numeric.Value = 123;
        Assert.Equal(123, source.Value);
        source.Value = 150;
        Assert.Equal(150, specimen.Value);
        specimen.ShowNumeric = false;
        specimen.Marks = [25, 75, 125, 175, 200];
        Assert.Empty(specimen.GetLogicalDescendants().OfType<NumericUpDown>());
        source.Value = 125;
        Assert.Equal(125, specimen.Value);
        var preset = specimen.GetLogicalDescendants().OfType<Button>().Single(x => Equals(x.Content, "75"));
        preset.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(75, source.Value);
        specimen.ShowNumeric = true;
        Assert.Equal(75m, specimen.GetLogicalDescendants().OfType<NumericUpDown>().Single().Value);
    }

    private static ValueSlider ZoomSlider() => new() {
        Label = "Zoom", Minimum = 25, Maximum = 200, Value = 100, DefaultValue = 100,
        Marks = [25, 50, 100, 150, 200], Unit = "%"
    };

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
        frame.Save(Path.Combine(CaptureDirectory, $"{name}-{window.ActualThemeVariant}.png"), PngBitmapEncoderOptions.Default);
    }

    private sealed class WindowScope : IDisposable {
        public WindowScope(Window window, bool light = false) {
            Window = window;
            Window.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
        }

        public Window Window { get; }
        public void Dispose() => Window.Close();
    }
}
