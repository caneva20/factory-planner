using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using System.Windows.Input;

namespace FactoryPlanner.UI.Controls;

public partial class ActionInputField : UserControl {
    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<ActionInputField, string>(nameof(Label), string.Empty);

    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<ActionInputField, string>(
            nameof(Text),
            string.Empty,
            defaultBindingMode: BindingMode.TwoWay
        );

    public static readonly StyledProperty<string> PlaceholderProperty =
        AvaloniaProperty.Register<ActionInputField, string>(nameof(Placeholder), string.Empty);

    public static readonly StyledProperty<string> ActionTextProperty =
        AvaloniaProperty.Register<ActionInputField, string>(nameof(ActionText), string.Empty);

    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<ActionInputField, ICommand?>(nameof(Command));

    public static readonly StyledProperty<string> ValidationMessageProperty =
        AvaloniaProperty.Register<ActionInputField, string>(nameof(ValidationMessage), string.Empty);

    public ActionInputField() {
        InitializeComponent();
    }

    public string Label {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Text {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string Placeholder {
        get => GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    public string ActionText {
        get => GetValue(ActionTextProperty);
        set => SetValue(ActionTextProperty, value);
    }

    public ICommand? Command {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public string ValidationMessage {
        get => GetValue(ValidationMessageProperty);
        set => SetValue(ValidationMessageProperty, value);
    }
}
