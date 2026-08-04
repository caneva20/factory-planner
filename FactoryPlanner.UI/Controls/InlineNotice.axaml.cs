using Avalonia;
using Avalonia.Controls;

namespace FactoryPlanner.UI.Controls;

public partial class InlineNotice : UserControl {
    public static readonly StyledProperty<string> MessageProperty =
        AvaloniaProperty.Register<InlineNotice, string>(nameof(Message), string.Empty);

    public InlineNotice() {
        InitializeComponent();
    }

    public string Message {
        get => GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }
}
