using Avalonia.Interactivity;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.UI.Views;

public partial class AutosaveIntervalDialog : DialogWindow {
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
