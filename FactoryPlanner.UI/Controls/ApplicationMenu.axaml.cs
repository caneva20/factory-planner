using Avalonia.Controls;
using Avalonia.Interactivity;
using FactoryPlanner.UI.Views;
using System;

namespace FactoryPlanner.UI.Controls;

public partial class ApplicationMenu : UserControl {
    public event Action<bool>? ShowGridChanged;
    public event Action<bool>? SnapToGridChanged;
    public event Action<bool>? ShowPositionChanged;
    public event Action<bool>? ShowCellsChanged;

    public ApplicationMenu() {
        InitializeComponent();
    }

    private void OnExitClick(object? sender, RoutedEventArgs e) {
        GetOwner()?.Close();
    }

    private void OnShowGridClick(object? sender, RoutedEventArgs e) {
        ShowGridChanged?.Invoke(ShowGridMenuItem.IsChecked);
    }

    private void OnSnapToGridClick(object? sender, RoutedEventArgs e) {
        SnapToGridChanged?.Invoke(SnapToGridMenuItem.IsChecked);
    }

    private void OnShowPositionClick(object? sender, RoutedEventArgs e) {
        ShowPositionChanged?.Invoke(ShowPositionMenuItem.IsChecked);
    }

    private void OnShowCellsClick(object? sender, RoutedEventArgs e) {
        ShowCellsChanged?.Invoke(ShowCellsMenuItem.IsChecked);
    }

    private async void OnHelpClick(object? sender, RoutedEventArgs e) {
        var owner = GetOwner();

        if (owner == null) {
            return;
        }

        var dialog = new InformationDialog(
            "Factory Planner Help",
            """
            Drag nodes to move them around the grid.

            Drag from a port to a compatible port to create or remove a connection. Release on empty grid space to create a connected node.
            """
        );

        await dialog.ShowDialog(owner);
    }

    private async void OnAboutClick(object? sender, RoutedEventArgs e) {
        var owner = GetOwner();

        if (owner == null) {
            return;
        }

        var version = typeof(ApplicationMenu).Assembly.GetName().Version?.ToString(3) ?? "Unknown";
        var dialog = new InformationDialog("About Factory Planner", $"Factory Planner\nVersion {version}");

        await dialog.ShowDialog(owner);
    }

    private Window? GetOwner() => TopLevel.GetTopLevel(this) as Window;
}
