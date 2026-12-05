using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.GraphitePreview;

public sealed class ContainersWindow : PreviewWindow {
    public ContainersWindow() : base("Containers & lists", "Approved component-reference panels, plan rows, metadata and feedback. No workspace data is loaded.", Build()) { }

    private static Control Build() {
        var list = new ListBox { Padding = new Thickness(6) };
        list.Bind(BackgroundProperty, new DynamicResourceExtension("GraphiteRecessBrush"));
        list.Items.Add(Plan("Iron components", "12 nodes · edited just now", "Saved", "Success"));
        list.Items.Add(Plan("Oil processing", "28 nodes · unsaved changes", "Modified", "Amber"));
        list.Items.Add(Plan("New plan", "0 nodes · not saved yet", "Draft", "Muted"));
        list.Items.Add(Plan("Legacy smelting", "Missing game definitions", "Unavailable", "Error"));
        list.SelectedIndex = 0;

        return Specimens.Stack(
            Specimens.Panel("Plans", Specimens.Stack(
                Specimens.Row(Specimens.Button("New plan", "primary"), Specimens.Button("Open selected", "secondary")), list),
                "Select a row with the mouse or keyboard. Selection and keyboard focus are separate states."),
            Specimens.Panel("Feedback", Specimens.Stack(
                Specimens.Notice("Ready to plan", "Definitions are available locally. This preview does not access the network.", NoticeSeverity.Information),
                Specimens.Notice("Plan saved", "All changes have been written to the factory folder.", NoticeSeverity.Success),
                Specimens.Notice("Definitions changed", "Review affected recipes before continuing.", NoticeSeverity.Warning),
                Specimens.Notice("Could not open plan", "The required game definitions are unavailable.", NoticeSeverity.Error),
                new InlineNotice { Message = "Definitions are available locally.", Severity = NoticeSeverity.Information },
                new InlineNotice { Message = "All changes have been written to the factory folder.", Severity = NoticeSeverity.Success },
                new InlineNotice { Message = "Review affected recipes before continuing.", Severity = NoticeSeverity.Warning },
                new InlineNotice { Message = "The required game definitions are unavailable.", Severity = NoticeSeverity.Error },
                new InlineNotice {
                    Message = "A newer version is ready to install.", Severity = NoticeSeverity.Information,
                    ActionText = "Install", SecondaryActionText = "Later"
                })),
            Specimens.Panel("Empty state", Specimens.Stack(
                new EmptyState {
                    Title = "No plans yet",
                    Description = "Create a plan to start connecting recipes and production lines."
                },
                Specimens.Button("Create first plan", "primary"))));
    }

    private static ListBoxItem Plan(string title, string detail, string state, string color) {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 24 };
        row.Children.Add(Specimens.Stack(Specimens.Text(title), Specimens.Text(detail, "muted")));
        var status = new AppText { Text = state, Role = AppTextRole.Caption };
        status.Bind(ForegroundProperty, new DynamicResourceExtension("Graphite" + color + "Brush"));
        var badge = Specimens.Surface("Field");
        badge.Padding = new Thickness(8, 4);
        badge.VerticalAlignment = VerticalAlignment.Center;
        badge.Child = status;
        Grid.SetColumn(badge, 1);
        row.Children.Add(badge);
        return new ListBoxItem { Content = row, MinHeight = 60, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    }
}
