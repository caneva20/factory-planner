using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace FactoryPlanner.UI.Views;

public partial class NodePortView : UserControl {
    public static readonly StyledProperty<SolidColorBrush> BackgroundColorProperty =
        AvaloniaProperty.Register<NodePortView, SolidColorBrush>(nameof(BackgroundColor));

    public SolidColorBrush BackgroundColor
    {
        get => GetValue(BackgroundColorProperty);
        set => SetValue(BackgroundColorProperty, value);
    }

    public NodePortView() {
        InitializeComponent();
    }
}