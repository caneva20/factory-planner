using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using System;

namespace FactoryPlanner.UI.Controls;

public enum AppIconName {
    None,
    CreateFolder,
    OpenFolder
}

public class AppIcon : PathIcon {
    private static readonly Geometry CreateFolderGeometry = StreamGeometry.Parse(
        "M3,6 L10,6 L12,8 L21,8 L21,19 L3,19 Z M7,3 L13,3 L15,6 L7,6 Z M11,11 L13,11 L13,14 L16,14 L16,16 L13,16 L13,19 L11,19 L11,16 L8,16 L8,14 L11,14 Z"
    );

    private static readonly Geometry OpenFolderGeometry = StreamGeometry.Parse(
        "M3,6 L10,6 L12,8 L21,8 L21,19 L3,19 Z M5,10 L19,10 L17,17 L5,17 Z"
    );

    public static readonly StyledProperty<AppIconName> IconProperty =
        AvaloniaProperty.Register<AppIcon, AppIconName>(nameof(Icon));

    public AppIconName Icon {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(PathIcon);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);

        if (change.Property == IconProperty) {
            Data = Icon switch {
                AppIconName.CreateFolder => CreateFolderGeometry,
                AppIconName.OpenFolder => OpenFolderGeometry,
                _ => null
            };
        }
    }
}
