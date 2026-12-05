using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using System.Windows.Input;

namespace FactoryPlanner.UI.Controls;

public enum NoticeSeverity {
    Information,
    Success,
    Warning,
    Error
}

public partial class InlineNotice : UserControl {
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<InlineNotice, string>(nameof(Title), string.Empty);
    public static readonly StyledProperty<NoticeSeverity> SeverityProperty =
        AvaloniaProperty.Register<InlineNotice, NoticeSeverity>(nameof(Severity), NoticeSeverity.Warning);
    public static readonly StyledProperty<string> MessageProperty =
        AvaloniaProperty.Register<InlineNotice, string>(nameof(Message), string.Empty);
    public static readonly StyledProperty<string> ActionTextProperty =
        AvaloniaProperty.Register<InlineNotice, string>(nameof(ActionText), string.Empty);
    public static readonly StyledProperty<ICommand?> ActionCommandProperty =
        AvaloniaProperty.Register<InlineNotice, ICommand?>(nameof(ActionCommand));
    public static readonly StyledProperty<string> SecondaryActionTextProperty =
        AvaloniaProperty.Register<InlineNotice, string>(nameof(SecondaryActionText), string.Empty);
    public static readonly StyledProperty<ICommand?> SecondaryActionCommandProperty =
        AvaloniaProperty.Register<InlineNotice, ICommand?>(nameof(SecondaryActionCommand));

    public InlineNotice() {
        InitializeComponent();
        UpdateState();
    }

    public string Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public NoticeSeverity Severity { get => GetValue(SeverityProperty); set => SetValue(SeverityProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property == TitleProperty || change.Property == SeverityProperty) UpdateState();
    }

    private void UpdateState() {
        PseudoClasses.Set(":detailed", Title.Length > 0);
        PseudoClasses.Set(":information", Severity == NoticeSeverity.Information);
        PseudoClasses.Set(":success", Severity == NoticeSeverity.Success);
        PseudoClasses.Set(":warning", Severity == NoticeSeverity.Warning);
        PseudoClasses.Set(":error", Severity == NoticeSeverity.Error);
        SeverityIcon.Icon = Severity switch {
            NoticeSeverity.Success => AppIconName.Success,
            NoticeSeverity.Warning => AppIconName.Alert,
            NoticeSeverity.Error => AppIconName.Error,
            _ => AppIconName.Information
        };
        AutomationProperties.SetLiveSetting(this, Severity == NoticeSeverity.Error ? AutomationLiveSetting.Assertive : AutomationLiveSetting.Polite);
    }

    /// <summary>The label of the action button. The button shows only while this is set.</summary>
    public string ActionText { get => GetValue(ActionTextProperty); set => SetValue(ActionTextProperty, value); }
    public ICommand? ActionCommand { get => GetValue(ActionCommandProperty); set => SetValue(ActionCommandProperty, value); }

    /// <summary>The label of the button before the action. The button shows only while this is set.</summary>
    public string SecondaryActionText { get => GetValue(SecondaryActionTextProperty); set => SetValue(SecondaryActionTextProperty, value); }
    public ICommand? SecondaryActionCommand { get => GetValue(SecondaryActionCommandProperty); set => SetValue(SecondaryActionCommandProperty, value); }

    public string Message {
        get => GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }
}
