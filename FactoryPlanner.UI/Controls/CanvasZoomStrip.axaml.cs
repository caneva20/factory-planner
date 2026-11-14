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
    public event Action<bool>? GridVisibilityRequested;
    public event Action<bool>? CoordinatesVisibilityRequested;

    private bool _updatingOptions;

    public CanvasZoomStrip() {
        InitializeComponent();
    }

    public void UpdateZoom(double zoom) {
        ZoomLevelButton.Content = $"{zoom * 100:0}%";
        ZoomOutButton.IsEnabled = zoom > MinimumZoom;
        ZoomInButton.IsEnabled = zoom < MaximumZoom;
    }

    public void ShowGrid(bool isVisible) {
        _updatingOptions = true;
        try {
            GridToggle.IsChecked = isVisible;
        } finally {
            _updatingOptions = false;
        }
    }

    public void ShowCoordinates(bool isVisible) {
        _updatingOptions = true;
        try {
            CoordinatesToggle.IsChecked = isVisible;
        } finally {
            _updatingOptions = false;
        }
    }

    private void OnZoomInClick(object? sender, RoutedEventArgs e) => ZoomInRequested?.Invoke();

    private void OnZoomOutClick(object? sender, RoutedEventArgs e) => ZoomOutRequested?.Invoke();

    private void OnResetZoomClick(object? sender, RoutedEventArgs e) => ResetZoomRequested?.Invoke();

    private void OnFitClick(object? sender, RoutedEventArgs e) => FitRequested?.Invoke();

    private void OnGridCheckedChanged(object? sender, RoutedEventArgs e) {
        if (!_updatingOptions) {
            GridVisibilityRequested?.Invoke(GridToggle.IsChecked == true);
        }
    }

    private void OnCoordinatesCheckedChanged(object? sender, RoutedEventArgs e) {
        if (!_updatingOptions) {
            CoordinatesVisibilityRequested?.Invoke(CoordinatesToggle.IsChecked == true);
        }
    }
}
