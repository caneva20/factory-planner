using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using System;
using System.Windows.Input;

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

public class AppText : TextBlock {
    public static readonly StyledProperty<AppTextRole> RoleProperty =
        AvaloniaProperty.Register<AppText, AppTextRole>(nameof(Role), AppTextRole.Body);

    public static readonly StyledProperty<AppTextTone> ToneProperty =
        AvaloniaProperty.Register<AppText, AppTextTone>(nameof(Tone));

    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<AppText, ICommand?>(nameof(Command));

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

    /// <summary>Makes the text a link that runs this command when clicked.</summary>
    public ICommand? Command {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);

        if (change.Property == RoleProperty) {
            UpdateRolePseudoClasses();
        } else if (change.Property == ToneProperty) {
            UpdateTonePseudoClasses();
        } else if (change.Property == CommandProperty) {
            PseudoClasses.Set(":link", Command is not null);
            Cursor = Command is null ? null : new Cursor(StandardCursorType.Hand);
            Focusable = Command is not null;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton == MouseButton.Left && Run()) e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);
        if (e.Key is Key.Enter or Key.Space && Run()) e.Handled = true;
    }

    private bool Run() {
        if (Command is not { } command || !command.CanExecute(null)) return false;
        command.Execute(null);
        return true;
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
