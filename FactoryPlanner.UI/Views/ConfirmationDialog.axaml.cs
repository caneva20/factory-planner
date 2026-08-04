using Avalonia.Controls;
using Avalonia.Interactivity;

namespace FactoryPlanner.UI.Views;

public partial class ConfirmationDialog : Window {
    public ConfirmationDialog() {
        InitializeComponent();
    }

    public ConfirmationDialog(
        string title,
        string message,
        string confirmText
    ) : this() {
        Title = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e) {
        Close(true);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) {
        Close(false);
    }
}
