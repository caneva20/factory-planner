using Avalonia.Interactivity;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.UI.Views;

public partial class ConfirmationDialog : DialogWindow {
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
