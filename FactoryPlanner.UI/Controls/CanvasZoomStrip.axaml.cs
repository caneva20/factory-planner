using Avalonia.Controls;
using Avalonia.Interactivity;
using System;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Controls;

public partial class CanvasZoomStrip : UserControl {
    public event Action? ZoomInRequested;
    public event Action? ZoomOutRequested;
    public event Action? ResetZoomRequested;
    public event Action? FitRequested;
    public event Action? GridToggleRequested;

    public CanvasZoomStrip() {
        InitializeComponent();
    }

    public void UpdateZoom(double zoom) {
        ZoomLevelButton.Content = $"{zoom * 100:0}%";
        ZoomOutButton.IsEnabled = zoom > MinimumZoom;
        ZoomInButton.IsEnabled = zoom < MaximumZoom;
    }

    public void ShowGrid(bool isVisible) {
        GridButton.Classes.Set("active", isVisible);
    }

    private void OnZoomInClick(object? sender, RoutedEventArgs e) => ZoomInRequested?.Invoke();

    private void OnZoomOutClick(object? sender, RoutedEventArgs e) => ZoomOutRequested?.Invoke();

    private void OnResetZoomClick(object? sender, RoutedEventArgs e) => ResetZoomRequested?.Invoke();

    private void OnFitClick(object? sender, RoutedEventArgs e) => FitRequested?.Invoke();

    private void OnGridClick(object? sender, RoutedEventArgs e) => GridToggleRequested?.Invoke();
}
