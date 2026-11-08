using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;
using System;

namespace FactoryPlanner.UI.Controls;

public partial class WindowTitleBar : UserControl {
    public static readonly StyledProperty<WorkspaceHeaderState?> HeaderProperty =
        AvaloniaProperty.Register<WindowTitleBar, WorkspaceHeaderState?>(nameof(Header));

    public event Action? HomeRequested;

    private SettingsService? _settings;

    public event Action? SettingsRequested;

    public WindowTitleBar() {
        InitializeComponent();
    }

    public void Configure(SettingsService settings) {
        _settings = settings;
        settings.PreferencesChanged += SyncAppearance;
        SyncAppearance();
    }

    public WorkspaceHeaderState? Header {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public ApplicationMenu ApplicationMenu => MainMenu;

    private Window Window => TopLevel.GetTopLevel(this) as Window
                             ?? throw new InvalidOperationException("The title bar is not hosted in a window.");

    private void OnHomeClick(object? sender, RoutedEventArgs e) {
        HomeRequested?.Invoke();
    }

    private void OnSettingsClick(object? sender, RoutedEventArgs e) {
        SettingsRequested?.Invoke();
    }

    private void OnAppearanceChanged(object? sender, SelectionChangedEventArgs e) {
        if (_settings != null && AppearanceSelect.SelectedIndex >= 0) {
            _settings.Appearance = (AppearanceMode)AppearanceSelect.SelectedIndex;
        }
    }

    private void SyncAppearance() {
        AppearanceSelect.SelectedIndex = (int)_settings!.Appearance;
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e) {
        if (!IsInteractive(e.Source) && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) {
            Window.BeginMoveDrag(e);
        }
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e) {
        if (!IsInteractive(e.Source)) {
            ToggleMaximized();
        }
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) {
        Window.WindowState = WindowState.Minimized;
    }

    private void OnMaximizeClick(object? sender, RoutedEventArgs e) {
        ToggleMaximized();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) {
        Window.Close();
    }

    private void ToggleMaximized() {
        Window.WindowState = Window.WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private static bool IsInteractive(object? source) {
        return source is Visual visual
               && (
                   visual is Button or Menu or MenuItem or ComboBox
                   || visual.FindAncestorOfType<Button>() != null
                   || visual.FindAncestorOfType<ComboBox>() != null
                   || visual.FindAncestorOfType<Menu>() != null
                   || visual.FindAncestorOfType<MenuItem>() != null
               );
    }
}
