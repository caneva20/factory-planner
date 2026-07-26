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
