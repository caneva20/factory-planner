using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;
using System;
using System.IO;

namespace FactoryPlanner.UI.Tests.VisualTests;

/// <summary>
/// Visible page state of the settings window, converted from the former
/// SettingsWindow_Pages snapshot tests.
/// </summary>
public sealed class SettingsWindowPageTests {
    [AvaloniaFact]
    public async Task GeneralPageShowsDefaultSavingAndAppearancePreferences() {
        var (window, viewModel, directory) = await Open(0);
        try {
            Assert.True(viewModel.IsGeneralPage);
            Assert.Equal(0, window.FindControl<ListBox>("PageNav")!.SelectedIndex);
            Assert.True(window.FindControl<ToggleSwitch>("AutosaveToggle")!.IsChecked == true);
            Assert.True(window.FindControl<ToggleSwitch>("ShowItemNamesToggle")!.IsChecked == true);
            var interval = Assert.IsType<NumericUpDown>(window.FindControl<Control>("IntervalInput"));
            Assert.Equal((decimal)AutosaveOptions.DefaultIntervalMinutes, interval.Value!.Value);
            Assert.Equal(AppearanceMode.Auto, viewModel.Appearance);
        } finally {
            await Close(window);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [AvaloniaFact]
    public async Task CanvasPageShowsTheDefaultConnectionPresentation() {
        var (window, viewModel, directory) = await Open(1);
        try {
            Assert.True(viewModel.IsCanvasPage);
            Assert.Equal(1, window.FindControl<ListBox>("PageNav")!.SelectedIndex);
            Assert.Equal(ConnectionStyle.AutoRoutedOrthogonal,
                window.FindControl<ComboBox>("ConnectionStyleSelect")!.SelectedValue);
            Assert.Equal(ConnectionBundling.Spread,
                window.FindControl<ComboBox>("ConnectionBundlingSelect")!.SelectedValue);
            Assert.Equal(ConnectionColorMode.Palette,
                window.FindControl<ComboBox>("ConnectionColorModeSelect")!.SelectedValue);
        } finally {
            await Close(window);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [AvaloniaFact]
    public async Task DefinitionsPageListsConfiguredGameRepositories() {
        var (window, viewModel, directory) = await Open(2);
        try {
            Assert.True(viewModel.IsDefinitionsPage);
            Assert.Equal(2, window.FindControl<ListBox>("PageNav")!.SelectedIndex);
            Assert.False(viewModel.Repositories.IsLoading);
            Assert.False(viewModel.Repositories.HasNoRepositories);
            var row = Assert.Single(viewModel.Repositories.Repositories);
            Assert.False(string.IsNullOrWhiteSpace(row.Location));
        } finally {
            await Close(window);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [AvaloniaFact]
    public async Task AdvancedPageShowsTheSettingsDirectory() {
        var (window, viewModel, directory) = await Open(3);
        try {
            Assert.True(viewModel.IsAdvancedPage);
            Assert.Equal(3, window.FindControl<ListBox>("PageNav")!.SelectedIndex);
            Assert.Equal(viewModel.SettingsDirectory,
                window.FindControl<TextBlock>("SettingsDirectoryText")!.Text);
        } finally {
            await Close(window);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static async Task<(SettingsWindow Window, SettingsViewModel ViewModel, string Directory)> Open(int page) {
        var directory = Path.Combine("/tmp/opencode", "settings-pages-" + Guid.NewGuid());
        var viewModel = new SettingsViewModel(
            new WorkspaceApplication(TestDefinitions.Source),
            new SettingsService(directory)
        ) {
            SelectedPage = page
        };
        await viewModel.Repositories.Refresh();
        var window = new SettingsWindow(viewModel);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        return (window, viewModel, directory);
    }

    private static async Task Close(SettingsWindow window) => await Dispatcher.UIThread.InvokeAsync(window.Close);
}
