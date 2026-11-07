using Avalonia;
using Avalonia.Controls;
using System;

namespace FactoryPlanner.UI.Controls;

public sealed class HomeActionButton : Button {
    public static readonly StyledProperty<AppIconName> IconProperty =
        HomeActionContent.IconProperty.AddOwner<HomeActionButton>();

    public static readonly StyledProperty<string> TitleProperty =
        HomeActionContent.TitleProperty.AddOwner<HomeActionButton>();

    public static readonly StyledProperty<string> SubtitleProperty =
        HomeActionContent.SubtitleProperty.AddOwner<HomeActionButton>();

    public static readonly StyledProperty<string> ShortcutProperty =
        HomeActionContent.ShortcutProperty.AddOwner<HomeActionButton>();

    public static readonly StyledProperty<bool> IsPrimaryProperty =
        HomeActionContent.IsPrimaryProperty.AddOwner<HomeActionButton>();

    public HomeActionButton() {
        Classes.Add("home-action");
        Content = new HomeActionContent {
            [!HomeActionContent.IconProperty] = this[!IconProperty],
            [!HomeActionContent.TitleProperty] = this[!TitleProperty],
            [!HomeActionContent.SubtitleProperty] = this[!SubtitleProperty],
            [!HomeActionContent.ShortcutProperty] = this[!ShortcutProperty],
            [!HomeActionContent.IsPrimaryProperty] = this[!IsPrimaryProperty]
        };
        UpdatePseudoClasses();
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

    protected override Type StyleKeyOverride => typeof(Button);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);

        if (change.Property == IsPrimaryProperty) {
            UpdatePseudoClasses();
        }
    }

    private void UpdatePseudoClasses() {
        PseudoClasses.Set(":primary", IsPrimary);
        PseudoClasses.Set(":secondary", !IsPrimary);
    }
}
