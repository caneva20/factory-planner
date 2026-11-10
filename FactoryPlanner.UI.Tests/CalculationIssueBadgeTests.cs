using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class CalculationIssueBadgeTests {
    [AvaloniaFact]
    public void BadgeStaysCompactAndKeepsMessagesInHoverTooltip() {
        var badge = new CalculationIssueBadge();
        var window = new Window { Content = badge };
        window.Show();
        try {
            PlanDiagnostic[] diagnostics = [
                new("warning", PlanDiagnosticSeverity.Warning, "Missing input.", []),
                new("error", PlanDiagnosticSeverity.Error, "Choose a recipe.", [])
            ];
            badge.SetDiagnostics(diagnostics);
            window.UpdateLayout();
            Assert.False(badge.IsExpanded);
            var button = Assert.IsType<Button>(badge.Content);
            Assert.Equal("E 2", button.Content);
            Assert.Equal(24, button.Height);
            var messages = Assert.IsType<StackPanel>(Assert.IsType<ToolTip>(ToolTip.GetTip(button)).Content);
            Assert.Equal(["Warning: Missing input.", "Error: Choose a recipe."], messages.Children.OfType<TextBlock>().Select(text => text.Text));
            badge.SetDiagnostics(diagnostics.ToArray());
            Assert.Equal("E 2", Assert.IsType<Button>(badge.Content).Content);
            Assert.Equal(diagnostics, badge.Diagnostics);
            badge.SetDiagnostics([]);
            Assert.False(badge.IsVisible);
        } finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ClearingDiagnosticsReleasesTheSeverityBrushesAndName() {
        var badge = new CalculationIssueBadge();
        var window = new Window { Content = badge };
        window.Show();
        try {
            badge.SetDiagnostics([new("error", PlanDiagnosticSeverity.Error, "Choose a recipe.", [])]);
            var button = Assert.IsType<Button>(badge.Content);
            Assert.True(badge.IsSeverityBound);
            Assert.Equal("Error: 1 calculation issues. Hover for details", Avalonia.Automation.AutomationProperties.GetName(button));

            badge.SetDiagnostics([]);
            Assert.False(badge.IsSeverityBound);
            Assert.Equal(string.Empty, Avalonia.Automation.AutomationProperties.GetName(button));
        } finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CompactPortIndicatorsStaySeparateAndSeverityDoesNotChangeItemColors() {
        foreach (var orientation in Enum.GetValues<NodeOrientation>()) {
            var inputs = Enumerable.Range(0, 3).Select(index => new InputPort($"Input {index}")).ToList();
            var outputs = Enumerable.Range(0, 3).Select(index => new OutputPort($"Output {index}")).ToList();
            var node = new RecipeNode("machine", "recipe", default) {
                Orientation = orientation, InputPorts = [.. inputs], OutputPorts = [.. outputs]
            };
            var view = new NodeView { Node = node, OnPortPositionUpdated = (_, _) => { } };
            var canvas = new Canvas();
            canvas.Children.Add(view);
            var window = new Window { Content = canvas };
            window.Show();
            try {
                var ports = view.GetVisualDescendants().OfType<NodePortView>().ToArray();
                var colors = ports.Select(port => port.ItemBrush).ToArray();
                var issues = inputs.Cast<NodePort>().Concat(outputs).SelectMany(port => new[] {
                    new PlanDiagnostic("warning", PlanDiagnosticSeverity.Warning, "Review input.", [new(node.Id, port.Id)]),
                    new PlanDiagnostic("error", PlanDiagnosticSeverity.Error, "Input is unavailable.", [new(node.Id, port.Id)])
                }).ToArray();
                view.SetCalculation(PlanningMode.TargetDriven, null, issues);
                window.UpdateLayout();
                var badges = view.FindControl<Canvas>("PortIssues")!.Children.OfType<CalculationIssueBadge>().ToArray();
                Assert.All(badges, badge => Assert.IsType<string>(Assert.IsType<Button>(badge.Content).Content));
                var bounds = badges.Select(badge => new Avalonia.Rect(Canvas.GetLeft(badge), Canvas.GetTop(badge),
                    badge.Bounds.Width, badge.Bounds.Height)).ToArray();
                for (var index = 0; index < bounds.Length; index++)
                    for (var other = index + 1; other < bounds.Length; other++) Assert.False(bounds[index].Intersects(bounds[other]));
                if (PortSideExtensions.InputSide(orientation) == PortSide.Right) {
                    foreach (var input in inputs) {
                        var badge = Assert.Single(badges.Where(badge => badge.Diagnostics[0].Elements.Any(element => element.PortId == input.Id)));
                        Assert.Equal(NodeLayout.GetPortBounds(node, input).Right - 4, Canvas.GetLeft(badge) + badge.Bounds.Width, 3);
                    }
                }
                Assert.All(ports, port => Assert.Contains("calculation-error", port.Classes));
                Assert.Equal(colors, ports.Select(port => port.ItemBrush));
                view.SetCalculation(PlanningMode.TargetDriven, null, issues.Where(issue => issue.Severity == PlanDiagnosticSeverity.Warning).ToArray());
                Assert.All(ports, port => { Assert.DoesNotContain("calculation-error", port.Classes); Assert.Contains("calculation-warning", port.Classes); });
                window.UpdateLayout();
                Assert.All(badges, badge => {
                    Assert.InRange(Canvas.GetLeft(badge), 0, NodeLayout.GetSize(node).Width - badge.Bounds.Width);
                });
                view.SetCalculation(PlanningMode.TargetDriven, null, []);
                Assert.All(ports, port => { Assert.DoesNotContain("calculation-warning", port.Classes); Assert.DoesNotContain("calculation-error", port.Classes); });
                Assert.Equal(colors, ports.Select(port => port.ItemBrush));
            } finally { window.Close(); }
        }
    }

    [AvaloniaFact]
    public void HoverDetailsPreserveUnchangedFeedbackAndCloseWhenClearedOrDetached() {
        var badge = new CalculationIssueBadge();
        var host = new StackPanel();
        host.Children.Add(badge);
        var window = new Window { Content = host };
        window.Show();
        try {
            Assert.False(badge.IsVisible);
            PlanDiagnostic[] diagnostics = [new("warning", PlanDiagnosticSeverity.Warning, "Missing input.", [])];
            badge.SetDiagnostics(diagnostics);
            window.UpdateLayout();
            var button = Assert.IsType<Button>(badge.Content);
            Assert.Equal("W 1", button.Content);
            Assert.Contains("Warning: 1 calculation issues", AutomationProperties.GetName(button));

            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(badge.IsExpanded);
            ToolTip.SetIsOpen(button, true);
            Assert.True(badge.IsExpanded);
            badge.SetDiagnostics(diagnostics.ToArray());
            Assert.True(badge.IsExpanded);
            ToolTip.SetIsOpen(button, false);
            Assert.False(badge.IsExpanded);

            ToolTip.SetIsOpen(button, true);
            badge.SetDiagnostics([]);
            Assert.False(badge.IsExpanded);
            Assert.False(badge.IsVisible);
            badge.SetDiagnostics(diagnostics);
            ToolTip.SetIsOpen(button, true);
            host.Children.Remove(badge);
            Assert.False(badge.IsExpanded);
        } finally {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void BadgeUsesHighestSeverityAndTotalCount() {
        var badge = new CalculationIssueBadge();
        badge.SetDiagnostics([
            new("warning", PlanDiagnosticSeverity.Warning, "Warning.", []),
            new("error", PlanDiagnosticSeverity.Error, "Error.", [])
        ]);
        Assert.Equal("E 2", Assert.IsType<Button>(badge.Content).Content);
        badge.SetDiagnostics([new("info", PlanDiagnosticSeverity.Information, "Information.", [])]);
        Assert.Equal("I 1", Assert.IsType<Button>(badge.Content).Content);
    }

    [Fact]
    public void CombinedReferencesKeepPortOwnershipWhileConnectionOnlyReferencesStayOnConnections() {
        var node = Guid.NewGuid();
        var otherNode = Guid.NewGuid();
        var port = Guid.NewGuid();
        var connection = Guid.NewGuid();
        var nodeIssue = Issue("node", new(node));
        var portIssue = Issue("port", new(node, port, connection));
        var connectionIssue = Issue("connection", new(node, ConnectionId: connection));
        var unrelatedIssue = Issue("other", new(otherNode));
        PlanDiagnostic[] diagnostics = [nodeIssue, portIssue, connectionIssue, unrelatedIssue];

        Assert.Equal([nodeIssue, portIssue], CalculationDiagnosticTargets.ForNode(diagnostics, node));
        Assert.Equal([connectionIssue], CalculationDiagnosticTargets.ForConnection(diagnostics, connection));
        Assert.Empty(CalculationDiagnosticTargets.ForConnection(diagnostics, Guid.NewGuid()));
    }

    [AvaloniaFact]
    public void NodeAndPortBadgesKeepSeparateSourcesInEveryOrientation() {
        foreach (var orientation in Enum.GetValues<NodeOrientation>()) {
            var input = new InputPort("Ore");
            var output = new OutputPort("Plate");
            var node = new RecipeNode("machine", "recipe", new Position(100, 100)) {
                Orientation = orientation, InputPorts = [input], OutputPorts = [output]
            };
            var view = new NodeView { Node = node, OnPortPositionUpdated = (_, _) => { } };
            var canvas = new Canvas();
            canvas.Children.Add(view);
            var window = new Window { Width = 800, Height = 600, Content = canvas };
            window.Show();
            try {
                var nodeIssue = Issue("node", new(node.Id));
                var inputIssue = Issue("input", new(node.Id, input.Id));
                var outputIssue = Issue("output", new(node.Id, output.Id, Guid.NewGuid()));
                view.SetCalculation(PlanningMode.TargetDriven, null, [nodeIssue, inputIssue, outputIssue]);
                window.UpdateLayout();

                var nodeBadge = view.FindControl<CalculationIssueBadge>("NodeIssues")!;
                Assert.Equal([nodeIssue], nodeBadge.Diagnostics);
                var portHost = view.FindControl<Canvas>("PortIssues")!;
                var badges = portHost.Children.OfType<CalculationIssueBadge>().ToArray();
                Assert.Equal(2, badges.Length);
                Assert.Equal([inputIssue], badges[0].Diagnostics);
                Assert.Equal([outputIssue], badges[1].Diagnostics);
                Assert.All(badges, badge => {
                    Assert.True(badge.IsVisible);
                    Assert.True(double.IsFinite(Canvas.GetLeft(badge)));
                    Assert.True(double.IsFinite(Canvas.GetTop(badge)));
                    Assert.InRange(Canvas.GetLeft(badge), 0, NodeLayout.GetSize(node).Width - badge.Bounds.Width);
                });
                Assert.True(CalculationIssueBadge.ContainsSource(nodeBadge.GetVisualDescendants().OfType<Button>().Single()));
                Assert.False(CalculationIssueBadge.ContainsSource(view));

                ToolTip.SetIsOpen(Assert.IsType<Button>(badges[0].Content), true);
                view.SetCalculation(PlanningMode.TargetDriven, null, [nodeIssue, inputIssue, outputIssue]);
                Assert.Same(badges[0], portHost.Children[0]);
                Assert.True(badges[0].IsExpanded);
                view.Rebuild();
                Assert.Same(badges[0], portHost.Children[0]);
                Assert.True(badges[0].IsExpanded);

                view.SetCalculation(PlanningMode.TargetDriven, null, []);
                Assert.False(badges[0].IsExpanded);
                Assert.False(nodeBadge.IsVisible);
                Assert.All(view.GetVisualDescendants().OfType<CalculationIssueBadge>(), badge => Assert.False(badge.IsVisible));
            } finally {
                window.Close();
            }
        }
    }

    [AvaloniaFact]
    public void AdjacentPortBadgesFitMultipleDigitCountsAndDropReplacedPorts() {
        foreach (var orientation in Enum.GetValues<NodeOrientation>()) {
            var inputs = Enumerable.Range(0, 3).Select(index => new InputPort($"Input {index}")).ToList();
            var outputs = Enumerable.Range(0, 3).Select(index => new OutputPort($"Output {index}")).ToList();
            var node = new RecipeNode("machine", "recipe", default) {
                Orientation = orientation, InputPorts = [.. inputs], OutputPorts = [.. outputs]
            };
            var view = new NodeView { Node = node, OnPortPositionUpdated = (_, _) => { } };
            var canvas = new Canvas();
            canvas.Children.Add(view);
            var window = new Window { Width = 900, Height = 700, Content = canvas };
            window.Show();
            try {
                var diagnostics = inputs.Cast<NodePort>().Concat(outputs).SelectMany(port => Enumerable.Range(0, 12)
                    .Select(index => Issue($"issue-{index}", new(node.Id, port.Id)))).ToArray();
                view.SetCalculation(PlanningMode.TargetDriven, null, diagnostics);
                window.UpdateLayout();
                var host = view.FindControl<Canvas>("PortIssues")!;
                var badges = host.Children.OfType<CalculationIssueBadge>().ToArray();
                Assert.Equal(6, badges.Length);
                var bounds = badges.Select(badge => new Avalonia.Rect(Canvas.GetLeft(badge), Canvas.GetTop(badge),
                    badge.Bounds.Width, badge.Bounds.Height)).ToArray();
                for (var index = 0; index < badges.Length; index++) {
                    Assert.Equal("W 12", Assert.IsType<Button>(badges[index].Content).Content);
                    Assert.InRange(bounds[index].Left, 0, NodeLayout.GetSize(node).Width - bounds[index].Width);
                    for (var other = index + 1; other < badges.Length; other++) Assert.False(bounds[index].Intersects(bounds[other]));
                }
                var removed = badges[0];
                ToolTip.SetIsOpen(Assert.IsType<Button>(removed.Content), true);
                node.InputPorts[0] = new InputPort("Replacement");
                view.Rebuild();
                Assert.DoesNotContain(removed, host.Children);
                Assert.Empty(removed.Diagnostics);
                Assert.False(removed.IsExpanded);
                Assert.Equal(5, host.Children.Count);
            } finally {
                window.Close();
            }
        }
    }

    private static PlanDiagnostic Issue(string code, PlanElementReference element) =>
        new(code, PlanDiagnosticSeverity.Warning, code, [element]);
}
