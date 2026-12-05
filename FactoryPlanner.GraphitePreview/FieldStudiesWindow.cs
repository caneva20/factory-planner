using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.GraphitePreview;

public sealed class FieldStudiesWindow : PreviewWindow {
    public FieldStudiesWindow() : this(Specimens.Button("Open rate dialog", "secondary")) { }

    private FieldStudiesWindow(AppButton openDialog)
        : base("Field studies", "Text, selection, and numeric inputs", Build(openDialog)) {
        openDialog.Click += async (_, _) => {
            var dialog = new PreviewDialog(Specimens.Stack(
                Field("Rate unit", Rates()),
                Field("Plan name", new TextBox { Text = "Circuit production" }),
                Field("Machine count", new NumericUpDown { Minimum = 1, Maximum = 100, Value = 8, Increment = 1 })));
            await dialog.ShowDialog(this);
        };
    }

    private static Control Build(AppButton openDialog) {
        var panels = new WrapPanel { ItemSpacing = 12, LineSpacing = 12 };
        panels.Children.Add(BuildRecessed());
        panels.Children.Add(BuildContext(openDialog));
        return panels;
    }

    private static Border BuildRecessed() {
        var planName = new TextBox { Text = "Circuit production" };
        var machineCount = new NumericUpDown { Minimum = 1, Maximum = 100, Value = 8, Increment = 1 };
        var game = Specimens.Choice("Factorio");
        game.IsEnabled = false;
        var version = new TextBox { Text = "2.0", IsEnabled = false };

        return StudyPanel("Recessed", Specimens.Stack(
            Field("Plan name", planName),
            Field("Rate unit", Rates()),
            Field("Machine count", machineCount),
            Pair(Field("Game", game), Field("Version", version))));
    }

    private static Border BuildContext(AppButton openDialog) {
        var search = new TextBox { PlaceholderText = "Search recipes" };
        var machine = Specimens.Choice("All machines", "Assembler 2", "Assembler 3");
        var interval = new NumericUpDown {
            Minimum = 1, Maximum = 60, Value = 5, Increment = 1, ShowButtonSpinner = false,
        };
        var factoryName = new TextBox();
        var requiredName = Field("Factory name", factoryName);
        requiredName.ValidationMessage = "Enter a name.";
        factoryName.Classes.Add("invalid");
        factoryName.TextChanged += (_, _) => {
            var invalid = string.IsNullOrWhiteSpace(factoryName.Text);
            factoryName.Classes.Set("invalid", invalid);
            requiredName.ValidationMessage = invalid ? "Enter a name." : "";
        };

        return StudyPanel("Recessed in context", Specimens.Stack(
            Pair(Field("Recipe search", search), Field("Machine filter", machine)),
            requiredName,
            Field("Autosave interval (minutes)", interval),
            Specimens.Row(openDialog)));
    }

    private static Border StudyPanel(string title, Control body) {
        var panel = Specimens.Panel(title, body);
        panel.Width = 440;
        panel.HorizontalAlignment = HorizontalAlignment.Left;
        panel.VerticalAlignment = VerticalAlignment.Top;
        return panel;
    }

    private static Grid Pair(Control first, Control second) {
        Grid.SetColumn(second, 1);
        return new Grid {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 12,
            Children = { first, second },
        };
    }

    private static FormField Field(string label, Control input) {
        AutomationProperties.SetName(input, label);
        input.Classes.Add("field-control");
        return Specimens.Field(label, input);
    }

    private static ComboBox Rates() {
        ComboBoxItem[] options = [
            new ComboBoxItem { Content = "Items / minute" },
            new ComboBoxItem { Content = "Items / second" },
            new ComboBoxItem { Content = "Items / hour" },
            new ComboBoxItem { Content = "Items / shift", IsEnabled = false },
        ];
        return new ComboBox {
            ItemsSource = options,
            SelectedIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
    }
}
