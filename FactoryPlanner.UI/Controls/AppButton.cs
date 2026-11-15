using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using System;

namespace FactoryPlanner.UI.Controls;

public enum AppButtonVariant {
    Neutral,
    Primary,
    Secondary,
    Danger,
    Ghost
}

public enum AppButtonSize {
    Compact,
    Standard,
    Large
}

public sealed class AppButton : Button {
    public static readonly StyledProperty<AppButtonVariant> VariantProperty =
        AvaloniaProperty.Register<AppButton, AppButtonVariant>(nameof(Variant));

    public static readonly StyledProperty<AppButtonSize> SizeProperty =
        AvaloniaProperty.Register<AppButton, AppButtonSize>(nameof(Size), AppButtonSize.Standard);

    public static readonly StyledProperty<AppIconName> IconProperty =
        AvaloniaProperty.Register<AppButton, AppIconName>(nameof(Icon));

    public static readonly StyledProperty<double> IconSizeProperty =
        AvaloniaProperty.Register<AppButton, double>(nameof(IconSize), 13);

    private static readonly IDataTemplate IconContentTemplate = new FuncDataTemplate<object?>((content, _) => {
        var icon = new AppIcon { VerticalAlignment = VerticalAlignment.Center };
        icon.Bind(AppIcon.IconProperty, AncestorBinding(nameof(Icon)));
        icon.Bind(WidthProperty, AncestorBinding(nameof(IconSize)));
        icon.Bind(HeightProperty, AncestorBinding(nameof(IconSize)));
        var text = new TextBlock { Text = content?.ToString(), IsVisible = !string.IsNullOrEmpty(content?.ToString()) };
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { icon, text } };
    });

    public AppButton() {
        Classes.Add("app-button");
        UpdateVariantPseudoClasses();
        UpdateSizePseudoClasses();
    }

    public AppButtonVariant Variant {
        get => GetValue(VariantProperty);
        set => SetValue(VariantProperty, value);
    }

    public AppIconName Icon {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public double IconSize {
        get => GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    public AppButtonSize Size {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(Button);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);

        if (change.Property == VariantProperty) {
            UpdateVariantPseudoClasses();
        } else if (change.Property == SizeProperty) {
            UpdateSizePseudoClasses();
        } else if (change.Property == IconProperty) {
            ContentTemplate = Icon == AppIconName.None ? null : IconContentTemplate;
            if (Icon != AppIconName.None && Content is null) SetCurrentValue(ContentProperty, string.Empty);
        }
    }

    private void UpdateVariantPseudoClasses() {
        PseudoClasses.Set(":neutral", Variant == AppButtonVariant.Neutral);
        PseudoClasses.Set(":primary", Variant == AppButtonVariant.Primary);
        PseudoClasses.Set(":secondary", Variant == AppButtonVariant.Secondary);
        PseudoClasses.Set(":danger", Variant == AppButtonVariant.Danger);
        PseudoClasses.Set(":ghost", Variant == AppButtonVariant.Ghost);
    }

    private void UpdateSizePseudoClasses() {
        PseudoClasses.Set(":compact", Size == AppButtonSize.Compact);
        PseudoClasses.Set(":standard", Size == AppButtonSize.Standard);
        PseudoClasses.Set(":large", Size == AppButtonSize.Large);
    }

    private static Binding AncestorBinding(string path) => new(path) {
        RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor) { AncestorType = typeof(AppButton) }
    };
}
