using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Models;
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
            var titles = new[] { "General", "Canvas", "Definitions", "Keybindings", "Advanced" };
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
            Assert.Equal(NodeOrientation.Horizontal, viewModel.DefaultNodeOrientation);
            Assert.False(viewModel.DefaultNodeMirror);
            Assert.Equal(NodeOrientation.Horizontal,
                window.FindControl<ListBox>("NodeOrientationSelect")!.SelectedValue);
            Assert.False(window.FindControl<ToggleSwitch>("DefaultNodeMirrorToggle")!.IsChecked);
        } finally {
            await Close(window);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [AvaloniaFact]
    public async Task CanvasPageAppliesNewNodeDefaults() {
        var (window, viewModel, directory) = await Open(1);
        try {
            viewModel.DefaultNodeOrientation = NodeOrientation.Vertical;
            viewModel.DefaultNodeMirror = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(NodeOrientation.Vertical,
                window.FindControl<ListBox>("NodeOrientationSelect")!.SelectedValue);
            Assert.True(window.FindControl<ToggleSwitch>("DefaultNodeMirrorToggle")!.IsChecked);
            var reloaded = new SettingsService(directory);
            Assert.Equal(NodeOrientation.Vertical, reloaded.DefaultNodeOrientation);
            Assert.True(reloaded.DefaultNodeMirror);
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
    public async Task KeybindingsPageListsEveryActionAndRebindsOnKeyPress() {
        var (window, viewModel, directory) = await Open(3);
        try {
            Assert.True(viewModel.IsKeybindingsPage);
            Assert.Equal(3, window.FindControl<ListBox>("PageNav")!.SelectedIndex);
            var page = window.FindControl<Control>("KeybindingsPage")!;
            var buttons = page.GetVisualDescendants().OfType<Button>().ToList();
            Assert.Equal(KeyActionCatalog.All.Count, buttons.Count(b => b.Content as string == "Change"));
            var saveRow = viewModel.Shortcuts.VisibleRows.Single(r => r.Info.Action == KeyAction.Save);
            Assert.Equal(["Ctrl", "+", "S"], saveRow.Keycaps.Select(k => k.Text));
            Assert.Contains(page.GetVisualDescendants().OfType<Border>(), b => b.Classes.Contains("keycap"));
            Assert.False(window.FindControl<Control>("KeybindingNotice")!.IsVisible);

            var change = buttons.First(b => AutomationProperties.GetName(b) == "Change shortcut for Save plan");
            change.Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(page.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Press a shortcut…");

            window.KeyPress(Key.R, RawInputModifiers.Control, PhysicalKey.R, "r");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(KeyAction.Save, viewModel.Keybindings.Resolve(Key.R, KeyModifiers.Control));
            Assert.Null(viewModel.Keybindings.Resolve(Key.S, KeyModifiers.Control));
            Assert.True(window.IsVisible);

            buttons.First(b => AutomationProperties.GetName(b) == "Change shortcut for Rotate selected nodes")
                .Command!.Execute(null);
            window.KeyPress(Key.G, RawInputModifiers.Control, PhysicalKey.G, "g");
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.FindControl<Control>("KeybindingNotice")!.IsVisible);
            Assert.Null(viewModel.Keybindings.GetGesture(KeyAction.GroupNodes));
        } finally {
            await Close(window);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [AvaloniaFact]
    public async Task FilterNarrowsTheTableAndResetAllRestoresDefaults() {
        var (window, viewModel, directory) = await Open(3);
        try {
            viewModel.Keybindings.Assign(KeyAction.Save, new KeyGesture(Key.OemPeriod, KeyModifiers.Control));
            Dispatcher.UIThread.RunJobs();
            var customized = window.GetVisualDescendants().OfType<TextBlock>().Count(t => t.Text == "CUSTOM" && t.IsEffectivelyVisible);
            Assert.Equal(1, customized);

            window.FindControl<TextBox>("KeybindingFilter")!.Text = "save";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, viewModel.Shortcuts.VisibleRows.Count);

            viewModel.Shortcuts.Filter = "zzz";
            Assert.True(viewModel.Shortcuts.HasNoMatches);

            viewModel.Shortcuts.Filter = "";
            viewModel.Shortcuts.ResetAllCommand.Execute(null);
            Assert.Equal(KeyAction.Save, viewModel.Keybindings.Resolve(Key.S, KeyModifiers.Control));
            Assert.Equal(KeyActionCatalog.All.Count, viewModel.Shortcuts.VisibleRows.Count);
        } finally {
            await Close(window);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [AvaloniaFact]
    public async Task EscapeCancelsCaptureWithoutClosingSettings() {
        var (window, viewModel, directory) = await Open(3);
        try {
            viewModel.Shortcuts.ToggleCapture(KeyAction.Save);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();

            Assert.Null(viewModel.Shortcuts.CapturingAction);
            Assert.True(window.IsVisible);
            Assert.Equal(KeyAction.Save, viewModel.Keybindings.Resolve(Key.S, KeyModifiers.Control));
        } finally {
            await Close(window);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [AvaloniaFact]
    public async Task InvalidCaptureShowsAnErrorAndKeepsCapturing() {
        var (window, viewModel, directory) = await Open(3);
        try {
            viewModel.Shortcuts.ToggleCapture(KeyAction.Save);
            window.KeyPress(Key.K, RawInputModifiers.None, PhysicalKey.K, "k");
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(KeyAction.Save, viewModel.Shortcuts.CapturingAction);
            Assert.True(window.FindControl<Control>("KeybindingError")!.IsVisible);
            Assert.Equal(KeyAction.Save, viewModel.Keybindings.Resolve(Key.S, KeyModifiers.Control));
        } finally {
            await Close(window);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [AvaloniaFact]
    public async Task AdvancedPageShowsTheSettingsDirectory() {
        var (window, viewModel, directory) = await Open(4);
        try {
            Assert.True(viewModel.IsAdvancedPage);
            Assert.Equal(4, window.FindControl<ListBox>("PageNav")!.SelectedIndex);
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
