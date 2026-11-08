using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.E2E;

public sealed class AppLifecycleTests {
    [AvaloniaFact]
    public void CreatingAFactoryFromHomeOpensItsWorkspace() {
        using var app = new AppHarness();

        CreateFactory(app, "Alpha");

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
        CreateFactory(app, "Alpha");

        CreatePlan(app, "Main");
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
        CreateFactory(app, "Alpha");
        CreatePlan(app, "Main");
        app.Press(Key.S, RawInputModifiers.Control);
        app.InvokeMenuItem("CloseFactoryMenuItem");

        app.Click(app.FindByText<AppButton>("Continue"));

        var workspace = app.Application.ActiveWorkspace;
        Assert.NotNull(workspace);
        Assert.Equal("Alpha", workspace.Workspace.Name);
        Assert.Equal("Main", Assert.Single(workspace.Workspace.Plans).Name);
        Assert.True(app.Find<WorkspaceView>("WorkspaceScreen").IsEffectivelyVisible);
    }

    private static void CreatePlan(AppHarness app, string name) {
        app.Press(Key.N, RawInputModifiers.Control);
        app.Type(name);
        app.Click(app.FindByText<AppButton>("Create", app.Dialog));
    }

    private static void SelectFirstChoices(AppHarness app) {
        // Choosing a game or version repopulates the dependent lists, so repeat until stable.
        for (var pass = 0; pass < 3; pass++) {
            foreach (var choice in app.Window.GetVisualDescendants().OfType<ComboBox>()) {
                if (choice.IsEffectivelyEnabled && choice.SelectedItem == null) {
                    choice.SelectedIndex = 0;
                    AppHarness.Settle();
                }
            }
        }
    }

    private static void CreateFactory(AppHarness app, string name) {
        app.PickedFolder = Path.Combine(app.FactoriesDirectory, name.ToLowerInvariant());
        app.Click(app.FindByText<AppButton>("New factory…"));

        app.Click(app.FindTextBox("My New Factory"));
        app.Type(name);

        SelectFirstChoices(app);

        app.Click(app.FindByText<AppButton>("Create Factory"));
    }
}
