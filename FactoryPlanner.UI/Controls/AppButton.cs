using Avalonia;
using Avalonia.Controls;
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

    public AppButton() {
        Classes.Add("app-button");
        UpdateVariantPseudoClasses();
        UpdateSizePseudoClasses();
    }

    public AppButtonVariant Variant {
        get => GetValue(VariantProperty);
        set => SetValue(VariantProperty, value);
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
}
