using Avalonia;
using Avalonia.Controls;
using System;

namespace FactoryPlanner.UI.Controls;

public enum AppTextRole {
    Title,
    Heading,
    Body,
    Caption,
    FieldLabel,
    Overline
}

public enum AppTextTone {
    Default,
    Muted,
    Error
}

public sealed class AppText : TextBlock {
    public static readonly StyledProperty<AppTextRole> RoleProperty =
        AvaloniaProperty.Register<AppText, AppTextRole>(nameof(Role), AppTextRole.Body);

    public static readonly StyledProperty<AppTextTone> ToneProperty =
        AvaloniaProperty.Register<AppText, AppTextTone>(nameof(Tone));

    public AppText() {
        Classes.Add("app-text");
        UpdateRolePseudoClasses();
        UpdateTonePseudoClasses();
    }

    public AppTextRole Role {
        get => GetValue(RoleProperty);
        set => SetValue(RoleProperty, value);
    }

    public AppTextTone Tone {
        get => GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);

        if (change.Property == RoleProperty) {
            UpdateRolePseudoClasses();
        } else if (change.Property == ToneProperty) {
            UpdateTonePseudoClasses();
        }
    }

    private void UpdateRolePseudoClasses() {
        PseudoClasses.Set(":role-title", Role == AppTextRole.Title);
        PseudoClasses.Set(":role-heading", Role == AppTextRole.Heading);
        PseudoClasses.Set(":role-body", Role == AppTextRole.Body);
        PseudoClasses.Set(":role-caption", Role == AppTextRole.Caption);
        PseudoClasses.Set(":role-field-label", Role == AppTextRole.FieldLabel);
        PseudoClasses.Set(":role-overline", Role == AppTextRole.Overline);
    }

    private void UpdateTonePseudoClasses() {
        PseudoClasses.Set(":tone-default", Tone == AppTextTone.Default);
        PseudoClasses.Set(":tone-muted", Tone == AppTextTone.Muted);
        PseudoClasses.Set(":tone-error", Tone == AppTextTone.Error);
    }
}
