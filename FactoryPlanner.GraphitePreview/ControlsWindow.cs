using Avalonia.Controls;
using Avalonia.Layout;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.GraphitePreview;

public sealed class ControlsWindow : PreviewWindow {
    public ControlsWindow() : base("Controls", "Production components and themed native controls. No application settings or files are changed.", Build()) { }

    private static Control Build() {
        var disabled = Specimens.Button("Unavailable");
        disabled.IsEnabled = false;
        var invalid = new TextBox { Text = "", PlaceholderText = "Enter a plan name" };
        invalid.Classes.Add("invalid");
        var fields = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 24 };
        fields.Children.Add(Specimens.Stack(
            Specimens.Field("Plan name", new TextBox { Text = "Iron components" }),
            Specimens.Field("Required value", invalid, "A plan name is required."),
            Specimens.Field("Factory folder", new TextBox { Text = "/factories/ironworks", IsReadOnly = true })));
        var right = Specimens.Stack(
            Specimens.Field("Rate unit", Specimens.Choice("Items / minute", "Items / second", "Items / hour")),
            Specimens.Field("Machine count", new NumericUpDown { Minimum = 1, Maximum = 100, Value = 8, Increment = 1 }),
            Specimens.Field("Game version", new TextBox { Text = "2.0", IsEnabled = false }));
        Grid.SetColumn(right, 1);
        fields.Children.Add(right);

        var segments = new ListBox {
            ItemsSource = new[] { "System", "Light", "Dark" }, SelectedIndex = 2,
            ItemsPanel = new Avalonia.Controls.Templates.FuncTemplate<Panel?>(() =>
                new StackPanel { Orientation = Orientation.Horizontal })
        };
        segments.Classes.Add("segments");

        return Specimens.Stack(
            Specimens.Panel("Actions", Specimens.Stack(
                Specimens.Row(Specimens.Button("Create plan", "primary"), Specimens.Button("Open folder", "secondary"),
                    Specimens.Button("Forget", "danger"), disabled,
                    new AppButton { Content = "Reset zoom", Variant = AppButtonVariant.Ghost }),
                Specimens.Row(Specimens.Button("Compact · 28", "compact"), Specimens.Button("Standard · 36"),
                    Specimens.Button("Large · 40", "large"))), "Hover, press, disable and tab through real controls."),
            Specimens.Panel("Fields & validation", fields, "Open the rate-unit dropdown to inspect its option list."),
            Specimens.Panel("Choices & booleans", Specimens.Stack(segments,
                SwitchRow("Autosave", "Save changed plans automatically.", true),
                SwitchRow("Show grid", "Draw a reference grid behind nodes.", false),
                SwitchRow("Unavailable option", "Disabled boolean state.", true, false))),
            Specimens.Panel("Sliders", Specimens.Stack(
                new ValueSlider { Label = "Zoom", Minimum = 25, Maximum = 200, Value = 100, DefaultValue = 100, Marks = [25, 50, 100, 150, 200], Unit = "%" },
                new ValueSlider { Label = "Pan speed", Minimum = 1, Maximum = 5, Value = 3, DefaultValue = 3, Marks = [1, 2, 3, 4, 5], ShowNumeric = false },
                new ValueSlider { Label = "Volume", Maximum = 100, Value = 75, DefaultValue = 75, Unit = "%" }),
                "Numeric input and snap points are independently optional. Typed values may sit between marks."));
    }

    private static Control SwitchRow(string label, string hint, bool value, bool enabled = true) {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 24 };
        row.Children.Add(Specimens.Stack(Specimens.Text(label), Specimens.Text(hint, "muted")));
        var toggle = new ToggleSwitch { IsChecked = value, IsEnabled = enabled, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(toggle, 1);
        row.Children.Add(toggle);
        var surface = Specimens.Surface("Content");
        surface.Padding = new Avalonia.Thickness(12);
        surface.Child = row;
        return surface;
    }
}
