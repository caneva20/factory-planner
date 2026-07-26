using Avalonia.Controls;
using Avalonia.Interactivity;

namespace FactoryPlanner.UI.Views;

public partial class InformationDialog : Window {
    public InformationDialog() {
        InitializeComponent();
    }

    public InformationDialog(string title, string message) : this() {
        Title = title;
        MessageText.Text = message;
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) {
        Close();
    }
}
