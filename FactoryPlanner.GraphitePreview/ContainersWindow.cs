using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace FactoryPlanner.GraphitePreview;

public sealed class ContainersWindow : PreviewWindow {
    public ContainersWindow() : base("Containers & lists", "Approved component-reference panels, plan rows, metadata and feedback. No workspace data is loaded.", Build()) { }

    private static Control Build() {
        var list = new ListBox { Background = Specimens.Brush("#20282E"), Padding = new Thickness(6) };
        list.Items.Add(Plan("Iron components", "12 nodes · edited just now", "Saved", "#C4D6AE"));
        list.Items.Add(Plan("Oil processing", "28 nodes · unsaved changes", "Modified", "#E2BC77"));
        list.Items.Add(Plan("New plan", "0 nodes · not saved yet", "Draft", "#BAC3C9"));
        list.Items.Add(Plan("Legacy smelting", "Missing game definitions", "Unavailable", "#FFC0AC"));
        list.SelectedIndex = 0;

        return Specimens.Stack(
            Specimens.Panel("Plans", Specimens.Stack(
                Specimens.Row(Specimens.Button("New plan", "primary"), Specimens.Button("Open selected", "secondary")), list),
                "Select a row with the mouse or keyboard. Selection and keyboard focus are separate states."),
            Specimens.Panel("Feedback", Specimens.Stack(
                Specimens.Notice("Ready to plan", "Definitions are available locally. This preview does not access the network.", "#BAC3C9"),
                Specimens.Notice("Plan saved", "All changes have been written to the factory folder.", "#C4D6AE"),
                Specimens.Notice("Definitions changed", "Review affected recipes before continuing.", "#F0C58C"),
                Specimens.Notice("Could not open plan", "The required game definitions are unavailable.", "#FFC0AC"))),
            Specimens.Panel("Empty state", new Border {
                Background = Specimens.Brush("#20282E"), Padding = new Thickness(32),
                Child = Specimens.Stack(Specimens.Text("No plans yet", "heading"),
                    Specimens.Text("Create a plan to start connecting recipes and production lines.", "muted"),
                    Specimens.Button("Create first plan", "primary"))
            }));
    }

    private static ListBoxItem Plan(string title, string detail, string state, string color) {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 24 };
        row.Children.Add(Specimens.Stack(Specimens.Text(title), Specimens.Text(detail, "muted")));
        var badge = new Border {
            Background = Specimens.Brush("#182127"), Padding = new Thickness(8, 4),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = state, Foreground = Specimens.Brush(color), FontSize = 11 }
        };
        Grid.SetColumn(badge, 1);
        row.Children.Add(badge);
        return new ListBoxItem { Content = row, MinHeight = 60, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    }
}
