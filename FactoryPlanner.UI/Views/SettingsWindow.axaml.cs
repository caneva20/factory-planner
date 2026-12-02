using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using System;
using System.IO;

namespace FactoryPlanner.UI.Views;

public partial class SettingsWindow : DialogWindow {
    public SettingsWindow() {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnCaptureKeyDown, RoutingStrategies.Tunnel);
    }

    // Tunnelled so a focused button cannot swallow the key being captured.
    private void OnCaptureKeyDown(object? sender, KeyEventArgs e) {
        if (DataContext is SettingsViewModel viewModel && viewModel.Shortcuts.HandleKey(e.Key, e.KeyModifiers)) {
            e.Handled = true;
        }
    }

    public SettingsWindow(SettingsViewModel viewModel) : this() {
        DataContext = viewModel;
        viewModel.Sources.ConfirmExtractors = index => Services.DialogService.Confirm(
            this,
            "Add Source",
            $"Let {index.Name} install game extractors?",
            "Add Source",
            detail: new Services.ConfirmationDetail {
                Note = "It can add mods to your game folders. Each install asks for your approval first.",
                IsCaution = true
            }
        );
    }

    protected override void OnOpened(EventArgs e) {
        base.OnOpened(e);

        if (DataContext is SettingsViewModel viewModel) {
            viewModel.Sources.Load();
        }
    }

    protected override void OnClosed(EventArgs e) {
        base.OnClosed(e);
        (DataContext as IDisposable)?.Dispose();
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);

        if (e.Key == Key.Escape
            || (DataContext is SettingsViewModel viewModel
                && viewModel.Keybindings.Resolve(e.Key, e.KeyModifiers) == KeyAction.OpenSettings)) {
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

    private async void OnBrowseSource(object? sender, RoutedEventArgs e) {
        if (DataContext is not SettingsViewModel viewModel) return;
        try {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {
                Title = "Open source index",
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("Source index") { Patterns = ["index.json"] }]
            });
            if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) {
                viewModel.Sources.NewLocation = path;
            }
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            await WorkspaceOperationErrors.Show(this, "Unable to Browse Sources", exception.Message);
        }
    }

    private void OnGridStrengthPresetClick(object? sender, RoutedEventArgs e) {
        if (sender is Button { Tag: string preset } && DataContext is SettingsViewModel viewModel) {
            viewModel.GridStrengthPercent = int.Parse(preset, System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    private void OnGridStrengthLoaded(object? sender, RoutedEventArgs e) => UpdateGridStrengthPresets(GridStrengthSlider.Value);

    private void OnGridStrengthValueChanged(object? sender, RangeBaseValueChangedEventArgs e) => UpdateGridStrengthPresets(e.NewValue);

    private void UpdateGridStrengthPresets(double value) {
        foreach (var control in this.GetVisualDescendants()) {
            if (control is Button { Tag: string preset } button && button.Classes.Contains("slider-mark")) {
                button.Classes.Set("current", value == int.Parse(preset, System.Globalization.CultureInfo.InvariantCulture));
            }
        }
    }

    private void OnHelpGotFocus(object? sender, RoutedEventArgs e) {
        if (sender is Control control) ToolTip.SetIsOpen(control, true);
    }

    private void OnHelpLostFocus(object? sender, RoutedEventArgs e) {
        if (sender is Control control) ToolTip.SetIsOpen(control, false);
    }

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
                "The settings folder could not be opened.",
                Services.InformationKind.Error,
                new Services.ConfirmationDetail { Facts = [new Services.ConfirmationFact("Location", viewModel.SettingsDirectory)] }
            );
        }
    }
}
