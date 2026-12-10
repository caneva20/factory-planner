using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace FactoryPlanner.GraphitePreview;

public sealed partial class NodeComponent {
    private static Grid PowerPortContent(NodePortSpecimen port, Geometry icon) {
        var rate = PortRate(port);
        rate.FontSize = 12;
        var content = new StackPanel {
            Orientation = Orientation.Horizontal, Spacing = 4,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Children = {
                new PathIcon { Data = icon, Width = 14, Height = 14, Foreground = Brush("TextBrush") },
                rate
            }
        };
        AutomationProperties.SetName(content, $"{port.Name}: {port.Rate}");
        return new Grid {
            Background = Brush("RecessBrush"),
            Children = {
                new Border { Background = Specimens.Brush(port.Color), Opacity = 0.22, IsHitTestVisible = false },
                content
            }
        };
    }
}
