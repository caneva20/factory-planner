using Avalonia;
using Avalonia.Controls;
using System.Windows.Input;

namespace FactoryPlanner.UI.Controls;

public partial class NavigationRailItem : UserControl {
    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<NavigationRailItem, string>(nameof(Label), string.Empty);

    public static readonly StyledProperty<AppIconName> IconProperty =
        AvaloniaProperty.Register<NavigationRailItem, AppIconName>(nameof(Icon));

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

    public AppIconName Icon {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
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
