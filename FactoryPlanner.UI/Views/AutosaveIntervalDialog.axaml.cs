using Avalonia.Controls;
using Avalonia.Interactivity;

namespace FactoryPlanner.UI.Views;

public partial class AutosaveIntervalDialog : Window {
    public AutosaveIntervalDialog(int intervalMinutes) {
        InitializeComponent();
        IntervalInput.Value = intervalMinutes;
    }

    private void OnApplyClick(object? sender, RoutedEventArgs e) {
        Close((int)(IntervalInput.Value ?? 1));
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) {
        Close(null);
    }
}
