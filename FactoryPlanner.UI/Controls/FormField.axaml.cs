using Avalonia;
using Avalonia.Controls;

namespace FactoryPlanner.UI.Controls;

public partial class FormField : UserControl {
    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<FormField, string>(nameof(Label), string.Empty);

    public static readonly StyledProperty<object?> FieldContentProperty =
        AvaloniaProperty.Register<FormField, object?>(nameof(FieldContent));

    public static readonly StyledProperty<string> ValidationMessageProperty =
        AvaloniaProperty.Register<FormField, string>(nameof(ValidationMessage), string.Empty);

    public FormField() {
        InitializeComponent();
    }

    public string Label {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public object? FieldContent {
        get => GetValue(FieldContentProperty);
        set => SetValue(FieldContentProperty, value);
    }

    public string ValidationMessage {
        get => GetValue(ValidationMessageProperty);
        set => SetValue(ValidationMessageProperty, value);
    }
}
