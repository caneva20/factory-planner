using Avalonia.Controls;

namespace FactoryPlanner.UI.Controls;

public class DialogActions : StackPanel {
    public DialogActions() {
        Orientation = Avalonia.Layout.Orientation.Horizontal;
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right;
        Spacing = 8;
    }
}
