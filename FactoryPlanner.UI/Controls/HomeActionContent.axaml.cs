using Avalonia;
using Avalonia.Controls;

namespace FactoryPlanner.UI.Controls;

public partial class HomeActionContent : UserControl {
    public static readonly StyledProperty<AppIconName> IconProperty =
        AvaloniaProperty.Register<HomeActionContent, AppIconName>(nameof(Icon));

    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<HomeActionContent, string>(nameof(Title), string.Empty);

    public static readonly StyledProperty<string> SubtitleProperty =
        AvaloniaProperty.Register<HomeActionContent, string>(nameof(Subtitle), string.Empty);

    public static readonly StyledProperty<string> ShortcutProperty =
        AvaloniaProperty.Register<HomeActionContent, string>(nameof(Shortcut), string.Empty);

    public static readonly StyledProperty<bool> IsPrimaryProperty =
        AvaloniaProperty.Register<HomeActionContent, bool>(nameof(IsPrimary));

    public HomeActionContent() {
        InitializeComponent();
    }

    public AppIconName Icon {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public string Title {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Subtitle {
        get => GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public string Shortcut {
        get => GetValue(ShortcutProperty);
        set => SetValue(ShortcutProperty, value);
    }

    public bool IsPrimary {
        get => GetValue(IsPrimaryProperty);
        set => SetValue(IsPrimaryProperty, value);
    }
}
