using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;
using System;
using System.IO;
using System.Linq;

namespace FactoryPlanner.UI.Tests.VisualTests;

/// <summary>
/// Opens the production WorkspaceView with the seeded graph in a headless
/// window so editor tests assert real mounted state instead of snapshots.
/// </summary>
internal sealed class PlanEditorStateFixture : IDisposable {
    private readonly string _root = Path.Combine("/tmp/opencode", "editor-state-" + Guid.NewGuid());
    private readonly ThemeVariant _originalTheme;

    public WorkspaceSession Session { get; private set; } = null!;
    public SettingsService Settings { get; private set; } = null!;
    public WorkspaceView View { get; private set; } = null!;
    public PlanEditor Editor { get; private set; } = null!;
    public GridCanvas Viewport { get; private set; } = null!;
    public Window Window { get; private set; } = null!;

    private PlanEditorStateFixture(double width, double height, ThemeVariant theme,
        ConnectionStyle connectionStyle, bool waypoint, bool machineSetup) {
        _originalTheme = Application.Current?.RequestedThemeVariant ?? ThemeVariant.Default;
        var settingsDirectory = Path.Combine(_root, "settings");
        var workspaceDirectory = Path.Combine(_root, "workspace");
        Directory.CreateDirectory(settingsDirectory);
        Directory.CreateDirectory(workspaceDirectory);
        Application.Current.RequestedThemeVariant = theme;

        Settings = new SettingsService(settingsDirectory) {
            AutosaveEnabled = false,
            ConnectionStyle = connectionStyle
        };
        View = new WorkspaceView();
        View.Configure(Settings);
        Session = machineSetup
            ? PlanEditorTestGraph.CreateMachineSetupWorkspace(workspaceDirectory)
            : PlanEditorTestGraph.CreateWorkspace(workspaceDirectory);
        if (waypoint) {
            Session.SelectedPlan!.Plan.Connections[0].Waypoints.Add(new Position(475, 350));
        }
        View.LoadWorkspace(Session);

        Window = new Window { Width = width, Height = height, Content = View };
        Window.Show();
        Flush();
        Editor = View.GetVisualDescendants().OfType<PlanEditor>().Single();
        Editor.FitToContent();
        Viewport = Editor.GetVisualDescendants().OfType<GridCanvas>().Single();
        Flush();
    }

    public static PlanEditorStateFixture Open(double width, double height, ThemeVariant theme,
        ConnectionStyle connectionStyle = ConnectionStyle.Orthogonal, bool waypoint = false, bool machineSetup = false) =>
        new(width, height, theme, connectionStyle, waypoint, machineSetup);

    public void EnableCalculation(PlanCalculationFeedback feedback) =>
        Editor.EnableCalculation(new PlanCalculationStubService(feedback));

    public Point Screen(Point world) => Viewport.TranslatePoint(new Point(
        world.X * Viewport.Zoom + Viewport.PanOffset.X,
        world.Y * Viewport.Zoom + Viewport.PanOffset.Y
    ), Window)!.Value;

    public Point Center(Control control) => control.TranslatePoint(
        new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), Window)!.Value;

    public void Click(Point position) {
        Window.MouseMove(position);
        Window.MouseDown(position, MouseButton.Left);
        Window.MouseUp(position, MouseButton.Left);
        Flush();
    }

    public void Drag(Point from, Point to) {
        Window.MouseDown(from, MouseButton.Left);
        Window.MouseMove(from + new Vector(10, 0));
        Window.MouseMove(to);
        Window.MouseUp(to, MouseButton.Left);
        Flush();
    }

    public void Flush() {
        Window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
    }

    public void Dispose() {
        Dispatcher.UIThread.InvokeAsync(View.UnloadWorkspace);
        Dispatcher.UIThread.RunJobs();
        Window.Close();
        Application.Current!.RequestedThemeVariant = _originalTheme;
        Directory.Delete(_root, true);
    }
}
