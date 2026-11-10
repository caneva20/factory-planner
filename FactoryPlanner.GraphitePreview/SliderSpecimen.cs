using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace FactoryPlanner.GraphitePreview;

public sealed class SliderSpecimen : StackPanel {
    private readonly Slider slider;
    private readonly NumericUpDown? numeric;
    private readonly List<(double Value, Button Button)> presets = [];
    private bool synchronizing;

    public double Value => slider.Value;

    public SliderSpecimen(string label, double minimum, double maximum, double value,
        double[] marks, bool showNumeric, string unit) {
        Spacing = 8;
        Children.Add(Specimens.Text(label, size: 12));
        slider = new Slider {
            Minimum = minimum, Maximum = maximum, Value = value, SmallChange = 1,
            Ticks = new AvaloniaList<double>(marks), IsSnapToTickEnabled = marks.Length > 0
        };
        var track = Specimens.Stack(slider);
        track.Spacing = 0;
        if (marks.Length > 0) {
            var points = new Canvas { Height = 32, ClipToBounds = false };
            foreach (var mark in marks) {
                var preset = Specimens.Button(mark.ToString("0"), "slider-mark", () => SetValue(mark));
                preset.Classes.Set("current", mark == value);
                presets.Add((mark, preset));
                ToolTip.SetTip(preset, $"Set {label.ToLowerInvariant()} to {mark:0}{unit}");
                points.Children.Add(preset);
            }
            points.LayoutUpdated += (_, _) => {
                var sliderTrack = slider.GetVisualDescendants().OfType<Track>().FirstOrDefault();
                if (sliderTrack?.Thumb is not { } thumb || sliderTrack.TranslatePoint(default, points) is not { } origin) return;
                foreach (var preset in presets) {
                    var fraction = (preset.Value - minimum) / (maximum - minimum);
                    Canvas.SetLeft(preset.Button, origin.X + thumb.Bounds.Width / 2
                        + (sliderTrack.Bounds.Width - thumb.Bounds.Width) * fraction - preset.Button.Bounds.Width / 2);
                }
            };
            track.Children.Add(points);
            slider.AddHandler(KeyDownEvent, (_, e) => {
                double? next = e.Key switch {
                    Key.Left or Key.Down => marks.LastOrDefault(x => x < slider.Value, marks[0]),
                    Key.Right or Key.Up => marks.FirstOrDefault(x => x > slider.Value, marks[^1]),
                    Key.Home => marks[0],
                    Key.End => marks[^1],
                    _ => null
                };
                if (next.HasValue) { SetValue(next.Value); e.Handled = true; }
            }, RoutingStrategies.Tunnel);
        }
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions(showNumeric ? "*,88,Auto" : "*,Auto"), ColumnSpacing = 12 };
        row.Children.Add(track);
        if (showNumeric) {
            numeric = new NumericUpDown {
                Minimum = (decimal)minimum, Maximum = (decimal)maximum, Value = (decimal)value,
                Increment = 1, FormatString = "0", ShowButtonSpinner = false,
                VerticalAlignment = VerticalAlignment.Top
            };
            numeric.ValueChanged += (_, _) => {
                if (!synchronizing && numeric.Value.HasValue) SetValue((double)numeric.Value.Value);
            };
            var entry = Specimens.Stack(numeric, Specimens.Text(unit, "muted"));
            entry.Spacing = 0;
            Grid.SetColumn(entry, 1);
            row.Children.Add(entry);
        }
        var reset = Specimens.Button("Reset", "secondary compact", () => SetValue(value));
        reset.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(reset, showNumeric ? 2 : 1);
        row.Children.Add(reset);
        slider.PropertyChanged += (_, e) => {
            if (e.Property == Slider.ValueProperty && !synchronizing) SetValue(slider.Value);
        };
        Children.Add(row);
    }

    private void SetValue(double value) {
        synchronizing = true;
        try {
            slider.Value = value;
            if (numeric is not null) numeric.Value = (decimal)slider.Value;
            foreach (var preset in presets) preset.Button.Classes.Set("current", preset.Value == slider.Value);
        } finally {
            synchronizing = false;
        }
    }
}
