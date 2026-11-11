using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.VisualTests;

/// <summary>
/// Snapshot tests that remain intentional: one smoke pair per theme for the
/// full editor, plus dialog and pass-through diagnostic captures. Everything
/// else lives in the headless state tests next to this file.
/// </summary>
public sealed class PlanEditorVisualTests {
    [AvaloniaFact]
    public Task Nodes_Default_Light() => VerifyEditor(1100, 720, ThemeVariant.Light);

    [AvaloniaFact]
    public Task Nodes_Default_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark);

    [AvaloniaFact]
    public Task Diagnostics_Badges_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark, diagnosticState: "badges");

    [AvaloniaFact]
    public Task Diagnostics_ReadableZoom_Dark() => VerifyEditor(1600, 1000, ThemeVariant.Dark, diagnosticState: "readable-zoom");

    [AvaloniaFact]
    public Task Diagnostics_ReadableZoom_Light() => VerifyEditor(1600, 1000, ThemeVariant.Light, diagnosticState: "readable-zoom");

    [AvaloniaFact]
    public Task Diagnostics_Details_Light() => VerifyEditor(1100, 720, ThemeVariant.Light, diagnosticState: "details");

    [AvaloniaFact]
    public Task Boundaries_TargetDriven_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark,
        boundaryMode: PlanningMode.TargetDriven);

    [AvaloniaFact]
    public Task Boundaries_CapacityDriven_Light() => VerifyEditor(1100, 720, ThemeVariant.Light,
        boundaryMode: PlanningMode.CapacityDriven);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BoundaryDialog_Dark(bool supply) => VerifyBoundaryDialog(supply, ThemeVariant.Dark);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BoundaryDialog_Create_Light(bool supply) => VerifyBoundaryDialog(supply, ThemeVariant.Light, creating: true);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BoundaryDialog_Validation_Light(bool supply) => VerifyBoundaryDialog(supply, ThemeVariant.Light, invalid: true);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BoundaryDialog_IconsOnly_Dark(bool supply) => VerifyBoundaryDialog(supply, ThemeVariant.Dark,
        creating: true, showItemNames: false);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BoundaryDialog_EmptyResults_Dark(bool supply) => VerifyBoundaryDialog(supply, ThemeVariant.Dark,
        creating: true, search: "missing item");

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlanSettingsDialog_Dark(bool creating) {
        var application = Application.Current!;
        var originalTheme = application.RequestedThemeVariant;
        var dialog = new PlanSettingsDialog(
            new PlanSettingsEditorViewModel(creating) { Name = "Iron production" });
        try {
            application.RequestedThemeVariant = ThemeVariant.Dark;
            await Verify(dialog).UseDirectory("Snapshots").UseParameters(creating);
        } finally {
            await Dispatcher.UIThread.InvokeAsync(() => {
                dialog.Close();
                application.RequestedThemeVariant = originalTheme;
            });
        }
    }

    private static async Task VerifyEditor(
        double width,
        double height,
        ThemeVariant theme,
        PlanningMode? boundaryMode = null,
        string? diagnosticState = null,
        [CallerMemberName] string testName = ""
    ) {
        var application = Application.Current
                          ?? throw new InvalidOperationException("Avalonia application is not initialized.");
        application.RequestedThemeVariant = theme;

        var settingsDirectory = Path.Combine("visual-test-settings", testName);
        var workspaceDirectory = Path.Combine("visual-test-workspaces", testName);
        ResetDirectory(settingsDirectory);
        ResetDirectory(workspaceDirectory);

        WorkspaceView? view = null;

        try {
            var settingsService = new SettingsService(settingsDirectory) {
                AutosaveEnabled = false,
                ConnectionStyle = ConnectionStyle.Orthogonal
            };
            view = new WorkspaceView();
            view.Configure(settingsService);
            var workspace = PlanEditorTestGraph.CreateWorkspace(workspaceDirectory);
            if (boundaryMode.HasValue) PlanEditorTestGraph.AddBoundaryGraph(workspace, boundaryMode.Value);
            view.LoadWorkspace(workspace);

            var window = new Window {
                Width = width,
                Height = height,
                Content = view
            };

            window.Show();
            window.UpdateLayout();
            view.GetVisualDescendants().OfType<PlanEditor>().Single().FitToContent();

            var editor = view.GetVisualDescendants().OfType<PlanEditor>().Single();
            if (diagnosticState != null) {
                var feedback = PlanEditorTestGraph.CreateDiagnosticFeedback(workspace.SelectedPlan!.Plan, diagnosticState);
                editor.EnableCalculation(new PlanCalculationStubService(feedback));
                await CalculationVisualTestSupport.WaitForFeedback(editor, feedback);
            } else {
                await CalculationVisualTestSupport.WaitForCalculation(view);
            }
            if (diagnosticState == "readable-zoom") {
                view.GetVisualDescendants().OfType<GridCanvas>().Single().SetViewport(40, 140, .8);
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
            }
            if (diagnosticState == "details") {
                var badge = view.GetVisualDescendants().OfType<NodeView>().Single(node => node.Node.InputPorts.Count == 0
                    && node.Node.OutputPorts.Count == 0).FindControl<CalculationIssueBadge>("NodeIssues")!;
                var button = Assert.IsType<Button>(badge.Content);
                ToolTip.SetShowDelay(button, 0);
                window.MouseMove(button.TranslatePoint(button.Bounds.Center, window)!.Value);
                Dispatcher.UIThread.RunJobs();
                Assert.True(badge.IsExpanded);
                window.UpdateLayout();
                // Capture the settled tooltip rather than its opening animation.
                await Task.Delay(300);
                Dispatcher.UIThread.RunJobs();
            } else if (diagnosticState == "settings") {
                view.FindControl<Button>("CalculationSettingsIssue")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                window.UpdateLayout();
            }

            await Verify(window)
                .UseDirectory("Snapshots")
                .UseMethodName(testName);
        } finally {
            if (view != null) {
                await Dispatcher.UIThread.InvokeAsync(view.UnloadWorkspace);
            }

            DeleteDirectory(settingsDirectory);
            DeleteDirectory(workspaceDirectory);
        }
    }

    private static async Task VerifyBoundaryDialog(bool supply, ThemeVariant theme, bool creating = false,
        bool invalid = false, bool showItemNames = true, string search = "", [CallerMemberName] string testName = "") {
        var path = Path.Combine("visual-test-workspaces", testName, supply.ToString());
        ResetDirectory(path);
        var application = Application.Current!;
        var originalTheme = application.RequestedThemeVariant;
        var workspace = PlanEditorTestGraph.CreateWorkspace(path);
        var model = new BoundaryEditorViewModel(workspace.Recipes, supply, creating ? null : "iron-ore", creating ? null : 2,
            showItemNames) { SearchText = search };
        if (invalid) {
            model.RateText = "-1";
            Assert.Null(model.Validate());
        }
        var action = creating ? "Add" : "Edit";
        var dialog = new BoundaryEditorDialog(
            $"{action} {(supply ? "external supply" : "production goal")}", model);
        try {
            application.RequestedThemeVariant = theme;
            await Verify(dialog).UseDirectory("Snapshots").UseFileName($"{nameof(PlanEditorVisualTests)}.{testName}_supply={supply}");
        } finally {
            await Dispatcher.UIThread.InvokeAsync(() => {
                dialog.Close();
                application.RequestedThemeVariant = originalTheme;
            });
            DeleteDirectory(path);
        }
    }

    private static void ResetDirectory(string path) {
        DeleteDirectory(path);
        Directory.CreateDirectory(path);
    }

    private static void DeleteDirectory(string path) {
        if (Directory.Exists(path)) {
            Directory.Delete(path, true);
        }
    }
}
