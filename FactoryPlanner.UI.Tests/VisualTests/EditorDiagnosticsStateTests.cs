using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Views;
using FactoryPlanner.UI.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Tests.VisualTests;

/// <summary>
/// Editor-level calculation-diagnostics state, converted from the former
/// Diagnostics_Failure and Diagnostics_Settings snapshots.
/// </summary>
public sealed class EditorDiagnosticsStateTests {
    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task NodeDetailsDismissWithoutChangingGraphState(string theme) {
        using var fixture = PlanEditorStateFixture.Open(1100, 720,
            theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light);
        var feedback = PlanEditorTestGraph.CreateDiagnosticFeedback(fixture.Session.SelectedPlan!.Plan, "details");
        fixture.EnableCalculation(feedback);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, feedback);
        fixture.Flush();
        var node = fixture.View.GetVisualDescendants().OfType<NodeView>()
            .Single(view => view.Node.InputPorts.Count == 0 && view.Node.OutputPorts.Count == 0);
        var badge = node.FindControl<CalculationIssueBadge>("NodeIssues")!;
        var trigger = Assert.IsType<Button>(badge.Content);
        Assert.Equal(Color.Parse("#503A36"), Assert.IsAssignableFrom<ISolidColorBrush>(
            node.FindControl<Border>("HeaderBar")!.Background).Color);
        Assert.Equal(Color.Parse("#413434"), Assert.IsAssignableFrom<ISolidColorBrush>(node.TileHost.Background).Color);
        Assert.Equal(Color.Parse("#39434B"), Assert.IsAssignableFrom<ISolidColorBrush>(trigger.Background).Color);
        var pan = fixture.Viewport.PanOffset;
        var position = node.Node.Position;

        trigger.Focus();
        trigger.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        fixture.Flush();
        Assert.True(badge.IsExpanded);
        var close = fixture.Window.GetVisualDescendants().OfType<IconButton>()
            .Single(button => button.Label == "Close diagnostics");
        Assert.DoesNotContain(fixture.Window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Node diagnostics");
        Assert.Equal("Error: 1 calculation issue. Open details", Avalonia.Automation.AutomationProperties.GetName(trigger));
        close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        fixture.Flush();
        Assert.False(badge.IsExpanded);
        Assert.True(trigger.IsFocused);

        trigger.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        fixture.Flush();
        fixture.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
        fixture.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
        fixture.Flush();
        Assert.False(badge.IsExpanded);

        trigger.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        fixture.Flush();
        Assert.True(badge.IsExpanded);
        fixture.Click(new Avalonia.Point(1090, 50));
        Assert.False(badge.IsExpanded);
        Assert.Equal(pan, fixture.Viewport.PanOffset);
        Assert.Equal(position, node.Node.Position);
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task PortDetailsUseMarkerDwellAndKeyboardWithoutTakingPortInput(string theme) {
        using var fixture = PlanEditorStateFixture.Open(1100, 720,
            theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light);
        var node = fixture.Session.SelectedPlan!.Plan.Nodes.First(node => node.InputPorts.Count > 0);
        var port = (FactoryPlanner.Models.Ports.NodePort)node.InputPorts[0];
        var issue = new PlanDiagnostic(PlanDiagnosticCodes.MissingSupply, PlanDiagnosticSeverity.Warning,
            "No supply connected. Using unlimited supply.", [new(node.Id, port.Id)]);
        var feedback = new PlanCalculationFeedback(PlanCalculationStatus.InvalidPlan,
            new Dictionary<Guid, decimal>(), [issue]);
        fixture.EnableCalculation(feedback);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, feedback);
        fixture.Flush();
        var nodeView = fixture.View.GetVisualDescendants().OfType<NodeView>().Single(view => view.Node == node);
        var portView = nodeView.PortViews.Single(view => view.Diagnostics.Count > 0);
        var marker = portView.DiagnosticAnchor;
        Assert.False(nodeView.FindControl<CalculationIssueBadge>("NodeIssues")!.IsVisible);
        Assert.DoesNotContain("calculation-warning", nodeView.NodeRoot.Classes);
        var pan = fixture.Viewport.PanOffset;
        var position = node.Position;
        var center = marker.TranslatePoint(new Rect(marker.Bounds.Size).Center, fixture.Window)!.Value;
        var outsidePort = center - new Vector(0, 9);
        Assert.False(new Rect(portView.Bounds.Size).Contains(fixture.Window.TranslatePoint(outsidePort, portView)!.Value));
        fixture.Window.MouseMove(outsidePort);
        await PumpFor(fixture, 250);
        Assert.False(fixture.Editor.PortDiagnosticPopup.IsOpen);
        Assert.False(ToolTip.GetServiceEnabled(portView));
        fixture.Window.MouseMove(center + new Vector(9, 0));
        var movement = Stopwatch.StartNew();
        var moves = 0;
        while (!fixture.Editor.PortDiagnosticPopup.IsOpen && movement.ElapsedMilliseconds < 1000) {
            fixture.Window.MouseMove(center + new Vector(moves++ % 2 == 0 ? 8 : 9, 0));
            await PumpFor(fixture, 40);
        }
        var details = fixture.Editor.PortDiagnosticPopup;
        Assert.True(details.IsOpen);
        Assert.True(details.ShouldUseOverlayLayer);
        Assert.Same(fixture.Window, TopLevel.GetTopLevel(details.Child));
        Assert.False(details.Child!.IsHitTestVisible);
        Assert.True(details.Child.IsEffectivelyVisible);
        Assert.True(details.Child.Bounds.Width > 0);
        Assert.NotNull(Assert.IsType<Border>(details.Child).Background);
        Assert.Equal(1, details.Child.Opacity);
        Assert.True(new Rect(details.Child.Bounds.Size).Contains(
            fixture.Window.TranslatePoint(center - new Vector(0, 9), details.Child)!.Value));
        await PumpFor(fixture, 600);
        Assert.True(details.IsOpen);
        foreach (var offset in new[] { new Vector(-9, -9), new Vector(9, -9), new Vector(9, 9), new Vector(-9, 9), default }) {
            fixture.Window.MouseMove(center + offset);
            await PumpFor(fixture, 40);
            Assert.True(details.IsOpen);
            Assert.True(details.Child.IsEffectivelyVisible);
        }
        var detailsCenter = details.Child.TranslatePoint(new Rect(details.Child.Bounds.Size).Center, fixture.Window)!.Value;
        Assert.DoesNotContain(fixture.Window.GetInputElementsAt(detailsCenter), element =>
            element is Visual visual && (ReferenceEquals(visual, details.Child) || details.Child.IsVisualAncestorOf(visual)));
        fixture.Flush();
        Assert.Equal(pan, fixture.Viewport.PanOffset);
        Assert.Equal(position, node.Position);
        var popup = details.Child.GetLogicalDescendants().OfType<TextBlock>().Select(text => text.Text).ToArray();
        Assert.Equal(issue.Message, Assert.Single(popup));
        var icon = Assert.Single(details.Child.GetLogicalDescendants().OfType<AppIcon>());
        Assert.Equal(AppIconName.Alert, icon.Icon);
        Assert.Equal("Warning", Avalonia.Automation.AutomationProperties.GetName(icon));
        Assert.DoesNotContain(issue.Code, popup);
        fixture.Window.MouseMove(center + new Vector(11, 0));
        fixture.Flush();
        Assert.False(fixture.Editor.PortDiagnosticPopup.IsOpen);
        Assert.True(ToolTip.GetServiceEnabled(portView));
        Assert.Equal(portView.ProductName, ToolTip.GetTip(portView));

        portView.Focus(NavigationMethod.Tab);
        fixture.Flush();
        Assert.True(fixture.Editor.PortDiagnosticPopup.IsOpen);
        fixture.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
        fixture.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.False(fixture.Editor.PortDiagnosticPopup.IsOpen);

        fixture.Editor.Focus();
        portView.Focus(NavigationMethod.Tab);
        Assert.True(fixture.Editor.PortDiagnosticPopup.IsOpen);
        fixture.Window.MouseDown(center, MouseButton.Left);
        fixture.Flush();
        Assert.False(fixture.Editor.PortDiagnosticPopup.IsOpen);
        Assert.True(portView.IsPending);
        fixture.Window.MouseMove(center + new Vector(1, 0));
        fixture.Window.MouseUp(center + new Vector(1, 0), MouseButton.Left);
        await PumpFor(fixture, 500);
        Assert.False(fixture.Editor.PortDiagnosticPopup.IsOpen);
        fixture.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
        fixture.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
        fixture.Flush();
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task PortDetailsCancelPendingDwellAndCleanUpChangedOrDetachedPorts(string theme) {
        using var fixture = PlanEditorStateFixture.Open(1100, 720,
            theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light);
        var nodeView = fixture.View.GetVisualDescendants().OfType<NodeView>().First(view => view.Node.InputPorts.Count > 0);
        var port = nodeView.PortViews.First(view => view.IsInput);
        var issue = new PlanDiagnostic("port-warning", PlanDiagnosticSeverity.Warning,
            "Input has no supply.", [new(nodeView.Node.Id, ((FactoryPlanner.Models.Ports.NodePort)nodeView.Node.InputPorts[0]).Id)]);
        var feedback = new PlanCalculationFeedback(PlanCalculationStatus.InvalidPlan, new Dictionary<Guid, decimal>(), [issue]);
        fixture.EnableCalculation(feedback);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, feedback);
        fixture.Flush();
        var marker = port.DiagnosticAnchor;
        var center = marker.TranslatePoint(new Rect(marker.Bounds.Size).Center, fixture.Window)!.Value;

        fixture.Window.MouseMove(center);
        await PumpFor(fixture, 100);
        fixture.Window.MouseMove(center + new Vector(11, 0));
        await PumpFor(fixture, 500);
        Assert.False(fixture.Editor.PortDiagnosticPopup.IsOpen);
        Assert.True(ToolTip.GetServiceEnabled(port));

        fixture.Window.MouseMove(center);
        await PumpFor(fixture, 100);
        fixture.Viewport.ZoomIn();
        await PumpFor(fixture, 500);
        Assert.False(fixture.Editor.PortDiagnosticPopup.IsOpen);
        Assert.True(ToolTip.GetServiceEnabled(port));

        port.Focus(NavigationMethod.Tab);
        Assert.True(fixture.Editor.PortDiagnosticPopup.IsOpen);
        port.SetDiagnostics([issue with { Message = issue.Message }]);
        Assert.True(fixture.Editor.PortDiagnosticPopup.IsOpen);
        port.SetDiagnostics([issue with { Message = "Supply changed." }]);
        Assert.False(fixture.Editor.PortDiagnosticPopup.IsOpen);
        Assert.True(ToolTip.GetServiceEnabled(port));

        fixture.Editor.Focus();
        port.Focus(NavigationMethod.Tab);
        Assert.True(fixture.Editor.PortDiagnosticPopup.IsOpen);
        nodeView.Rebuild();
        fixture.Flush();
        Assert.False(fixture.Editor.PortDiagnosticPopup.IsOpen);
        Assert.True(ToolTip.GetServiceEnabled(port));

        var replacement = nodeView.PortViews.First(view => view.IsInput);
        replacement.SetDiagnostics([issue]);
        replacement.Focus(NavigationMethod.Tab);
        Assert.True(fixture.Editor.PortDiagnosticPopup.IsOpen);
        fixture.Editor.Dispose();
        Assert.False(fixture.Editor.PortDiagnosticPopup.IsOpen);
        Assert.True(ToolTip.GetServiceEnabled(replacement));
        fixture.Window.MouseMove(center);
        await PumpFor(fixture, 500);
        Assert.False(fixture.Editor.PortDiagnosticPopup.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData("Dark", PlanDiagnosticSeverity.Warning, 1100)]
    [InlineData("Light", PlanDiagnosticSeverity.Warning, 1100)]
    [InlineData("Dark", PlanDiagnosticSeverity.Error, 1100)]
    [InlineData("Light", PlanDiagnosticSeverity.Error, 1100)]
    [InlineData("Dark", PlanDiagnosticSeverity.Warning, 720)]
    [InlineData("Light", PlanDiagnosticSeverity.Warning, 720)]
    [InlineData("Dark", PlanDiagnosticSeverity.Error, 720)]
    [InlineData("Light", PlanDiagnosticSeverity.Error, 720)]
    public async Task PortSeverityTintPreservesItemSocketAndInteractionOutline(string theme, PlanDiagnosticSeverity severity, int width) {
        using var fixture = PlanEditorStateFixture.Open(width, 720,
            theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light);
        var node = fixture.Session.SelectedPlan!.Plan.Nodes.First(node => node.InputPorts.Count > 0);
        var modelPort = (FactoryPlanner.Models.Ports.NodePort)node.InputPorts[0];
        var issue = new PlanDiagnostic("port-severity", severity, "Input has no supply.", [new(node.Id, modelPort.Id)]);
        var feedback = new PlanCalculationFeedback(PlanCalculationStatus.InvalidPlan, new Dictionary<Guid, decimal>(), [issue]);
        fixture.EnableCalculation(feedback);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, feedback);
        fixture.Flush();
        var port = fixture.View.GetVisualDescendants().OfType<NodePortView>().Single(view => view.Diagnostics.Count > 0);
        var housing = port.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single(path => path.Classes.Contains("port-background"));
        var socket = port.FindControl<Border>("Socket")!;
        var socketColor = Assert.IsAssignableFrom<ISolidColorBrush>(socket.BorderBrush).Color;
        var expected = Color.Parse(severity == PlanDiagnosticSeverity.Error ? "#503A36" : "#494034");
        Assert.Equal(expected, Assert.IsAssignableFrom<ISolidColorBrush>(housing.Fill).Color);
        Assert.False(port.FindControl<Avalonia.Controls.Shapes.Path>("ItemTint")!.IsVisible);
        var center = port.DiagnosticAnchor.TranslatePoint(new Rect(port.DiagnosticAnchor.Bounds.Size).Center, fixture.Window)!.Value;
        fixture.Window.MouseMove(center);
        await PumpFor(fixture, 550);
        Assert.True(port.IsPointerOver);
        Assert.Equal(expected, Assert.IsAssignableFrom<ISolidColorBrush>(housing.Fill).Color);
        Assert.Equal(socketColor, Assert.IsAssignableFrom<ISolidColorBrush>(socket.BorderBrush).Color);
        port.IsHighlighted = true;
        fixture.Flush();
        Assert.Equal(Color.Parse("#E2BC77"), Assert.IsAssignableFrom<ISolidColorBrush>(port.FindControl<Avalonia.Controls.Shapes.Path>("Outline")!.Stroke).Color);
        Assert.Equal(expected, Assert.IsAssignableFrom<ISolidColorBrush>(housing.Fill).Color);
        Assert.True(fixture.Editor.PortDiagnosticPopup.Child!.IsEffectivelyVisible);
    }

    private static async Task PumpFor(PlanEditorStateFixture fixture, int milliseconds) {
        var elapsed = Stopwatch.StartNew();
        while (elapsed.ElapsedMilliseconds < milliseconds) {
            await Task.Delay(10);
            fixture.Flush();
        }
    }

    [AvaloniaTheory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task FooterNavigatesOnlyUniquePlanIssuesAndKeepsUnchangedDetailsOpen(string theme) {
        using var fixture = PlanEditorStateFixture.Open(1100, 720,
            theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light);
        var node = fixture.Session.SelectedPlan!.Plan.Nodes[0];
        var settings = new PlanDiagnostic(PlanDiagnosticCodes.InvalidSettings, PlanDiagnosticSeverity.Error,
            "Review the planning objective.", []);
        var planIssue = new PlanDiagnostic("plan-warning", PlanDiagnosticSeverity.Warning,
            "Review plan configuration.", []);
        var graphIssue = new PlanDiagnostic("graph-warning", PlanDiagnosticSeverity.Warning,
            "Review graph configuration.", []);
        var nodeIssue = new PlanDiagnostic("node-warning", PlanDiagnosticSeverity.Warning,
            "Review this node.", [new(node.Id)]);
        var feedback = new PlanCalculationFeedback(PlanCalculationStatus.InvalidPlan, new Dictionary<Guid, decimal>(),
            [settings, planIssue, settings, graphIssue, nodeIssue]) {
            Graphs = [new(PlanCalculationStatus.InvalidPlan, [node.Id], [graphIssue, nodeIssue])]
        };
        fixture.EnableCalculation(feedback);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, feedback);
        fixture.Flush();

        var notices = fixture.View.FindControl<Button>("PlanNotices")!;
        var previous = fixture.View.FindControl<Button>("PreviousPlanNotice")!;
        var next = fixture.View.FindControl<Button>("NextPlanNotice")!;
        var position = fixture.View.FindControl<TextBlock>("PlanNoticePosition")!;
        var recovery = fixture.View.FindControl<Button>("CalculationSettingsIssue")!;
        var detail = fixture.View.FindControl<ContentControl>("PlanDiagnosticDetail")!;
        Assert.True(fixture.View.FindControl<Border>("CalculationStatusBar")!.IsEffectivelyVisible);
        Assert.Equal("2 plan issues", notices.Content);
        var graphFrame = Assert.Single(fixture.View.GetVisualDescendants().OfType<GraphIssueFrame>());
        Assert.True(graphFrame.Badge.IsEffectivelyVisible);
        Assert.Contains(graphIssue, graphFrame.Badge.Diagnostics);
        var graphTrigger = Assert.IsType<Button>(graphFrame.Badge.Content);
        ToolTip.SetIsOpen(graphTrigger, true);
        Assert.True(graphFrame.Badge.IsExpanded);
        ToolTip.SetIsOpen(graphTrigger, false);
        notices.Flyout!.ShowAt(notices);
        fixture.Flush();
        Assert.Equal("1 of 2", position.Text);
        Assert.False(previous.IsEnabled);
        Assert.True(next.IsEnabled);
        Assert.True(recovery.IsEffectivelyVisible);
        Assert.Equal([settings.Message], detail.GetLogicalDescendants()
            .OfType<TextBlock>().Select(text => text.Text));

        next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("2 of 2", position.Text);
        Assert.True(previous.IsEnabled);
        Assert.False(next.IsEnabled);
        Assert.False(recovery.IsVisible);
        Assert.Equal([planIssue.Message], detail.GetLogicalDescendants()
            .OfType<TextBlock>().Select(text => text.Text));
        next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("2 of 2", position.Text);

        var repeated = new PlanCalculationFeedback(feedback.Status, new Dictionary<Guid, decimal>(),
            feedback.Diagnostics.Select(diagnostic => new PlanDiagnostic(diagnostic.Code, diagnostic.Severity,
                diagnostic.Message, diagnostic.Elements.ToArray())).ToArray()) { Graphs = feedback.Graphs };
        fixture.EnableCalculation(repeated);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, repeated);
        Assert.True(notices.Flyout.IsOpen);
        Assert.Equal("2 of 2", position.Text);
        previous.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        previous.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("1 of 2", position.Text);

        var healthy = new PlanCalculationFeedback(PlanCalculationStatus.Optimal, new Dictionary<Guid, decimal>(), []);
        fixture.EnableCalculation(healthy);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, healthy);
        Assert.False(notices.Flyout.IsOpen);
        Assert.False(notices.IsVisible);
        Assert.False(fixture.View.FindControl<Border>("CalculationStatusBar")!.IsVisible);
    }

    [AvaloniaFact]
    public async Task CalculationFailureClearsNodeAndConnectionIssueState() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Light);
        var counts = fixture.Session.SelectedPlan!.Plan.Nodes.ToDictionary(node => node.Id, _ => 1.5m);
        var calculated = new PlanCalculationFeedback(PlanCalculationStatus.Optimal, counts, []);
        fixture.EnableCalculation(calculated);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, calculated);

        var broken = PlanCalculationFeedback.Failure();
        fixture.EnableCalculation(broken);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, broken);

        Assert.False(fixture.View.FindControl<Button>("CalculationSettingsIssue")!.IsVisible);
        // A global failure is reported on the status bar instead of on any element, and the last
        // computed counts stay on the nodes until a result carries new values.
        var failure = fixture.View.FindControl<Button>("PlanNotices")!;
        Assert.True(failure.IsEffectivelyVisible);
        Assert.Equal("1 plan issue", failure.Content);
        Assert.All(fixture.View.GetVisualDescendants().OfType<CalculationIssueBadge>(),
            badge => Assert.False(badge.IsVisible));
        Assert.All(fixture.View.GetVisualDescendants().OfType<NodeView>(), nodeView => {
            Assert.DoesNotContain("calculation-warning", nodeView.NodeRoot.Classes);
            Assert.DoesNotContain("calculation-error", nodeView.NodeRoot.Classes);
            if (nodeView.Node is RecipeNode) {
                var computed = nodeView.FindControl<TextBlock>("ComputedCountText")!;
                Assert.True(computed.IsVisible);
                Assert.Equal("1.5", computed.Text);
            }
        });
        Assert.All(fixture.View.GetVisualDescendants().OfType<ConnectionPathView>(),
            path => Assert.Null(path.IssueSeverity));
    }

    [AvaloniaTheory]
    [InlineData("Dark", 1100)]
    [InlineData("Light", 1100)]
    [InlineData("Dark", 720)]
    [InlineData("Light", 720)]
    public async Task FooterOnlyShowsAttentionNotAlreadyVisibleElsewhere(string theme, int width) {
        using var fixture = PlanEditorStateFixture.Open(width, 720,
            theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light);
        var sidebar = fixture.View.FindControl<WorkspaceSidebar>("Sidebar")!;
        var model = Assert.IsType<WorkspaceSidebarViewModel>(sidebar.DataContext);
        var bar = fixture.View.FindControl<Border>("CalculationStatusBar")!;
        var notices = fixture.View.FindControl<Button>("PlanNotices")!;
        var node = fixture.Session.SelectedPlan!.Plan.Nodes[0];
        var graphIssue = new PlanDiagnostic("graph-warning", PlanDiagnosticSeverity.Warning, "Review graph.", []);
        var information = new PlanDiagnostic("information", PlanDiagnosticSeverity.Information, "Calculation completed.", []);
        var canvasOnly = new PlanCalculationFeedback(PlanCalculationStatus.InvalidPlan, new Dictionary<Guid, decimal>(),
            [information, graphIssue, new("node-warning", PlanDiagnosticSeverity.Warning, "Review node.", [new(node.Id)])]) {
            Graphs = [new(PlanCalculationStatus.InvalidPlan, [node.Id], [graphIssue])]
        };
        fixture.EnableCalculation(canvasOnly);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, canvasOnly);
        Assert.False(bar.IsVisible);

        var feedback = new PlanCalculationFeedback(PlanCalculationStatus.InvalidPlan, new Dictionary<Guid, decimal>(), [
            information,
            new(PlanDiagnosticCodes.InvalidSettings, PlanDiagnosticSeverity.Error, "Choose a compatible objective.", []),
            new("global-warning", PlanDiagnosticSeverity.Warning, "Review plan configuration.", [])
        ]);
        fixture.EnableCalculation(feedback);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, feedback);
        Assert.Equal("2 plan issues", notices.Content);
            model.ActiveActivity = WorkspaceSidebarActivity.WorkspaceSettings;
        fixture.Flush();
        Assert.True(sidebar.FindControl<TextBlock>("SettingsCalculationError")!.IsEffectivelyVisible);
        Assert.True(bar.IsEffectivelyVisible);
        Assert.Equal("1 plan issue", notices.Content);
        notices.Flyout!.ShowAt(notices);
        fixture.Flush();
        Assert.Equal(["Review plan configuration."],
            fixture.View.FindControl<ContentControl>("PlanDiagnosticDetail")!.GetLogicalDescendants()
                .OfType<TextBlock>().Select(text => text.Text));
        model.IsActivityPanelVisible = false;
        Assert.Equal("2 plan issues", notices.Content);
        Assert.False(notices.Flyout.IsOpen);

        var infoOnly = new PlanCalculationFeedback(PlanCalculationStatus.Optimal, new Dictionary<Guid, decimal>(), [information]);
        fixture.EnableCalculation(infoOnly);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, infoOnly);
        Assert.False(bar.IsVisible);
    }

    [AvaloniaFact]
    public async Task OnlyGraphsWithProblemsGetAFrameAroundTheirNodes() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark);
        var nodes = fixture.Session.SelectedPlan!.Plan.Nodes;
        var broken = nodes.Take(2).ToArray();
        var feedback = new PlanCalculationFeedback(PlanCalculationStatus.Infeasible, new Dictionary<Guid, decimal>(), []) {
            Graphs = [
                new(PlanCalculationStatus.Infeasible, broken.Select(node => node.Id).ToArray(),
                    [new(PlanDiagnosticCodes.MissingSupply, PlanDiagnosticSeverity.Error, "Supply is short.", [new(broken[0].Id)])]),
                new(PlanCalculationStatus.Optimal, [nodes[2].Id], [])
            ]
        };
        fixture.EnableCalculation(feedback);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, feedback);

        var frame = Assert.Single(fixture.View.GetVisualDescendants().OfType<GraphIssueFrame>());
        Assert.Equal("No feasible solution", frame.StatusText);
        Assert.True(frame.Badge.IsVisible);
        Assert.False(fixture.View.FindControl<Border>("CalculationStatusBar")!.IsVisible);
        Assert.True(Canvas.GetLeft(frame) < broken.Min(node => node.Position.X));
        Assert.True(Canvas.GetTop(frame) < broken.Min(node => node.Position.Y));

        var healthy = new PlanCalculationFeedback(PlanCalculationStatus.Optimal, new Dictionary<Guid, decimal>(), []) {
            Graphs = [new(PlanCalculationStatus.Optimal, broken.Select(node => node.Id).ToArray(), [])]
        };
        fixture.EnableCalculation(healthy);
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, healthy);
        Assert.Empty(fixture.View.GetVisualDescendants().OfType<GraphIssueFrame>());
    }

    [AvaloniaFact]
    public async Task InvalidSettingsFeedbackSurfacesOnTheSidebarInsteadOfElements() {
        using var fixture = PlanEditorStateFixture.Open(720, 480, ThemeVariant.Dark);
        var feedback = new PlanCalculationFeedback(PlanCalculationStatus.InvalidPlan, new Dictionary<Guid, decimal>(),
            [new(PlanDiagnosticCodes.InvalidSettings, PlanDiagnosticSeverity.Error,
                "The planning objective is not valid for this planning mode.", [])]);
        fixture.EnableCalculation(feedback);
        // Pump until the stub's feedback itself is applied: the bind-time solve of the seeded graph
        // reports the same "Incomplete plan" status, so a status-text wait alone cannot tell the
        // two instances apart.
        await CalculationVisualTestSupport.WaitForFeedback(fixture.Editor, feedback);

        Assert.True(fixture.View.FindControl<Button>("CalculationSettingsIssue")!.IsVisible);
        Assert.Equal("1 plan issue", fixture.View.FindControl<Button>("PlanNotices")!.Content);
        Assert.All(fixture.View.GetVisualDescendants().OfType<CalculationIssueBadge>(),
            badge => Assert.False(badge.IsVisible));
        Assert.All(fixture.View.GetVisualDescendants().OfType<ConnectionPathView>(),
            path => Assert.Null(path.IssueSeverity));
        Assert.All(fixture.View.GetVisualDescendants().OfType<NodeView>(),
            nodeView => Assert.DoesNotContain("calculation-error", nodeView.NodeRoot.Classes));
    }
}
