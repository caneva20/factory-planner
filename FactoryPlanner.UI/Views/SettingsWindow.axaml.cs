using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.ViewModels;
using System;
using System.IO;

namespace FactoryPlanner.UI.Views;

public partial class SettingsWindow : DialogWindow {
    public SettingsWindow() {
        InitializeComponent();
    }

    public SettingsWindow(SettingsViewModel viewModel) : this() {
        DataContext = viewModel;
    }

    protected override async void OnOpened(EventArgs e) {
        base.OnOpened(e);

        if (DataContext is SettingsViewModel viewModel) {
            await viewModel.Repositories.Refresh();
        }
    }

    protected override void OnClosed(EventArgs e) {
        base.OnClosed(e);
        (DataContext as IDisposable)?.Dispose();
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);

        if (e.Key == Key.Escape || (e.Key == Key.OemComma && e.KeyModifiers == KeyModifiers.Control)) {
            Close();
            e.Handled = true;
        }
    }

    private void OnHeaderPointerPressed(object? sender, PointerPressedEventArgs e) {
        if (e.Source is not Visual { } source || source.FindAncestorOfType<Button>() != null) {
            return;
        }

        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) {
            BeginMoveDrag(e);
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private async void OnOpenFolderClick(object? sender, RoutedEventArgs e) {
        if (DataContext is not SettingsViewModel viewModel) {
            return;
        }

        try {
            var directory = Directory.CreateDirectory(viewModel.SettingsDirectory);

            if (!await Launcher.LaunchDirectoryInfoAsync(directory)) {
                throw new IOException("The folder could not be opened.");
            }
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            await Services.DialogService.ShowInformation(
                this,
                "Unable to Open Folder",
                $"The settings folder could not be opened:\n{viewModel.SettingsDirectory}"
            );
        }
    }
}
