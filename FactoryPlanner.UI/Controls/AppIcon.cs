using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using System;

namespace FactoryPlanner.UI.Controls;

public enum AppIconName {
    None,
    CreateFolder,
    OpenFolder,
    Home,
    Recent,
    Close,
    Plans,
    Trash,
    FactorySettings,
    PlanSettings,
    Plan,
    Add,
    Edit,
    Minus,
    Fit,
    Grid,
    External,
    Alert,
    Search,
    Play,
    Brand,
    Information,
    Success,
    Error,
    CollapseSidebar,
    ChevronRight,
    ChevronLeft,
    Games,
    Download,
    More,
    Factory,
    Target,
    Supply,
    Surplus,
    Output
}

public class AppIcon : PathIcon {
    private static readonly Geometry TargetGeometry = StreamGeometry.Parse(
        "F0 M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 Z M12,5 A7,7 0 1 1 12,19 A7,7 0 1 1 12,5 Z M12,8 A4,4 0 1 0 12,16 A4,4 0 1 0 12,8 Z M12,10 A2,2 0 1 1 12,14 A2,2 0 1 1 12,10 Z M11,1 L13,1 L13,6 L11,6 Z M11,18 L13,18 L13,23 L11,23 Z M1,11 L6,11 L6,13 L1,13 Z M18,11 L23,11 L23,13 L18,13 Z"
    );
    private static readonly Geometry SupplyGeometry = StreamGeometry.Parse(
        "M14,3 L21,3 L21,21 L14,21 L14,19 L19,19 L19,5 L14,5 Z M3,11 L12.6,11 L9.6,8 L11,6.6 L16.4,12 L11,17.4 L9.6,16 L12.6,13 L3,13 Z"
    );
    private static readonly Geometry SurplusGeometry = StreamGeometry.Parse(
        "F0 M12,2 L22,6.5 L22,17.5 L12,22 L2,17.5 L2,6.5 Z M4,8.5 L4,16.2 L11,19.4 L11,11.7 Z M13,11.7 L13,19.4 L20,16.2 L20,8.5 Z M5.4,7 L12,10 L18.6,7 L12,4 Z M15,13 L19,13 L19,15 L15,15 Z"
    );
    private static readonly Geometry OutputGeometry = StreamGeometry.Parse(
        "M3,3 L5,3 L5,19 L21,19 L21,21 L3,21 Z M7.3,14.3 L13,8.6 L16.7,11.4 L19.4,6 L16,6 L16,4 L23,4 L23,11 L21,11 L21,7.2 L17.4,14.5 L13.2,11.3 L8.7,15.7 Z"
    );
    private static readonly Geometry CollapseSidebarGeometry = StreamGeometry.Parse(
        "F0 M3,3 L21,3 L21,21 L3,21 Z M5,5 L5,19 L8,19 L8,5 Z M10,5 L10,19 L19,19 L19,5 Z M16,7 L17.5,8.5 L14,12 L17.5,15.5 L16,17 L11,12 Z"
    );
    private static readonly Geometry ChevronRightGeometry = StreamGeometry.Parse(
        "M8,4 L16,12 L8,20 L6.5,18.5 L13,12 L6.5,5.5 Z"
    );
    private static readonly Geometry ChevronLeftGeometry = StreamGeometry.Parse(
        "M16,4 L8,12 L16,20 L17.5,18.5 L11,12 L17.5,5.5 Z"
    );
    private static readonly Geometry GamesGeometry = StreamGeometry.Parse(
        "F0 M3,3 L11,3 L11,11 L3,11 Z M5,5 L5,9 L9,9 L9,5 Z M13,3 L21,3 L21,11 L13,11 Z M15,5 L15,9 L19,9 L19,5 Z M3,13 L11,13 L11,21 L3,21 Z M5,15 L5,19 L9,19 L9,15 Z M16,13 L18,13 L18,16 L21,16 L21,18 L18,18 L18,21 L16,21 L16,18 L13,18 L13,16 L16,16 Z"
    );
    private static readonly Geometry DownloadGeometry = StreamGeometry.Parse(
        "M11,3 L13,3 L13,13.6 L16.6,10 L18,11.4 L12,17.4 L6,11.4 L7.4,10 L11,13.6 Z M4,19 L20,19 L20,21 L4,21 Z"
    );
    private static readonly Geometry MoreGeometry = StreamGeometry.Parse(
        "M3.4,12 A1.6,1.6 0 1 0 6.6,12 A1.6,1.6 0 1 0 3.4,12 Z M10.4,12 A1.6,1.6 0 1 0 13.6,12 A1.6,1.6 0 1 0 10.4,12 Z M17.4,12 A1.6,1.6 0 1 0 20.6,12 A1.6,1.6 0 1 0 17.4,12 Z"
    );
    private static readonly Geometry AddGeometry = StreamGeometry.Parse(
        "M11,4 L13,4 L13,11 L20,11 L20,13 L13,13 L13,20 L11,20 L11,13 L4,13 L4,11 L11,11 Z"
    );

    private static readonly Geometry EditGeometry = StreamGeometry.Parse(
        "M4,20 L4,16 L15,5 L19,9 L8,20 Z M16.4,3.6 L17.8,2.2 L21.8,6.2 L20.4,7.6 Z"
    );

    private static readonly Geometry MinusGeometry = StreamGeometry.Parse(
        "M4,11 L20,11 L20,13 L4,13 Z"
    );

    private static readonly Geometry FitGeometry = StreamGeometry.Parse(
        "M4,4 L10,4 L10,6 L6,6 L6,10 L4,10 Z M14,4 L20,4 L20,10 L18,10 L18,6 L14,6 Z M4,14 L6,14 L6,18 L10,18 L10,20 L4,20 Z M20,14 L20,20 L14,20 L14,18 L18,18 L18,14 Z"
    );

    private static readonly Geometry GridGeometry = StreamGeometry.Parse(
        "F0 M3,3 L21,3 L21,21 L3,21 Z M5,5 L5,19 L19,19 L19,5 Z M11,5 L13,5 L13,19 L11,19 Z M5,11 L11,11 L11,13 L5,13 Z M13,11 L19,11 L19,13 L13,13 Z"
    );

    private static readonly Geometry CreateFolderGeometry = StreamGeometry.Parse(
        "M3,6 L10,6 L12,8 L21,8 L21,19 L3,19 Z M7,3 L13,3 L15,6 L7,6 Z M11,11 L13,11 L13,14 L16,14 L16,16 L13,16 L13,19 L11,19 L11,16 L8,16 L8,14 L11,14 Z"
    );

    private static readonly Geometry OpenFolderGeometry = StreamGeometry.Parse(
        "M3,6 L10,6 L12,8 L21,8 L21,19 L3,19 Z M5,10 L19,10 L17,17 L5,17 Z"
    );

    private static readonly Geometry HomeGeometry = StreamGeometry.Parse(
        "M3,10 L12,3 L21,10 L19,10 L19,20 L14,20 L14,14 L10,14 L10,20 L5,20 L5,10 Z"
    );

    private static readonly Geometry RecentGeometry = StreamGeometry.Parse(
        "F0 M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M12,4 A8,8 0 1 1 12,20 A8,8 0 1 1 12,4 Z M11,6 L13,6 L13,11.4 L16.8,13.6 L15.8,15.3 L11,12.5 Z"
    );

    private static readonly Geometry CloseGeometry = StreamGeometry.Parse(
        "M2,1 L5,4 L8,1 L9,2 L6,5 L9,8 L8,9 L5,6 L2,9 L1,8 L4,5 L1,2 Z"
    );

    private static readonly Geometry PlansGeometry = StreamGeometry.Parse(
        "M3,4 L9,2 L15,4 L21,2 L21,19 L15,21 L9,19 L3,21 Z M8,4 L10,4 L10,18 L8,18 Z M14,5 L16,5 L16,20 L14,20 Z"
    );

    private static readonly Geometry TrashGeometry = StreamGeometry.Parse(
        "M7,3 L17,3 L18,6 L22,6 L22,8 L2,8 L2,6 L6,6 Z M5,9 L19,9 L18,21 L6,21 Z M9,11 L11,11 L11,18 L9,18 Z M13,11 L15,11 L15,18 L13,18 Z"
    );

    private static readonly Geometry FactorySettingsGeometry = StreamGeometry.Parse(
        "M3,5 L10,5 L10,3 L14,3 L14,5 L21,5 L21,7 L14,7 L14,9 L10,9 L10,7 L3,7 Z M3,11 L6,11 L6,9 L10,9 L10,11 L21,11 L21,13 L10,13 L10,15 L6,15 L6,13 L3,13 Z M3,17 L14,17 L14,15 L18,15 L18,17 L21,17 L21,19 L18,19 L18,21 L14,21 L14,19 L3,19 Z"
    );

    private static readonly Geometry FactoryGeometry = StreamGeometry.Parse(
        "F0 M3,21 L3,10 L9,14 L9,8 L15,12 L15,3 L19,3 L19,21 Z M5,19 L17,19 L17,5 L16,5 L16,14 L11,10.7 L11,17.7 L5,13.7 Z M6,16 L8,16 L8,18 L6,18 Z M11,16 L13,16 L13,18 L11,18 Z M15,16 L17,16 L17,18 L15,18 Z"
    );

    private static readonly Geometry PlanSettingsGeometry = StreamGeometry.Parse(
        "M4,3 L17,3 L21,7 L21,21 L4,21 Z M16,4 L16,8 L20,8 Z M8,11 L17,11 L17,13 L8,13 Z M8,16 L17,16 L17,18 L8,18 Z"
    );

    private static readonly Geometry PlanGeometry = StreamGeometry.Parse(
        "M5,4 L9,4 L9,8 L5,8 Z M15,2 L19,2 L19,6 L15,6 Z M15,16 L19,16 L19,20 L15,20 Z M8,6 L13,4 L14,6 L10,8 L10,14 L14,17 L13,19 L8,16 Z"
    );

    private static readonly Geometry ExternalGeometry = StreamGeometry.Parse(
        "M14,3 L21,3 L21,10 L19,10 L19,6.4 L11.7,13.7 L10.3,12.3 L17.6,5 L14,5 Z M5,6 L11,6 L11,8 L7,8 L7,17 L16,17 L16,13 L18,13 L18,19 L5,19 Z"
    );

    private static readonly Geometry AlertGeometry = StreamGeometry.Parse(
        "F0 M12,3 L22,20 L2,20 Z M11,9 L13,9 L13,14 L11,14 Z M11,16 L13,16 L13,18 L11,18 Z"
    );

    private static readonly Geometry InformationGeometry = StreamGeometry.Parse(
        "F0 M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M12,4 A8,8 0 1 1 12,20 A8,8 0 1 1 12,4 Z M11,6 L13,6 L13,8 L11,8 Z M11,10 L13,10 L13,18 L11,18 Z"
    );

    private static readonly Geometry SuccessGeometry = StreamGeometry.Parse(
        "F0 M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M12,4 A8,8 0 1 1 12,20 A8,8 0 1 1 12,4 Z M7,12 L8.4,10.6 L10.5,12.7 L15.6,7.6 L17,9 L10.5,15.5 Z"
    );

    private static readonly Geometry ErrorGeometry = StreamGeometry.Parse(
        "F0 M8,2 L16,2 L22,8 L22,16 L16,22 L8,22 L2,16 L2,8 Z M11,6 L13,6 L13,14 L11,14 Z M11,16 L13,16 L13,18 L11,18 Z"
    );

    private static readonly Geometry BrandGeometry = StreamGeometry.Parse(
        "F0 M2,3 L10,3 L10,10 L2,10 Z M4,5 L8,5 L8,8 L4,8 Z M14,14 L22,14 L22,21 L14,21 Z M16,16 L20,16 L20,19 L16,19 Z M9,9.2 L11,9.2 L11,15 L14,15 L14,17 L9,17 Z"
    );

    private static readonly Geometry PlayGeometry = StreamGeometry.Parse(
        "F0 M7,4 L19,12 L7,20 Z M9.5,8.2 L9.5,15.8 L15.2,12 Z"
    );

    private static readonly Geometry SearchGeometry = StreamGeometry.Parse(
        "F0 M10,3 A7,7 0 1 0 10,17 A7,7 0 1 0 10,3 Z M10,5 A5,5 0 1 1 10,15 A5,5 0 1 1 10,5 Z M15,16.4 L16.4,15 L21,19.6 L19.6,21 Z"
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
                AppIconName.Add => AddGeometry,
                AppIconName.Edit => EditGeometry,
                AppIconName.CollapseSidebar => CollapseSidebarGeometry,
                AppIconName.ChevronRight => ChevronRightGeometry,
                AppIconName.ChevronLeft => ChevronLeftGeometry,
                AppIconName.Games => GamesGeometry,
                AppIconName.Download => DownloadGeometry,
                AppIconName.More => MoreGeometry,
                AppIconName.Minus => MinusGeometry,
                AppIconName.Fit => FitGeometry,
                AppIconName.Grid => GridGeometry,
                AppIconName.CreateFolder => CreateFolderGeometry,
                AppIconName.OpenFolder => OpenFolderGeometry,
                AppIconName.Home => HomeGeometry,
                AppIconName.Recent => RecentGeometry,
                AppIconName.Close => CloseGeometry,
                AppIconName.Plans => PlansGeometry,
                AppIconName.Trash => TrashGeometry,
                AppIconName.FactorySettings => FactorySettingsGeometry,
                AppIconName.Factory => FactoryGeometry,
                AppIconName.Target => TargetGeometry,
                AppIconName.Supply => SupplyGeometry,
                AppIconName.Surplus => SurplusGeometry,
                AppIconName.Output => OutputGeometry,
                AppIconName.PlanSettings => PlanSettingsGeometry,
                AppIconName.Plan => PlanGeometry,
                AppIconName.External => ExternalGeometry,
                AppIconName.Alert => AlertGeometry,
                AppIconName.Information => InformationGeometry,
                AppIconName.Success => SuccessGeometry,
                AppIconName.Error => ErrorGeometry,
                AppIconName.Search => SearchGeometry,
                AppIconName.Play => PlayGeometry,
                AppIconName.Brand => BrandGeometry,
                _ => null
            };
        }
    }
}
