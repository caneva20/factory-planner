using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
    [AvaloniaTheory]
    [InlineData(720, 480, "Light")]
    [InlineData(720, 480, "Dark")]
    [InlineData(720, 480, "Default")]
    [InlineData(760, 520, "Light")]
    [InlineData(760, 520, "Dark")]
    [InlineData(760, 520, "Default")]
    public void PagesStayNavigableAndDarkAcrossApplicationThemes(int width, int height, string theme) {
        var application = Application.Current!;
        var originalTheme = application.RequestedThemeVariant;
        var directory = Path.Combine("/tmp/opencode", "settings-layout-" + Guid.NewGuid());
        var viewModel = new SettingsViewModel(new WorkspaceApplication(TestDefinitions.Source), new SettingsService(directory));
        var window = new SettingsWindow(viewModel) { Width = width, Height = height };
        try {
            application.RequestedThemeVariant = theme switch {
                "Light" => ThemeVariant.Light,
                "Dark" => ThemeVariant.Dark,
                _ => ThemeVariant.Default
            };
            window.Show();
            var navigation = window.FindControl<ListBox>("PageNav")!;
            var scroll = window.FindControl<ScrollViewer>("SettingsScrollViewer")!;
            var titles = new[] { "General", "Canvas", "Definitions", "Advanced" };
            for (var page = 0; page < titles.Length; page++) {
                navigation.SelectedIndex = page;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal(page, viewModel.SelectedPage);
                Assert.Equal(ThemeVariant.Dark, window.ActualThemeVariant);
                var title = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(),
                    text => text.Classes.Contains("page-title") && text.IsEffectivelyVisible);
                Assert.Equal(titles[page], title.Text);
                Assert.True(scroll.Viewport.Width > 0);
                Assert.True(scroll.Viewport.Height > 0);
                Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 1);
                var origin = scroll.TranslatePoint(default, window)!.Value;
                Assert.True(origin.X >= 0 && origin.Y >= 0);
                Assert.True(origin.X + scroll.Bounds.Width <= window.Bounds.Width);
                Assert.True(origin.Y + scroll.Bounds.Height <= window.Bounds.Height);
            }
            var path = window.FindControl<TextBlock>("SettingsDirectoryText")!;
            path.BringIntoView();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.True(path.IsEffectivelyVisible);
            Assert.Equal(directory, path.Text);
        } finally {
            window.Close();
            application.RequestedThemeVariant = originalTheme;
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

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
