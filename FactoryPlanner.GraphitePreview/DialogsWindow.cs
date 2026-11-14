using Avalonia.Controls;
using Avalonia.LogicalTree;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.GraphitePreview;

public sealed class DialogsWindow : PreviewWindow {
    public DialogsWindow() : base("Dialogs & overlays", "Real preview-only modal windows and a native context menu. No files are saved or deleted.", Build()) {
        var launchers = this.GetLogicalDescendants().OfType<Button>().ToArray();
        launchers.Single(x => Equals(x.Content, "Open plan settings")).Click += async (_, _) =>
            await new PreviewDialog(false).ShowDialog(this);
        launchers.Single(x => Equals(x.Content, "Open forget confirmation")).Click += async (_, _) =>
            await new PreviewDialog(true).ShowDialog(this);
    }

    private static Control Build() {
        var menu = new ContextMenu { Placement = PlacementMode.Bottom };
        menu.Items.Add(new MenuItem { Header = "Rename" });
        menu.Items.Add(new MenuItem { Header = "Duplicate" });
        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = "Forget", Classes = { "danger" } });
        var actions = Specimens.Button("Plan actions ▾", "secondary");
        actions.ContextMenu = menu;
        actions.Click += (_, _) => menu.Open(actions);
        return Specimens.Stack(
            Specimens.Panel("Plan settings", Specimens.Stack(
                Specimens.Text("An editable name, themed rate-unit dropdown and explicit Cancel / Apply actions.", "muted"),
                Specimens.Button("Open plan settings", "primary"))),
            Specimens.Panel("Forget confirmation", Specimens.Stack(
                Specimens.Notice("Files are not deleted", "Forgetting only removes the factory from the recent list.", NoticeSeverity.Warning),
                Specimens.Button("Open forget confirmation", "danger"))),
            Specimens.Panel("Plan actions menu", Specimens.Stack(
                Specimens.Text("Inspect the open menu with pointer and keyboard. Menu entries are inert demo actions.", "muted"), actions)),
            Specimens.Panel("Modal behavior", Specimens.Text(
                "Tab stays inside the modal window. Escape and Cancel dismiss it. Closing returns focus to its owner. Apply and Forget only close their preview.")));
    }
}
