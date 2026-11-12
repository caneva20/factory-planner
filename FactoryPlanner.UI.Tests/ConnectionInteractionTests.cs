using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Models;
using FactoryPlanner.Calculation;
using FactoryPlanner.Persistence;
using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class ConnectionInteractionTests {
    [AvaloniaFact]
    public async Task DiagnosticMarkerDoesNotInterceptSuccessfulPortDragging() {
        using var fixture = new EditorFixture(ConnectionStyle.Orthogonal, connect: false);
        var source = fixture.Connection.OutputNode;
        var issue = new PlanDiagnostic("port-warning", PlanDiagnosticSeverity.Warning,
            "Output needs a consumer.", [new(source.Id, ((FactoryPlanner.Models.Ports.NodePort)fixture.Connection.OutputPort).Id)]);
        var feedback = new PlanCalculationFeedback(PlanCalculationStatus.InvalidPlan, new Dictionary<Guid, decimal>(), [issue]);
        fixture.Editor.EnableCalculation(new DiagnosticService(feedback));
        await WaitForFeedback(fixture, feedback);
        var views = fixture.Editor.GetVisualDescendants().OfType<NodePortView>().ToArray();
        var output = Assert.Single(views, port => port.Diagnostics.Count > 0);
        var input = Assert.Single(views, port => port.IsInput && port.ProductName == output.ProductName);
        var marker = output.DiagnosticAnchor;
        var from = marker.TranslatePoint(new Rect(marker.Bounds.Size).Center, fixture.Window)!.Value;
        // The exposed edge is clear of the node body's overlap.
        var to = input.TranslatePoint(new Point(10, input.Bounds.Height / 2), fixture.Window)!.Value;
        output.Focus(NavigationMethod.Tab);
        Assert.True(fixture.Editor.PortDiagnosticPopup.IsOpen);
        fixture.Window.MouseMove(from);
        fixture.Window.MouseDown(from, MouseButton.Left);
        Assert.False(fixture.Editor.PortDiagnosticPopup.IsOpen);
        Assert.True(output.IsPending);
        fixture.Window.MouseMove(from + new Vector(10, 0));
        fixture.Window.MouseMove(to);
        fixture.Flush();
        fixture.Window.MouseUp(to, MouseButton.Left);
        fixture.Flush();
        var connection = Assert.Single(fixture.Session.SelectedPlan!.Plan.Connections);
        Assert.Same(fixture.Connection.OutputPort, connection.OutputPort);
        Assert.Same(fixture.Connection.InputPort, connection.InputPort);
        Assert.True(output.IsConnected);
        Assert.True(input.IsConnected);
        Assert.False(fixture.Editor.PortDiagnosticPopup.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData(.5)]
    [InlineData(1)]
    public async Task DiagnosticBadgePointerInputDoesNotEditOrPanTheGraph(double diagnosticZoom) {
        using var fixture = new EditorFixture(ConnectionStyle.Orthogonal);
        var plan = fixture.Session.SelectedPlan!;
        fixture.Editor.SetViewport(new PlanViewportState { PlanId = plan.Plan.Id, PanX = 280, PanY = 180, Zoom = diagnosticZoom });
        fixture.Flush();
        var source = plan.Plan.Nodes[0];
        plan.SelectionService.Select(source);
        var feedback = new PlanCalculationFeedback(PlanCalculationStatus.InvalidPlan, new Dictionary<Guid, decimal>(), [
            new("node", PlanDiagnosticSeverity.Warning, "Review machine.", [new(source.Id)]),
            new("port", PlanDiagnosticSeverity.Warning, "Review output.", [new(source.Id, ((FactoryPlanner.Models.Ports.NodePort)fixture.Connection.OutputPort).Id)]),
            new("connection", PlanDiagnosticSeverity.Error, "Review connection.", [new(source.Id, ConnectionId: fixture.Connection.Id)])
        ]);
        fixture.Editor.EnableCalculation(new DiagnosticService(feedback));
        await WaitForFeedback(fixture, feedback);
        var badges = fixture.Editor.GetVisualDescendants().OfType<CalculationIssueBadge>().Where(badge => badge.IsVisible).ToArray();
        Assert.Equal(2, badges.Length);
        var diagnosticPort = Assert.Single(fixture.Editor.GetVisualDescendants().OfType<NodePortView>(), port => port.Diagnostics.Count > 0);
        Assert.True(diagnosticPort.DiagnosticAnchor.IsVisible);
        Assert.Empty(diagnosticPort.GetVisualDescendants().OfType<CalculationIssueBadge>());
        var viewport = fixture.Editor.GetVisualDescendants().OfType<GridCanvas>().Single();
        var pan = viewport.PanOffset;
        var zoom = viewport.Zoom;
        var position = source.Position;
        foreach (var badge in badges) {
            var button = Assert.IsType<Button>(badge.Content);
            ToolTip.SetShowDelay(button, 0);
            var point = button.TranslatePoint(button.Bounds.Center, fixture.Window)!.Value;
            fixture.Window.MouseMove(point);
            fixture.Flush();
            Assert.Equal(!badge.ClickToOpen, badge.IsExpanded);
            fixture.Window.MouseMove(new Point(1, 1));
            fixture.Flush();
            Assert.False(badge.IsExpanded);
            fixture.Window.MouseWheel(point, new Vector(0, 1));
            fixture.Window.MouseDown(point, MouseButton.Middle);
            fixture.Window.MouseMove(point + new Vector(10, 10));
            fixture.Window.MouseUp(point + new Vector(10, 10), MouseButton.Middle);
            fixture.Click(point);
            fixture.Flush();
            if (badge.ClickToOpen) Assert.True(badge.IsExpanded);
            Assert.Equal(pan, viewport.PanOffset);
            Assert.Equal(zoom, viewport.Zoom);
            Assert.Equal(position, source.Position);
            Assert.Same(source, Assert.Single(plan.SelectionService.SelectedNodes));
            Assert.Empty(fixture.Connection.Waypoints);
            ToolTip.SetIsOpen(button, false);
            if (badge.ClickToOpen) button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        }
    }

    [AvaloniaFact]
    public async Task ConnectionDiagnosticFollowsReroutesAndClosesWhenItsEndpointIsDeleted() {
        using var fixture = new EditorFixture(ConnectionStyle.Orthogonal);
        var source = fixture.Session.SelectedPlan!.Plan.Nodes[0];
        var feedback = new PlanCalculationFeedback(PlanCalculationStatus.InvalidPlan, new Dictionary<Guid, decimal>(), [
            new("connection", PlanDiagnosticSeverity.Error, "Review connection.", [new(source.Id, ConnectionId: fixture.Connection.Id)])
        ]);
        fixture.Editor.EnableCalculation(new DiagnosticService(feedback));
        await WaitForFeedback(fixture, feedback);
        var canvas = fixture.Editor.GetVisualDescendants().OfType<WorldCanvas>().Single();
        var badge = Assert.Single(canvas.Children.OfType<CalculationIssueBadge>());
        var path = Assert.Single(fixture.Editor.GetVisualDescendants().OfType<ConnectionPathView>());
        var itemColor = path.Accent;
        Assert.Equal(PlanDiagnosticSeverity.Error, path.IssueSeverity);
        var original = path.IssueAnchor;
        void AssertCentered() {
            var anchor = Assert.IsType<Point>(path.IssueAnchor);
            Assert.Equal(anchor.X, Canvas.GetLeft(badge) + badge.DesiredSize.Width / 2, 3);
            Assert.Equal(anchor.Y - badge.DesiredSize.Height / 2, Canvas.GetTop(badge), 3);
            Assert.IsType<string>(Assert.IsType<Button>(badge.Content).Content);
        }
        AssertCentered();
        fixture.Connection.Waypoints.Add(new Position(450, 350));
        fixture.Editor.SetConnectionStyle(ConnectionStyle.Curved);
        fixture.Flush();
        Assert.NotEqual(original, path.IssueAnchor);
        AssertCentered();
        fixture.Editor.SetViewport(new PlanViewportState { PlanId = fixture.Session.SelectedPlan.Plan.Id, PanX = 30, PanY = 40, Zoom = .8 });
        fixture.Flush();
        AssertCentered();
        fixture.Editor.SetViewport(new PlanViewportState { PlanId = fixture.Session.SelectedPlan.Plan.Id, PanX = 30, PanY = 40, Zoom = .5 });
        fixture.Flush();
        AssertCentered();
        Assert.Equal(itemColor, path.Accent);
        Assert.Equal(PlanDiagnosticSeverity.Error, path.IssueSeverity);
        var warning = feedback with { Diagnostics = [feedback.Diagnostics[0] with { Severity = PlanDiagnosticSeverity.Warning }] };
        fixture.Editor.EnableCalculation(new DiagnosticService(warning));
        await WaitForFeedback(fixture, warning);
        Assert.Equal(PlanDiagnosticSeverity.Warning, path.IssueSeverity);
        Assert.Equal(itemColor, path.Accent);
        var cleared = feedback with { Diagnostics = [] };
        fixture.Editor.EnableCalculation(new DiagnosticService(cleared));
        await WaitForFeedback(fixture, cleared);
        Assert.Null(path.IssueSeverity);
        Assert.False(badge.IsVisible);
        fixture.Editor.EnableCalculation(new DiagnosticService(feedback));
        await WaitForFeedback(fixture, feedback);
        ToolTip.SetIsOpen(Assert.IsType<Button>(badge.Content), true);
        Assert.True(badge.IsExpanded);
        fixture.Session.SelectedPlan.SelectionService.Select(source);
        fixture.Editor.Focus();
        fixture.Window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
        fixture.Flush();
        Assert.Empty(fixture.Session.SelectedPlan.Plan.Connections);
        Assert.DoesNotContain(badge, canvas.Children);
        Assert.Empty(badge.Diagnostics);
        Assert.False(badge.IsExpanded);
    }

    private static async Task WaitForFeedback(EditorFixture fixture, PlanCalculationFeedback feedback) {
        for (var attempt = 0; attempt < 200 && !ReferenceEquals(fixture.Editor.CalculationFeedback, feedback); attempt++) {
            await Task.Delay(10);
            fixture.Flush();
        }
        Assert.Same(feedback, fixture.Editor.CalculationFeedback);
        fixture.Flush();
    }

    private sealed class DiagnosticService(PlanCalculationFeedback feedback) : IPlanCalculationService {
        private sealed record Input : IPlanCalculationInput;
        public IPlanCalculationInput Capture(Plan plan) => new Input();
        public PlanCalculationFeedback Calculate(IPlanCalculationInput input) => feedback;
    }

    [AvaloniaTheory]
    [InlineData(-1000, 0, .8)]
    [InlineData(0, -400, 1.5)]
    [InlineData(-1000, -400, .4)]
    public void NegativeWorldSupportsMarqueeSelectionAndNodeDragging(double x, double y, double zoom) {
        using var fixture = new EditorFixture(ConnectionStyle.Orthogonal, new Position(x, y));
        fixture.Editor.SetViewport(new PlanViewportState {
            PlanId = fixture.Session.SelectedPlan!.Plan.Id,
            PanX = 50 - x * zoom, PanY = 50 - y * zoom, Zoom = zoom
        });
        fixture.Flush();
        var plan = fixture.Session.SelectedPlan;
        var source = plan.Plan.Nodes[0];
        var size = NodeLayout.GetSize(source);
        fixture.Window.MouseDown(fixture.Screen(new Point(x - 20, y - 20)), MouseButton.Left);
        var end = fixture.Screen(new Point(x + size.Width + 20, y + size.Height + 20));
        fixture.Window.MouseMove(end);
        fixture.Window.MouseUp(end, MouseButton.Left);
        fixture.Flush();
        Assert.Same(source, Assert.Single(plan.SelectionService.SelectedNodes));

        var center = NodeLayout.GetBodyBounds(source).Center + new Vector(x, y);
        fixture.Window.MouseDown(fixture.Screen(center), MouseButton.Left);
        fixture.Window.MouseMove(fixture.Screen(center + new Vector(25, 50)));
        fixture.Window.MouseUp(fixture.Screen(center + new Vector(25, 50)), MouseButton.Left);
        fixture.Flush();
        Assert.Equal(x + 25, source.Position.X, 3);
        Assert.Equal(y + 50, source.Position.Y, 3);
        Assert.Empty(fixture.Window.OwnedWindows);
    }

    [AvaloniaTheory]
    [InlineData(-1000, 0, .8)]
    [InlineData(0, -400, 1.5)]
    [InlineData(-1000, -400, .4)]
    public void NegativeWorldSupportsHoverInsertionAndWaypointDragging(double x, double y, double zoom) {
        using var fixture = new EditorFixture(ConnectionStyle.Orthogonal, new Position(x, y));
        fixture.Editor.SetViewport(new PlanViewportState {
            PlanId = fixture.Session.SelectedPlan!.Plan.Id,
            PanX = 50 - x * zoom, PanY = 50 - y * zoom, Zoom = zoom
        });
        fixture.Flush();
        var screen = fixture.Screen(fixture.ConnectionMiddle);
        fixture.Window.MouseMove(screen);
        fixture.Flush();
        var path = Assert.Single(fixture.Editor.GetVisualDescendants().OfType<ConnectionPathView>());
        Assert.NotNull(path.InsertionPreview);
        fixture.Click(screen);
        fixture.Flush();
        Assert.Single(fixture.Connection.Waypoints);
        var destination = fixture.ConnectionMiddle + new Vector(25, 50);
        fixture.Window.MouseDown(screen, MouseButton.Left);
        fixture.Window.MouseMove(fixture.Screen(destination));
        fixture.Window.MouseUp(fixture.Screen(destination), MouseButton.Left);
        fixture.Flush();
        var point = Assert.Single(fixture.Connection.Waypoints);
        Assert.Equal(destination.X, point.X, 3);
        Assert.Equal(destination.Y, point.Y, 3);
        var moved = fixture.Screen(new Point(point.X, point.Y));
        fixture.Window.MouseDown(moved, MouseButton.Right);
        fixture.Window.MouseUp(moved, MouseButton.Right);
        fixture.Flush();
        Assert.Empty(fixture.Connection.Waypoints);
    }

    [AvaloniaTheory]
    [InlineData(ConnectionStyle.Orthogonal)]
    [InlineData(ConnectionStyle.Curved)]
    [InlineData(ConnectionStyle.AutoRoutedOrthogonal)]
    public void SingleClickAddsPointWithoutOpeningRecipePicker(ConnectionStyle style) {
        using var fixture = new EditorFixture(style);
        var position = fixture.Screen(fixture.ConnectionMiddle);
        fixture.Window.MouseMove(position);
        fixture.Flush();
        var path = Assert.Single(fixture.Editor.GetVisualDescendants().OfType<ConnectionPathView>());
        var preview = Assert.IsType<Point>(path.InsertionPreview);
        fixture.Click(position);
        fixture.Flush();

        Assert.Single(fixture.Connection.Waypoints);
        Assert.Equal(new Position(preview.X, preview.Y), fixture.Connection.Waypoints[0]);
        Assert.Null(path.InsertionPreview);
        Assert.Single(fixture.Editor.GetVisualDescendants().OfType<ConnectionWaypointHandle>());
        Assert.Equal(PlanSessionState.Dirty, fixture.Session.SelectedPlan!.State);
        Assert.Empty(fixture.Window.OwnedWindows);
        Assert.Equal(2, fixture.Session.SelectedPlan.Plan.Nodes.Count);
    }

    [AvaloniaFact]
    public void HoverPreviewsInsertionAndClearsAwayFromPath() {
        using var fixture = new EditorFixture(ConnectionStyle.Orthogonal);
        var path = Assert.Single(fixture.Editor.GetVisualDescendants().OfType<ConnectionPathView>());
        fixture.Window.MouseMove(fixture.Screen(fixture.ConnectionMiddle));
        fixture.Flush();
        Assert.Equal(fixture.ConnectionMiddle, path.InsertionPreview);
        Assert.Empty(fixture.Connection.Waypoints);
        fixture.Window.MouseMove(fixture.Screen(new Point(450, 400)));
        fixture.Flush();
        Assert.Null(path.InsertionPreview);
    }

    [AvaloniaFact]
    public void RightClickRemovesPointImmediatelyWithoutDeletingNodes() {
        using var fixture = new EditorFixture(ConnectionStyle.Orthogonal);
        var screen = fixture.Screen(fixture.ConnectionMiddle);
        fixture.Click(screen);
        fixture.Flush();
        fixture.Session.SelectedPlan!.SelectionService.Select(fixture.Session.SelectedPlan.Plan.Nodes[0]);
        fixture.Window.MouseDown(screen, MouseButton.Right);
        fixture.Window.MouseUp(screen, MouseButton.Right);
        fixture.Flush();
        Assert.Empty(fixture.Connection.Waypoints);
        Assert.Empty(fixture.Editor.GetVisualDescendants().OfType<ConnectionWaypointHandle>());
        Assert.Equal(2, fixture.Session.SelectedPlan.Plan.Nodes.Count);
    }

    [AvaloniaFact]
    public void HoverExposesExistingPointsAndTargetsStayLargeAfterZoom() {
        using var fixture = new EditorFixture(ConnectionStyle.Orthogonal);
        fixture.Connection.Waypoints.Add(new Position(fixture.ConnectionMiddle.X, fixture.ConnectionMiddle.Y));
        fixture.Editor.SetConnectionStyle(ConnectionStyle.Orthogonal);
        fixture.Window.MouseMove(fixture.Screen(fixture.ConnectionMiddle + new Vector(-40, 0)));
        fixture.Flush();
        var handle = Assert.Single(fixture.Editor.GetVisualDescendants().OfType<ConnectionWaypointHandle>());
        Assert.Single(fixture.Connection.Waypoints);
        foreach (var zoom in new[] { .4, 1.5 }) {
            fixture.Editor.SetViewport(new PlanViewportState { PlanId = fixture.Session.SelectedPlan!.Plan.Id, PanX = 0, PanY = 0, Zoom = zoom });
            fixture.Flush();
            Assert.Equal(24, handle.Width * zoom, 6);
            var center = new Point(Canvas.GetLeft(handle) + handle.Width / 2, Canvas.GetTop(handle) + handle.Height / 2);
            Assert.Equal(fixture.ConnectionMiddle, center);
        }
    }

    [AvaloniaFact]
    public void DoubleClickDoesNotAddTwoPointsOrOpenRecipePicker() {
        using var fixture = new EditorFixture(ConnectionStyle.Orthogonal);
        var screen = fixture.Screen(fixture.ConnectionMiddle);
        fixture.Click(screen);
        fixture.Click(screen);
        fixture.Flush();
        Assert.Single(fixture.Connection.Waypoints);
        Assert.Empty(fixture.Window.OwnedWindows);
    }

    [AvaloniaFact]
    public void DragAndDeleteUseWorldCoordinatesAndDoNotDeleteSelectedNodes() {
        using var fixture = new EditorFixture(ConnectionStyle.AutoRoutedOrthogonal);
        fixture.Editor.SetViewport(new PlanViewportState { PlanId = fixture.Session.SelectedPlan!.Plan.Id, PanX = 70, PanY = 30, Zoom = .8 });
        fixture.Click(fixture.Screen(fixture.ConnectionMiddle));
        fixture.Flush();
        var handle = Assert.Single(fixture.Editor.GetVisualDescendants().OfType<ConnectionWaypointHandle>());
        var destination = fixture.ConnectionMiddle + new Vector(25, 125);
        fixture.Window.MouseDown(fixture.Screen(fixture.ConnectionMiddle), MouseButton.Left);
        fixture.Window.MouseMove(fixture.Screen(destination));
        fixture.Window.MouseUp(fixture.Screen(destination), MouseButton.Left);
        fixture.Flush();

        Assert.Equal(new Position(destination.X, destination.Y), Assert.Single(fixture.Connection.Waypoints));
        Assert.Equal(PlanSessionState.Dirty, fixture.Session.SelectedPlan.State);
        fixture.Session.SelectedPlan.SelectionService.Select(fixture.Session.SelectedPlan.Plan.Nodes[0]);
        handle.Focus();
        fixture.Window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
        fixture.Flush();
        Assert.Empty(fixture.Connection.Waypoints);
        Assert.Equal(2, fixture.Session.SelectedPlan.Plan.Nodes.Count);
    }

    [AvaloniaFact]
    public void SwitchingStylePreservesPointsAndSavedPointsCanBeDiscarded() {
        using var fixture = new EditorFixture(ConnectionStyle.Orthogonal);
        var point = new Position(fixture.ConnectionMiddle.X, fixture.ConnectionMiddle.Y);
        fixture.Connection.Waypoints.Add(point);
        fixture.Session.MarkPlanDirty(fixture.Session.SelectedPlan!.Plan.Id);
        fixture.Session.SaveSelectedPlan();
        foreach (var style in Enum.GetValues<ConnectionStyle>()) fixture.Editor.SetConnectionStyle(style);
        Assert.Equal([point], fixture.Connection.Waypoints);

        fixture.Connection.Waypoints[0] = new Position(-100, -200);
        fixture.Session.MarkPlanDirty(fixture.Session.SelectedPlan.Plan.Id);
        fixture.Editor.Dispose();
        fixture.Session.DiscardPlan(fixture.Session.SelectedPlan.Plan.Id);
        Assert.Equal([point], fixture.Session.SelectedPlan.Plan.Connections[0].Waypoints);
        var reopened = WorkspaceSession.Open(new WorkspaceRepository(fixture.Session.RootPath));
        Assert.Equal([point], reopened.SelectedPlan!.Plan.Connections[0].Waypoints);
    }

    private sealed class EditorFixture : IDisposable {
        private readonly string _directory = Path.Combine("/tmp/opencode", "connection-tests-" + Guid.NewGuid());
        public WorkspaceSession Session { get; }
        public PlanEditor Editor { get; }
        public Window Window { get; }
        public NodeConnection Connection { get; }
        public Point ConnectionMiddle { get; }

        public EditorFixture(ConnectionStyle style, Position offset = default, bool connect = true) {
            var game = TestDefinitions.Standard;
            var repository = new WorkspaceRepository(_directory);
            repository.SaveTestManifest(new FactoryWorkspace(Guid.NewGuid(), "Routing", game), null, []);
            Session = WorkspaceSession.Open(repository);
            var planSession = Session.CreateDraft("Connections");
            var source = Session.Recipes.CreateNode(Session.Recipes.Choices.Single(choice => choice.RecipeId == "smelt"), offset);
            var target = Session.Recipes.CreateNode(Session.Recipes.Choices.Single(choice => choice.RecipeId == "press"), new Position(700 + offset.X, offset.Y));
            planSession.Plan.Nodes.AddRange([source, target]);
            Connection = new NodeConnection(source, source.OutputPorts[0], target, target.InputPorts[0]);
            if (connect) planSession.Plan.Connections.Add(Connection);
            Session.SaveSelectedPlan();
            var settings = new SettingsService(Path.Combine(_directory, "settings")) { ConnectionStyle = style };
            Editor = new PlanEditor(planSession, Session.Recipes, settings);
            Editor.SetSnapToGrid(false);
            Window = new Window { Width = 1100, Height = 720, Content = Editor };
            Window.Show();
            Flush();
            var start = NodeLayout.GetPortAnchorOffset(source, source.OutputPorts[0]) + new Vector(offset.X, offset.Y);
            var end = NodeLayout.GetPortAnchorOffset(target, target.InputPorts[0]) + new Vector(target.Position.X, target.Position.Y);
            ConnectionMiddle = new Point((start.X + end.X) / 2, start.Y);
        }

        public Point Screen(Point world) {
            var viewport = Editor.GetVisualDescendants().OfType<GridCanvas>().Single();
            return viewport.TranslatePoint(new Point(world.X * viewport.Zoom + viewport.PanOffset.X,
                world.Y * viewport.Zoom + viewport.PanOffset.Y), Window)!.Value;
        }

        public void Click(Point position) {
            Window.MouseDown(position, MouseButton.Left);
            Window.MouseUp(position, MouseButton.Left);
        }

        public void Flush() {
            Window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }

        public void Dispose() {
            Editor.Dispose();
            Window.Close();
            Directory.Delete(_directory, true);
        }
    }
}
