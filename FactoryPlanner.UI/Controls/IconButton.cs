using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using System;

namespace FactoryPlanner.UI.Controls;

public sealed class IconButton : Button {
    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<IconButton, string>(nameof(Label), string.Empty);

    public IconButton() {
        Classes.Add("icon-button");
    }

    protected override Type StyleKeyOverride => typeof(Button);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);

        if (change.Property == LabelProperty) {
            AutomationProperties.SetName(this, Label);
            ToolTip.SetTip(this, Label);
        }
    }

    public string Label {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }
}
