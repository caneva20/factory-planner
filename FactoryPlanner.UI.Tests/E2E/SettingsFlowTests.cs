using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;

namespace FactoryPlanner.UI.Tests.E2E;

public sealed class SettingsFlowTests {
    [AvaloniaFact]
    public void ChoosingAnAppearanceSwitchesTheThemeAndPersistsIt() {
        using var app = new AppHarness();

        try {
            app.InvokeMenuItem("DarkAppearanceMenuItem");
            Assert.Equal(ThemeVariant.Dark, Avalonia.Application.Current!.RequestedThemeVariant);
            Assert.Equal(AppearanceMode.Dark, new SettingsService(app.SettingsDirectory).Appearance);

            app.InvokeMenuItem("LightAppearanceMenuItem");
            Assert.Equal(ThemeVariant.Light, Avalonia.Application.Current.RequestedThemeVariant);
            Assert.Equal(AppearanceMode.Light, new SettingsService(app.SettingsDirectory).Appearance);
        } finally {
            Avalonia.Application.Current!.RequestedThemeVariant = ThemeVariant.Default;
        }
    }

    [AvaloniaFact]
    public void TogglingAutosaveIsPersisted() {
        using var app = new AppHarness();
        var initial = app.Settings.AutosaveEnabled;

        app.InvokeMenuItem("AutosaveEnabledMenuItem");

        Assert.Equal(!initial, app.Settings.AutosaveEnabled);
        Assert.Equal(!initial, new SettingsService(app.SettingsDirectory).AutosaveEnabled);
    }

    [AvaloniaFact]
    public void ChangingTheAutosaveIntervalThroughItsDialogIsPersisted() {
        using var app = new AppHarness();

        app.InvokeMenuItem("Autosave _Interval...");
        var dialog = app.Dialog;
        app.Find<NumericUpDown>("IntervalInput", dialog).Value = 7;
        app.Click(app.FindByText<AppButton>("Apply", dialog));

        Assert.Empty(app.Window.OwnedWindows);
        Assert.Equal(7, app.Settings.AutosaveIntervalMinutes);
        Assert.Equal(7, new SettingsService(app.SettingsDirectory).AutosaveIntervalMinutes);
    }
}
