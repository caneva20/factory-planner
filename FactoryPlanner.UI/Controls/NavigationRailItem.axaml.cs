using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using System.Windows.Input;

namespace FactoryPlanner.UI.Controls;

public partial class NavigationRailItem : UserControl {
    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<NavigationRailItem, string>(nameof(Label), string.Empty);

    public static readonly StyledProperty<Geometry?> IconDataProperty =
        AvaloniaProperty.Register<NavigationRailItem, Geometry?>(nameof(IconData));

    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<NavigationRailItem, bool>(nameof(IsActive));

    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<NavigationRailItem, ICommand?>(nameof(Command));

    public NavigationRailItem() {
        InitializeComponent();
    }

    public string Label {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public Geometry? IconData {
        get => GetValue(IconDataProperty);
        set => SetValue(IconDataProperty, value);
    }

    public bool IsActive {
        get => GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public ICommand? Command {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }
}
