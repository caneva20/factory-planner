using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace FactoryPlanner.GraphitePreview;

public sealed class NodesWindow : PreviewWindow {
    public NodesWindow() : base("Nodes", "One node component, body and ports together. Actual size, no editor or solver.", BuildSpecimens()) { }

    private static Control BuildSpecimens() {
        var node = new NodeComponent { Name = "PreviewNode" };
        var samples = new ComboBox {
            Name = "NodeSample", ItemsSource = new[] { "Iron gears", "Advanced circuits", "Long names" },
            SelectedIndex = 0, MinWidth = 180
        };
        samples.SelectionChanged += (_, _) => node.Specimen = samples.SelectedIndex switch {
            1 => NodeSpecimen.Circuits, 2 => NodeSpecimen.LongNames, _ => NodeSpecimen.Gears
        };
        var flow = new ComboBox {
            Name = "NodeFlow", ItemsSource = new[] { "Left to right", "Right to left", "Top to bottom", "Bottom to top" },
            SelectedIndex = 0, MinWidth = 160
        };
        flow.SelectionChanged += (_, _) => node.Flow = (NodeFlow)flow.SelectedIndex;
        var selected = new ToggleSwitch { Name = "NodeSelection", OnContent = "Selected", OffContent = "Unselected", IsChecked = false };
        selected.IsCheckedChanged += (_, _) => node.IsSelected = selected.IsChecked == true;
        var toolbar = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var control in new Control[] { Field("Recipe specimen", samples), Field("Flow direction", flow), Field("Selection", selected) }) {
            control.Margin = new Thickness(0, 0, 20, 12);
            toolbar.Children.Add(control);
        }
        var stage = new Border {
            Background = Specimens.Brush("#191D21"), BorderBrush = Specimens.Brush("#47545E"), BorderThickness = new Thickness(1),
            Child = new ScrollViewer {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = new Grid { MinHeight = 440, MinWidth = 560, Children = { node } }
            }
        };
        return Specimens.Stack(toolbar, stage,
            Specimens.Text("225 × 200 body · 100 × 50 side tabs · 75 × 75 top / bottom tabs", "muted"),
            Specimens.Text("Edit the machine count. Enter or blur commits; Escape reverts. Counts and rates are demonstration-only, with no solver attached.", "muted"));
    }

    private static Control Field(string label, Control control) => new StackPanel {
        Spacing = 6, Children = { Specimens.Text(label, "muted", 12), control }
    };
}
