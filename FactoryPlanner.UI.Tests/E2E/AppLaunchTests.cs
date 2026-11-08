using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.E2E;

public sealed class AppLaunchTests {
    [AvaloniaFact]
    public void LaunchShowsHomeWithNoActiveFactory() {
        using var app = new AppHarness();

        Assert.Null(app.Application.ActiveWorkspace);
        Assert.True(app.Find<HomeView>("HomeScreen").IsEffectivelyVisible);
        Assert.False(app.Window.FindControl<WorkspaceView>("WorkspaceScreen")!.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task CancelledFolderPickerLeavesHomeUnchanged() {
        using var app = new AppHarness();

        await app.Home.BeginOpenFactory();
        AppHarness.Settle();

        Assert.Single(app.RequestedFolderTitles);
        Assert.Null(app.Application.ActiveWorkspace);
        Assert.Empty(app.Window.OwnedWindows);
    }

    [AvaloniaFact]
    public void DisposeRemovesTheIsolatedStorage() {
        string settingsDirectory;

        using (var app = new AppHarness()) {
            settingsDirectory = app.SettingsDirectory;
            Assert.True(Directory.Exists(settingsDirectory));
        }

        Assert.False(Directory.Exists(settingsDirectory));
    }
}
