using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;

namespace FactoryPlanner.GraphitePreview;

public sealed class PreviewDialog : Window {
    public PreviewDialog(bool forget) {
        Title = forget ? "Forget Ironworks?" : "Plan settings";
        Width = 480;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var cancel = Specimens.Button("Cancel", "secondary", Close);
        cancel.IsCancel = true;
        var confirm = Specimens.Button(forget ? "Forget" : "Apply", forget ? "danger" : "primary", Close);
        confirm.IsDefault = true;
        var body = forget
            ? Specimens.Stack(Specimens.Text("Forget Ironworks?", "heading"),
                Specimens.Text("Remove this factory from the recent list? Its folder and all plan files will remain on disk."),
                Specimens.Notice("Preview only", "This confirmation does not change your recent factories or delete files.", "#F0C58C"))
            : Specimens.Stack(
                Specimens.Field("Plan name", new TextBox { Text = "Iron components" }),
                Specimens.Field("Rate unit", Specimens.Choice("Items / minute", "Items / second", "Items / hour")),
                Specimens.Text("Changes apply only to this preview.", "muted"));
        var actions = Specimens.Row(cancel, confirm);
        actions.HorizontalAlignment = HorizontalAlignment.Right;
        body.Children.Add(actions);
        Content = new Border {
            Background = Specimens.Brush("#30383E"), BorderBrush = Specimens.Brush("#67737B"),
            BorderThickness = new Thickness(3), Padding = new Thickness(20), Child = body
        };
        KeyDown += (_, e) => {
            if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        };
    }
}
