using Avalonia;
using Avalonia.Controls;

namespace FactoryPlanner.UI.Controls;

public partial class MetadataField : UserControl {
    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<MetadataField, string>(nameof(Label), string.Empty);

    public static readonly StyledProperty<string> ValueProperty =
        AvaloniaProperty.Register<MetadataField, string>(nameof(Value), string.Empty);

    public static readonly StyledProperty<bool> IsPrimaryProperty =
        AvaloniaProperty.Register<MetadataField, bool>(nameof(IsPrimary));

    public static readonly StyledProperty<AppTextRole> LabelRoleProperty =
        AvaloniaProperty.Register<MetadataField, AppTextRole>(nameof(LabelRole), AppTextRole.Overline);

    public MetadataField() {
        InitializeComponent();
    }

    public string Label {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Value {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public bool IsPrimary {
        get => GetValue(IsPrimaryProperty);
        set => SetValue(IsPrimaryProperty, value);
    }

    public AppTextRole LabelRole {
        get => GetValue(LabelRoleProperty);
        set => SetValue(LabelRoleProperty, value);
    }
}
