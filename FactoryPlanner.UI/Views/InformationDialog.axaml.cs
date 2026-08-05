using Avalonia.Interactivity;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.UI.Views;

public partial class InformationDialog : DialogWindow {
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
