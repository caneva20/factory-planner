using Avalonia;
using Avalonia.Controls;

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
    }

    public string Message {
        get => GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }
}
