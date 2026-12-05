using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace FactoryPlanner.UI.Controls;

public sealed class ValueSlider : UserControl {
    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<ValueSlider, string>(nameof(Label), string.Empty);
    public static readonly StyledProperty<string> UnitProperty =
        AvaloniaProperty.Register<ValueSlider, string>(nameof(Unit), string.Empty);
    public static readonly StyledProperty<double> MinimumProperty =
        AvaloniaProperty.Register<ValueSlider, double>(nameof(Minimum));
    public static readonly StyledProperty<double> MaximumProperty =
        AvaloniaProperty.Register<ValueSlider, double>(nameof(Maximum), 100);
    public static readonly StyledProperty<decimal?> NumericMaximumProperty =
        AvaloniaProperty.Register<ValueSlider, decimal?>(nameof(NumericMaximum));
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<ValueSlider, double>(nameof(Value), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);
    public static readonly StyledProperty<double> DefaultValueProperty =
        AvaloniaProperty.Register<ValueSlider, double>(nameof(DefaultValue));
    public static readonly StyledProperty<IReadOnlyList<double>> MarksProperty =
        AvaloniaProperty.Register<ValueSlider, IReadOnlyList<double>>(nameof(Marks), Array.Empty<double>());
    public static readonly StyledProperty<bool> ShowNumericProperty =
        AvaloniaProperty.Register<ValueSlider, bool>(nameof(ShowNumeric), true);
    public static readonly StyledProperty<bool> SnapToMarksProperty =
        AvaloniaProperty.Register<ValueSlider, bool>(nameof(SnapToMarks), true);
    public static readonly StyledProperty<string?> DisplayTextProperty =
        AvaloniaProperty.Register<ValueSlider, string?>(nameof(DisplayText));
    public static readonly StyledProperty<bool> ShowResetProperty =
        AvaloniaProperty.Register<ValueSlider, bool>(nameof(ShowReset), true);

    private Slider slider = new();
    private NumericUpDown? numeric;
    private TextBox? readout;
    private readonly List<(double Value, Button Button)> presets = [];
    private bool synchronizing;
    private bool initialized;

    public ValueSlider() {
        Classes.Add("value-slider");
        initialized = true;
        Build();
    }

    public string Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string Unit { get => GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public double Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    /// <summary>Allows precise entry beyond the end of the slider track.</summary>
    public decimal? NumericMaximum { get => GetValue(NumericMaximumProperty); set => SetValue(NumericMaximumProperty, value); }
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double DefaultValue { get => GetValue(DefaultValueProperty); set => SetValue(DefaultValueProperty, value); }
    public IReadOnlyList<double> Marks { get => GetValue(MarksProperty); set => SetValue(MarksProperty, value); }
    public bool ShowNumeric { get => GetValue(ShowNumericProperty); set => SetValue(ShowNumericProperty, value); }
    /// <summary>When false, marks are only shortcuts: the slider moves in whole steps and typed values are kept exact.</summary>
    public bool SnapToMarks { get => GetValue(SnapToMarksProperty); set => SetValue(SnapToMarksProperty, value); }
    /// <summary>When set, the numeric field is replaced by this read-only text, for example "∞".</summary>
    public string? DisplayText { get => GetValue(DisplayTextProperty); set => SetValue(DisplayTextProperty, value); }
    public bool ShowReset { get => GetValue(ShowResetProperty); set => SetValue(ShowResetProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (!initialized || synchronizing) return;
        if (change.Property == DisplayTextProperty) UpdateReadout();
        else if (change.Property == ValueProperty) Synchronize(Value);
        else if (change.Property == LabelProperty || change.Property == UnitProperty
                 || change.Property == MinimumProperty || change.Property == MaximumProperty || change.Property == NumericMaximumProperty
                 || change.Property == MarksProperty || change.Property == ShowNumericProperty
                 || change.Property == SnapToMarksProperty || change.Property == ShowResetProperty) Build();
    }

    private void Build() {
        presets.Clear();
        numeric = null;
        readout = null;
        var minimum = Minimum;
        var maximum = Math.Max(minimum, Maximum);
        var marks = Marks.Where(x => double.IsFinite(x) && x >= minimum && x <= maximum).Distinct().Order().ToArray();
        slider = new Slider {
            Minimum = minimum, Maximum = maximum, Value = Value, SmallChange = 1,
            Ticks = new AvaloniaList<double>(SnapToMarks ? marks : []),
            IsSnapToTickEnabled = SnapToMarks ? marks.Length > 0 : true, TickFrequency = 1
        };
        AutomationProperties.SetName(slider, Label);
        var track = new StackPanel { Spacing = 0 };
        track.Children.Add(slider);
        if (marks.Length > 0) {
            var points = new Canvas { Height = 32, ClipToBounds = false };
            foreach (var mark in marks) {
                var preset = new Button { Content = mark.ToString("0.################", CultureInfo.CurrentCulture) };
                preset.Classes.Add("slider-mark");
                preset.Click += (_, _) => SetCurrentValue(ValueProperty, mark);
                presets.Add((mark, preset));
                var markDescription = $"Set {Label.ToLowerInvariant()} to {mark:0.################}{Unit}";
                ToolTip.SetTip(preset, markDescription);
                AutomationProperties.SetName(preset, markDescription);
                points.Children.Add(preset);
            }
            points.LayoutUpdated += (_, _) => {
                var sliderTrack = slider.GetVisualDescendants().OfType<Track>().FirstOrDefault();
                if (sliderTrack?.Thumb is not { } thumb || sliderTrack.TranslatePoint(default, points) is not { } origin) return;
                foreach (var preset in presets) {
                    var fraction = maximum > minimum ? (preset.Value - minimum) / (maximum - minimum) : 0;
                    Canvas.SetLeft(preset.Button, origin.X + thumb.Bounds.Width / 2
                        + (sliderTrack.Bounds.Width - thumb.Bounds.Width) * fraction - preset.Button.Bounds.Width / 2);
                }
            };
            track.Children.Add(points);
            if (SnapToMarks) slider.AddHandler(KeyDownEvent, (_, e) => {
                double? next = e.Key switch {
                    Key.Left or Key.Down => marks.LastOrDefault(x => x < slider.Value, marks[0]),
                    Key.Right or Key.Up => marks.FirstOrDefault(x => x > slider.Value, marks[^1]),
                    Key.Home => marks[0],
                    Key.End => marks[^1],
                    _ => null
                };
                if (next.HasValue) { SetCurrentValue(ValueProperty, next.Value); e.Handled = true; }
            }, RoutingStrategies.Tunnel);
        }
        var columns = (ShowNumeric ? "*,88" : "*") + (ShowReset ? ",Auto" : "");
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions(columns), ColumnSpacing = 12 };
        row.Children.Add(track);
        if (ShowNumeric) {
            numeric = new NumericUpDown {
                Minimum = (decimal)minimum, Maximum = Math.Max((decimal)maximum, NumericMaximum ?? (decimal)maximum),
                Value = (decimal)slider.Value,
                Increment = 1, FormatString = "0.################", ShowButtonSpinner = false,
                VerticalAlignment = VerticalAlignment.Top
            };
            AutomationProperties.SetName(numeric, Label);
            numeric.ValueChanged += (_, _) => {
                if (!synchronizing && numeric.Value.HasValue) SetCurrentValue(ValueProperty, (double)numeric.Value.Value);
            };
            var entry = new StackPanel { Spacing = 0 };
            readout = new TextBox {
                IsReadOnly = true, Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top
            };
            AutomationProperties.SetName(readout, Label);
            entry.Children.Add(numeric);
            entry.Children.Add(readout);
            entry.Children.Add(new AppText { Text = Unit, Tone = AppTextTone.Muted, Role = AppTextRole.Caption });
            Grid.SetColumn(entry, 1);
            row.Children.Add(entry);
        }
        if (ShowReset) {
            var reset = new AppButton {
                Content = "Reset", Variant = AppButtonVariant.Secondary, Size = AppButtonSize.Compact,
                VerticalAlignment = VerticalAlignment.Top
            };
            reset.Click += (_, _) => SetCurrentValue(ValueProperty, DefaultValue);
            Grid.SetColumn(reset, ShowNumeric ? 2 : 1);
            row.Children.Add(reset);
        }
        slider.PropertyChanged += (_, e) => {
            if (e.Property == Slider.ValueProperty && !synchronizing) SetCurrentValue(ValueProperty, slider.Value);
        };
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(new AppText {
            Text = !ShowNumeric && Unit.Length > 0 ? $"{Label} · {Unit}" : Label,
            Role = AppTextRole.Caption
        });
        content.Children.Add(row);
        Content = content;
        Synchronize(Value);
        UpdateReadout();
    }

    private void UpdateReadout() {
        if (numeric is null || readout is null) return;
        readout.Text = DisplayText;
        readout.IsVisible = DisplayText is not null;
        numeric.IsVisible = DisplayText is null;
    }

    private void Synchronize(double value) {
        synchronizing = true;
        try {
            slider.Value = value;
            var shown = NumericMaximum is { } extendedMaximum
                ? Math.Clamp(value, Minimum, Math.Max(Maximum, (double)extendedMaximum))
                : SnapToMarks ? slider.Value : Math.Clamp(value, Minimum, Maximum);
            SetCurrentValue(ValueProperty, shown);
            if (numeric is not null)
                numeric.Value = shown >= (double)numeric.Maximum ? numeric.Maximum : (decimal)shown;
            foreach (var preset in presets) preset.Button.Classes.Set("current", preset.Value == shown);
        } finally {
            synchronizing = false;
        }
    }
}
