using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace FactoryPlanner.UI.Controls;

public partial class SectionHeader : UserControl {
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<SectionHeader, string>(nameof(Title), string.Empty);

    public static readonly StyledProperty<object?> ActionContentProperty =
        AvaloniaProperty.Register<SectionHeader, object?>(nameof(ActionContent));

    public static readonly StyledProperty<AppIconName> IconProperty =
        AvaloniaProperty.Register<SectionHeader, AppIconName>(nameof(Icon));

    public static readonly StyledProperty<bool> IsCompactProperty =
        AvaloniaProperty.Register<SectionHeader, bool>(nameof(IsCompact));

    public SectionHeader() {
        InitializeComponent();
    }

    public string Title {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public object? ActionContent {
        get => GetValue(ActionContentProperty);
        set => SetValue(ActionContentProperty, value);
    }

    public AppIconName Icon {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public bool IsCompact {
        get => GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property == IconProperty) {
            PseudoClasses.Set(":has-icon", Icon != AppIconName.None);
        }
    }

    private void InitializeComponent() {
        AvaloniaXamlLoader.Load(this);
    }
}
