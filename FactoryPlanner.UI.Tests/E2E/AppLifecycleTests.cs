using Avalonia.Headless.XUnit;
using Avalonia.Input;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.E2E;

public sealed class AppLifecycleTests {
    [AvaloniaFact]
    public void CreatingAFactoryFromHomeOpensItsWorkspace() {
        using var app = new AppHarness();

        app.CreateFactory("Alpha");

        var workspace = app.Application.ActiveWorkspace;
        Assert.NotNull(workspace);
        Assert.Equal("Alpha", workspace.Workspace.Name);
        Assert.True(Directory.Exists(Path.Combine(app.FactoriesDirectory, "alpha")));
        Assert.False(app.Home.IsVisible);
        Assert.True(app.Find<WorkspaceView>("WorkspaceScreen").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void CreatingAPlanSavingAndClosingKeepsTheFactoryInRecents() {
        using var app = new AppHarness();
        app.CreateFactory("Alpha");

        app.CreatePlan("Main");
        var workspace = app.Application.ActiveWorkspace!;
        Assert.True(workspace.HasUnsavedChanges);

        app.Press(Key.S, RawInputModifiers.Control);
        Assert.False(workspace.HasUnsavedChanges);

        app.InvokeMenuItem("CloseFactoryMenuItem");

        Assert.Null(app.Application.ActiveWorkspace);
        Assert.True(app.Find<HomeView>("HomeScreen").IsEffectivelyVisible);
        Assert.Contains(app.Settings.RecentFactories, recent => recent.Name == "Alpha");
    }

    [AvaloniaFact]
    public void ContinueReopensTheMostRecentFactoryWithItsSavedPlan() {
        using var app = new AppHarness();
        app.CreateFactory("Alpha");
        app.CreatePlan("Main");
        app.Press(Key.S, RawInputModifiers.Control);
        app.InvokeMenuItem("CloseFactoryMenuItem");

        app.Click(app.FindByText<AppButton>("Continue"));

        var workspace = app.Application.ActiveWorkspace;
        Assert.NotNull(workspace);
        Assert.Equal("Alpha", workspace.Workspace.Name);
        Assert.Equal("Main", Assert.Single(workspace.Workspace.Plans).Name);
        Assert.True(app.Find<WorkspaceView>("WorkspaceScreen").IsEffectivelyVisible);
    }
}
