using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class GridSettingsTests : IDisposable {
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"grid-settings-tests-{Guid.NewGuid():N}");
    private SettingsService LoadSettings() => new(Path.Combine(_directory, "settings"));

    [Fact]
    public void FreshAndLegacySettingsUseQuietDefaults() {
        Assert.Equal(.5, LoadSettings().GridStrength);
        Assert.True(LoadSettings().ShowMajorGridLines);
        Directory.CreateDirectory(Path.Combine(_directory, "settings"));
        File.WriteAllText(Path.Combine(_directory, "settings", "settings.json"), """{"autosaveEnabled":false}""");
        var legacy = LoadSettings();
        Assert.False(legacy.AutosaveEnabled);
        Assert.Equal(.5, legacy.GridStrength);
        Assert.True(legacy.ShowMajorGridLines);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(.35, true)]
    [InlineData(1, false)]
    public void AppearancePersists(double strength, bool majorLines) {
        var settings = LoadSettings();
        settings.GridStrength = strength;
        settings.ShowMajorGridLines = majorLines;
        var reloaded = LoadSettings();
        Assert.Equal(strength, reloaded.GridStrength);
        Assert.Equal(majorLines, reloaded.ShowMajorGridLines);
    }

    [Theory]
    [InlineData(-.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void StrengthRejectsInvalidValues(double strength) {
        var settings = LoadSettings();
        Assert.Throws<ArgumentOutOfRangeException>(() => settings.GridStrength = strength);
        Assert.Equal(.5, settings.GridStrength);
    }

    [Fact]
    public void InvalidStoredStrengthUsesExistingSettingsFallback() {
        Directory.CreateDirectory(Path.Combine(_directory, "settings"));
        File.WriteAllText(Path.Combine(_directory, "settings", "settings.json"), """{"gridStrength":2}""");
        Assert.Equal(.5, LoadSettings().GridStrength);
    }

    [AvaloniaFact]
    public void MenuApplyUpdatesMountedEditorAndNewEditors_WhileCancelKeepsSettings() {
        var settings = LoadSettings();
        settings.AutosaveEnabled = false;
        var app = new WorkspaceApplication(TestDefinitions.Source);
        var window = new MainWindow(app, new AppearanceService(settings), settings);
        window.Show();
        try {
            var session = app.CreateFactory(Path.Combine(_directory, "factory"), "Grid test", TestDefinitions.Standard);
            session.CreateDraft("First plan");
            var workspace = window.FindControl<WorkspaceView>("WorkspaceScreen")!;
            workspace.LoadWorkspace(session);
            window.FindControl<HomeView>("HomeScreen")!.IsVisible = false;
            workspace.IsVisible = true;
            window.UpdateLayout();
            var editor = workspace.GetVisualDescendants().OfType<PlanEditor>().Single();
            var wasDirty = session.SelectedPlan!.IsDirty;
            var grid = editor.FindControl<GridCanvas>("NodeViewport")!;
            Assert.Equal(.5, grid.GridStrength);

            var menu = window.GetVisualDescendants().OfType<ApplicationMenu>().Single();
            var viewMenu = menu.GetLogicalDescendants().OfType<MenuItem>().Single(item => Equals(item.Header, "_View"));
            var canvasMenu = viewMenu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "_Canvas"));
            var entries = canvasMenu.Items.OfType<MenuItem>().ToArray();
            Assert.Equal("Show _Grid", entries[0].Header);
            Assert.Equal("Grid _Settings...", entries[1].Header);

            entries[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            var dialog = Assert.Single(window.OwnedWindows.OfType<GridSettingsDialog>());
            Assert.Equal(50m, dialog.FindControl<NumericUpDown>("StrengthInput")!.Value);
            dialog.FindControl<NumericUpDown>("StrengthInput")!.Value = 80;
            dialog.FindControl<CheckBox>("MajorLinesInput")!.IsChecked = false;
            ClickButton(dialog, "Apply");
            Dispatcher.UIThread.RunJobs();

            Assert.Same(editor, workspace.GetVisualDescendants().OfType<PlanEditor>().Single());
            Assert.Equal(.8, grid.GridStrength);
            Assert.False(grid.ShowMajorGridLines);
            Assert.Equal(.8, LoadSettings().GridStrength);
            Assert.False(LoadSettings().ShowMajorGridLines);
            Assert.Equal(wasDirty, session.SelectedPlan!.IsDirty);

            entries[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            dialog = Assert.Single(window.OwnedWindows.OfType<GridSettingsDialog>());
            Assert.Equal(80m, dialog.FindControl<NumericUpDown>("StrengthInput")!.Value);
            dialog.FindControl<NumericUpDown>("StrengthInput")!.Value = 10;
            ClickButton(dialog, "Cancel");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(.8, grid.GridStrength);
            Assert.Equal(.8, LoadSettings().GridStrength);

            session.CreateDraft("Second plan");
            workspace.LoadWorkspace(session);
            window.UpdateLayout();
            var nextGrid = workspace.GetVisualDescendants().OfType<GridCanvas>().Single();
            Assert.NotSame(grid, nextGrid);
            Assert.Equal(.8, nextGrid.GridStrength);
            Assert.False(nextGrid.ShowMajorGridLines);
        } finally {
            window.FindControl<WorkspaceView>("WorkspaceScreen")!.UnloadWorkspace();
            app.CloseFactory(UnsavedChangesChoice.Discard);
            window.Close();
        }
    }

    private static void ClickButton(Control control, string content) =>
        control.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, content))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    public void Dispose() {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }
}
