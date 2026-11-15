using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using System;

namespace FactoryPlanner.UI.Controls;

public sealed class IconButton : Button {
    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<IconButton, string>(nameof(Label), string.Empty);

    public static readonly StyledProperty<AppIconName> IconProperty =
        AvaloniaProperty.Register<IconButton, AppIconName>(nameof(Icon));

    public static readonly StyledProperty<double> IconSizeProperty =
        AvaloniaProperty.Register<IconButton, double>(nameof(IconSize), 14);

    public IconButton() {
        Classes.Add("icon-button");
    }

    protected override Type StyleKeyOverride => typeof(Button);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);

        if (change.Property == IconProperty) {
            Content = Icon == AppIconName.None ? null : CreateIcon();
        }

        if (change.Property == LabelProperty) {
            AutomationProperties.SetName(this, Label);
            ToolTip.SetTip(this, Label);
        }
    }

    public AppIconName Icon {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public double IconSize {
        get => GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    public string Label {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    private AppIcon CreateIcon() {
        var icon = new AppIcon { Icon = Icon };
        icon.Bind(WidthProperty, this.GetObservable(IconSizeProperty));
        icon.Bind(HeightProperty, this.GetObservable(IconSizeProperty));
        icon.Bind(ForegroundProperty, this.GetObservable(ForegroundProperty));
        return icon;
    }
}
