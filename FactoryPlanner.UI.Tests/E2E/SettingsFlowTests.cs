using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Automation;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.E2E;

public sealed class SettingsFlowTests {
    [AvaloniaFact]
    public void ChoosingAnAppearanceSwitchesTheThemeAndPersistsIt() {
        using var app = new AppHarness();
        app.InvokeMenuItem("SettingsMenuItem");
        var dialog = Assert.IsType<SettingsWindow>(app.Dialog);
        var select = dialog.GetVisualDescendants().OfType<ListBox>()
            .Single(control => AutomationProperties.GetName(control) == "Theme");

        try {
            select.SelectedValue = AppearanceMode.Dark;
            Assert.Equal(ThemeVariant.Dark, Avalonia.Application.Current!.RequestedThemeVariant);
            Assert.Equal(AppearanceMode.Dark, new SettingsService(app.SettingsDirectory).Appearance);

            select.SelectedValue = AppearanceMode.Light;
            Assert.Equal(ThemeVariant.Light, Avalonia.Application.Current.RequestedThemeVariant);
            Assert.Equal(AppearanceMode.Light, new SettingsService(app.SettingsDirectory).Appearance);
        } finally {
            Avalonia.Application.Current!.RequestedThemeVariant = ThemeVariant.Default;
        }
    }

    [AvaloniaFact]
    public void TogglingAutosaveInTheSettingsWindowIsPersisted() {
        using var app = new AppHarness();
        var initial = app.Settings.AutosaveEnabled;

        app.InvokeMenuItem("SettingsMenuItem");
        var dialog = Assert.IsType<SettingsWindow>(app.Dialog);
        app.Click(app.Find<ToggleSwitch>("AutosaveToggle", dialog));

        Assert.Equal(!initial, app.Settings.AutosaveEnabled);
        Assert.Equal(!initial, new SettingsService(app.SettingsDirectory).AutosaveEnabled);
    }

    [AvaloniaFact]
    public void ChangingTheAutosaveIntervalInTheSettingsWindowIsPersisted() {
        using var app = new AppHarness();
        app.Settings.AutosaveEnabled = true;

        app.InvokeMenuItem("SettingsMenuItem");
        var dialog = Assert.IsType<SettingsWindow>(app.Dialog);
        app.Find<NumericUpDown>("IntervalInput", dialog).Value = 7;

        Assert.Equal(7, app.Settings.AutosaveIntervalMinutes);
        Assert.Equal(7, new SettingsService(app.SettingsDirectory).AutosaveIntervalMinutes);
    }
}
