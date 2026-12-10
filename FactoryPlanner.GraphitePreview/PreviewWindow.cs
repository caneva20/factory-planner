using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace FactoryPlanner.GraphitePreview;

public abstract class PreviewWindow : Window {
    protected PreviewWindow(string section, string subtitle, Control specimens) {
        Title = $"Graphite preview · {section}";
        Width = 1000;
        Height = 860;
        MinWidth = 640;
        MinHeight = 480;
        var header = Specimens.Stack(
            Specimens.Text($"Graphite / {section}", "title"),
            Specimens.Text(subtitle, "muted"),
            Specimens.Row(
                Navigation("Controls", () => new ControlsWindow()),
                Navigation("Field studies", () => new FieldStudiesWindow()),
                Navigation("Nodes", () => new NodesWindow()),
                Navigation("Recipe node", () => new RecipeStudyWindow()),
                Navigation("Machine setup", () => new MachineSetupWindow()),
                Navigation("Endpoints", () => new EndpointsWindow()),
                Navigation("Power", () => new PowerWindow()),
                Navigation("Containers & lists", () => new ContainersWindow()),
                Navigation("Dialogs & overlays", () => new DialogsWindow())));
        header.Margin = new Thickness(24, 20, 24, 8);
        var layout = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        layout.Children.Add(header);
        specimens.Margin = new Thickness(24, 8, 24, 24);
        layout.Children.Add(new ScrollViewer {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = specimens
        });
        Content = layout;
    }

    private Button Navigation(string title, Func<PreviewWindow> create) =>
        Specimens.Button(title, "secondary compact", () => {
            var existing = OwnedWindows.OfType<PreviewWindow>().FirstOrDefault(x => x.Title == $"Graphite preview · {title}");
            if (existing is not null) existing.Activate();
            else create().Show(this);
        });
}
