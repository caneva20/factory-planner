using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class SettingsWindowInteractionTests {
    [AvaloniaTheory]
    [InlineData(760)]
    [InlineData(720)]
    public void SettingsControlsPreserveValuesAndNativeKeyboardInteraction(int width) {
        var directory = Path.Combine(Path.GetTempPath(), $"settings-controls-{Guid.NewGuid():N}");
        var settings = new SettingsService(directory);
        var viewModel = new SettingsViewModel(new WorkspaceApplication(TestDefinitions.Source), settings);
        var window = new SettingsWindow(viewModel) { Width = width };
        try {
            window.Show();
            Settle(window);
            var autosave = window.FindControl<ToggleSwitch>("AutosaveToggle")!;
            var initial = settings.AutosaveEnabled;
            autosave.Focus();
            Press(window, Key.Space);
            Assert.Equal(!initial, settings.AutosaveEnabled);
            Assert.Equal(!initial, new SettingsService(directory).AutosaveEnabled);
            Assert.Equal(!initial, window.FindControl<NumericUpDown>("IntervalInput")!.IsEnabled);

            viewModel.SelectedPage = 1;
            Settle(window);
            var slider = window.FindControl<Slider>("GridStrengthSlider")!;
            var numeric = window.FindControl<NumericUpDown>("GridStrengthInput")!;
            var track = slider.GetVisualDescendants().OfType<Track>().Single();
            foreach (var mark in window.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("slider-mark"))) {
                var value = double.Parse((string)mark.Tag!, System.Globalization.CultureInfo.InvariantCulture);
                var expected = track.TranslatePoint(default, window)!.Value.X + track.Thumb!.Bounds.Width / 2
                    + (track.Bounds.Width - track.Thumb.Bounds.Width) * value / 100;
                var actual = mark.TranslatePoint(new Point(mark.Bounds.Width / 2, 0), window)!.Value.X;
                Assert.True(Math.Abs(expected - actual) <= 1, $"Preset {value}: expected center {expected}, actual {actual}");
            }
            numeric.Value = 37;
            Settle(window);
            Assert.Equal(37, slider.Value);
            Assert.Equal(.37, settings.GridStrength);
            numeric.Value = null;
            Assert.Equal(.37, settings.GridStrength);
            slider.Focus();
            Press(window, Key.Right);
            Assert.Equal(40, slider.Value);
            Assert.Equal(40m, numeric.Value);
            Press(window, Key.Home);
            Assert.Equal(0, slider.Value);
            Press(window, Key.End);
            Assert.Equal(100, slider.Value);

            var preset = window.GetVisualDescendants().OfType<Button>()
                .Single(button => button.Classes.Contains("slider-mark") && Equals(button.Content, "25"));
            preset.Focus();
            Press(window, Key.Enter);
            Assert.Equal(25, slider.Value);
            Assert.Equal(25m, numeric.Value);
            Assert.Contains("current", preset.Classes);
            var thumb = track.Thumb!;
            var start = thumb.TranslatePoint(new Point(thumb.Bounds.Width / 2, thumb.Bounds.Height / 2), window)!.Value;
            var end = start + new Vector(39, 0);
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            window.MouseUp(end, MouseButton.Left);
            Assert.NotEqual(25, slider.Value);
            Assert.Equal(0, slider.Value % 5);
            Assert.Equal((decimal)slider.Value, numeric.Value);

            viewModel.ConnectionStyle = ConnectionStyle.Curved;
            viewModel.ConnectionBundling = ConnectionBundling.Merge;
            Settle(window);
            var wires = window.FindControl<ComboBox>("ConnectionBundlingSelect")!;
            var help = window.FindControl<TextBlock>("WireLayoutHelp")!;
            Assert.False(wires.IsEnabled);
            var bounds = wires.Bounds;
            help.Focus();
            Settle(window);
            Assert.True(ToolTip.GetIsOpen(help));
            Assert.Equal(bounds, wires.Bounds);
            slider.Focus();
            Assert.False(ToolTip.GetIsOpen(help));
            ToolTip.SetShowDelay(help, 0);
            help.BringIntoView();
            Settle(window);
            var helpPoint = help.TranslatePoint(new Point(10, help.Bounds.Height / 2), window)!.Value;
            window.MouseMove(helpPoint);
            Settle(window);
            Assert.True(ToolTip.GetIsOpen(help));
            window.MouseMove(default);
            Assert.False(ToolTip.GetIsOpen(help));
            viewModel.ConnectionStyle = ConnectionStyle.AutoRoutedOrthogonal;
            Assert.True(wires.IsEnabled);
            Assert.Equal(ConnectionBundling.Merge, viewModel.ConnectionBundling);
            wires.BringIntoView();
            wires.Focus();
            Press(window, Key.F4);
            Settle(window);
            Assert.True(wires.IsDropDownOpen);
            Assert.Contains(wires.GetVisualDescendants().OfType<Popup>(), popup => popup.IsUsingOverlayLayer);
            Press(window, Key.Escape);
            Assert.False(wires.IsDropDownOpen);
            Assert.Equal(ConnectionBundling.Merge, viewModel.ConnectionBundling);

            var combo = window.FindControl<ComboBox>("ConnectionStyleSelect")!;
            combo.BringIntoView();
            combo.Focus();
            Press(window, Key.F4);
            Settle(window);
            Assert.True(combo.IsDropDownOpen);
            Assert.Contains(combo.GetVisualDescendants().OfType<Popup>(), popup => popup.IsUsingOverlayLayer);
            Press(window, Key.Down);
            Press(window, Key.Enter);
            Assert.False(combo.IsDropDownOpen);
            Assert.All(window.GetVisualDescendants().OfType<ComboBox>(), control => {
                Assert.True(control.Bounds.Width > 200);
                Assert.True(control.TranslatePoint(new Point(control.Bounds.Width, 0), window)!.Value.X <= width);
            });
        } finally {
            window.Close();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void Press(Window window, Key key) {
        window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Settle(Window window) {
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }
}
