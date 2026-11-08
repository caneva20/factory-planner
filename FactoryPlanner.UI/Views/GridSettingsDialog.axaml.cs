using Avalonia.Interactivity;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.UI.Views;

public partial class GridSettingsDialog : DialogWindow {
    private readonly double _initialStrength;

    public GridSettingsDialog(double strength, bool showMajorLines) {
        InitializeComponent();
        _initialStrength = strength;
        StrengthInput.Value = (decimal)(strength * 100);
        MajorLinesInput.IsChecked = showMajorLines;
    }

    private void OnApplyClick(object? sender, RoutedEventArgs e) {
        var strength = StrengthInput.Value is { } percent ? (double)percent / 100 : _initialStrength;
        Close(((double Strength, bool ShowMajorLines)?)(strength, MajorLinesInput.IsChecked == true));
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);
}
