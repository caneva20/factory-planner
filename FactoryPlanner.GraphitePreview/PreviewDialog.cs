using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.GraphitePreview;

public sealed class PreviewDialog : DialogWindow {
    public PreviewDialog(bool forget) : this(forget, forget
        ? Specimens.Stack(Specimens.Text("Forget Ironworks?", "heading"),
            Specimens.Text("Remove this factory from the recent list? Its folder and all plan files will remain on disk."),
            Specimens.Notice("Preview only", "This confirmation does not change your recent factories or delete files.", NoticeSeverity.Warning))
        : Specimens.Stack(
            Specimens.Field("Plan name", new TextBox { Text = "Iron components" }),
            Specimens.Field("Rate unit", Specimens.Choice("Items / minute", "Items / second", "Items / hour")),
            Specimens.Text("Changes apply only to this preview.", "muted"))) { }

    internal PreviewDialog(Control body) : this(false, body) { }

    private PreviewDialog(bool forget, Control body) {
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
        var actions = new DialogActions();
        actions.Children.Add(cancel);
        actions.Children.Add(confirm);
        var dialogBody = new DialogBody { Margin = new Thickness(20), Spacing = 12 };
        dialogBody.Children.Add(body);
        dialogBody.Children.Add(actions);
        var frame = Specimens.Surface("Housing", "Steel");
        frame.BorderThickness = new Thickness(3);
        frame.Child = dialogBody;
        Content = frame;
        KeyDown += (_, e) => {
            if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        };
    }
}
