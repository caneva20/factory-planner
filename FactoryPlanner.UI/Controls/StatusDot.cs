using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using System;

namespace FactoryPlanner.UI.Controls;

public class StatusDot : Border {
    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<StatusDot, string>(nameof(Label), string.Empty);

    public StatusDot() {
        Width = 6;
        Height = 6;
        Margin = new Thickness(4, 0);
        CornerRadius = new CornerRadius(3);
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
    }

    public string Label {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(Border);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);

        if (change.Property == LabelProperty) {
            AutomationProperties.SetName(this, Label);
            ToolTip.SetTip(this, Label);
        }
    }
}
