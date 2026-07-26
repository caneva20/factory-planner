using Avalonia.Controls;
using Avalonia.Interactivity;
using System;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Controls;

public partial class EditorStatusBar : UserControl {
    public event Action? ZoomInRequested;
    public event Action? ZoomOutRequested;
    public event Action? ResetZoomRequested;

    public EditorStatusBar() {
        InitializeComponent();
    }

    public void UpdateZoom(double zoom) {
        ZoomLevelButton.Content = $"{zoom * 100:0}%";
        ZoomOutButton.IsEnabled = zoom > MinimumZoom;
        ZoomInButton.IsEnabled = zoom < MaximumZoom;
    }

    public void ShowPosition(bool show) {
        PositionItem.IsVisible = show;
    }

    public void ShowCells(bool show) {
        CellItem.IsVisible = show;
    }

    public void UpdatePosition(double x, double y) {
        PositionXText.Text = $"{x:0.##}";
        PositionYText.Text = $"{y:0.##}";
        CellXText.Text = $"{Math.Floor(x / GridSpacing):0}";
        CellYText.Text = $"{Math.Floor(y / GridSpacing):0}";
    }

    private void OnZoomOutClick(object? sender, RoutedEventArgs e) {
        ZoomOutRequested?.Invoke();
    }

    private void OnResetZoomClick(object? sender, RoutedEventArgs e) {
        ResetZoomRequested?.Invoke();
    }

    private void OnZoomInClick(object? sender, RoutedEventArgs e) {
        ZoomInRequested?.Invoke();
    }
}
