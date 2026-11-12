using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class CalculationIssueBadgeTests {
    [AvaloniaTheory]
    [InlineData("Dark", PlanDiagnosticSeverity.Information, AppIconName.Information)]
    [InlineData("Light", PlanDiagnosticSeverity.Information, AppIconName.Information)]
    [InlineData("Dark", PlanDiagnosticSeverity.Warning, AppIconName.Alert)]
    [InlineData("Light", PlanDiagnosticSeverity.Warning, AppIconName.Alert)]
    [InlineData("Dark", PlanDiagnosticSeverity.Error, AppIconName.Error)]
    [InlineData("Light", PlanDiagnosticSeverity.Error, AppIconName.Error)]
    public void DetailsUseDistinctAccessibleIconsWithoutSeverityHeadings(string theme, PlanDiagnosticSeverity severity, AppIconName expectedIcon) {
        var diagnostic = new PlanDiagnostic("diagnostic", severity, "Review this recipe.", []);
        var message = CalculationIssueBadge.CreateMessage(diagnostic);
        var window = new Window {
            Content = message, Width = 300, Height = 100,
            RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light
        };
        window.Show();
        try {
            window.UpdateLayout();
            var text = Assert.Single(message.GetLogicalDescendants().OfType<TextBlock>());
            Assert.Equal(diagnostic.Message, text.Text);
            var icon = Assert.Single(message.GetLogicalDescendants().OfType<AppIcon>());
            Assert.Equal(expectedIcon, icon.Icon);
            Assert.NotNull(icon.Data);
            Assert.Equal(new Size(14, 14), icon.Bounds.Size);
            Assert.IsAssignableFrom<ISolidColorBrush>(icon.Foreground);
            Assert.Equal(severity.ToString(), AutomationProperties.GetName(icon));
            Assert.Equal($"{severity}: {diagnostic.Message}", AutomationProperties.GetHelpText(message));
            Assert.True(text.Bounds.Left >= icon.Bounds.Right + 8);
        } finally { window.Close(); }
    }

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
            Assert.Equal(["Missing input.", "Choose a recipe."], messages.GetLogicalDescendants().OfType<TextBlock>().Select(text => text.Text));
            Assert.Equal("Error: 2 calculation issues. Hover for details", AutomationProperties.GetName(button));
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
            Assert.Equal("Error: 1 calculation issue. Hover for details", Avalonia.Automation.AutomationProperties.GetName(button));

            badge.SetDiagnostics([]);
            Assert.False(badge.IsSeverityBound);
            Assert.Equal(string.Empty, Avalonia.Automation.AutomationProperties.GetName(button));
        } finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PortIssuesStayOnPortsAndDoNotChangeNodeOrItemColors() {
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
                Assert.False(view.FindControl<CalculationIssueBadge>("NodeIssues")!.IsVisible);
                Assert.All(ports, port => {
                    Assert.Equal(2, port.Diagnostics.Count);
                    var marker = Assert.IsType<Border>(port.DiagnosticAnchor);
                    Assert.Equal(new Avalonia.CornerRadius(0), marker.CornerRadius);
                    Assert.Equal(new Avalonia.Thickness(0), marker.BorderThickness);
                    var center = marker.TranslatePoint(new Avalonia.Point(3, 3), view)!.Value;
                    Assert.False(NodeLayout.GetBodyBounds(node).Contains(center));
                });
                Assert.DoesNotContain("calculation-error", view.NodeRoot.Classes);
                Assert.All(ports, port => {
                    Assert.Contains("calculation-error", port.Classes);
                    Assert.DoesNotContain("calculation-warning", port.Classes);
                    Assert.False(port.FindControl<Avalonia.Controls.Shapes.Path>("ItemTint")!.IsVisible);
                });
                Assert.Equal(colors, ports.Select(port => port.ItemBrush));
                view.SetCalculation(PlanningMode.TargetDriven, null, issues.Where(issue => issue.Severity == PlanDiagnosticSeverity.Warning).ToArray());
                Assert.All(ports, port => {
                    Assert.Equal(new Avalonia.CornerRadius(3), Assert.IsType<Border>(port.DiagnosticAnchor).CornerRadius);
                    Assert.Contains("calculation-warning", port.Classes);
                    Assert.DoesNotContain("calculation-error", port.Classes);
                });
                Assert.DoesNotContain("calculation-error", view.NodeRoot.Classes);
                Assert.DoesNotContain("calculation-warning", view.NodeRoot.Classes);
                window.UpdateLayout();
                view.SetCalculation(PlanningMode.TargetDriven, null, []);
                Assert.DoesNotContain("calculation-warning", view.NodeRoot.Classes);
                Assert.All(ports, port => {
                    Assert.DoesNotContain("calculation-warning", port.Classes);
                    Assert.DoesNotContain("calculation-error", port.Classes);
                    Assert.True(port.FindControl<Avalonia.Controls.Shapes.Path>("ItemTint")!.IsVisible);
                });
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
            Assert.Equal("Warning: 1 calculation issue. Hover for details", AutomationProperties.GetName(button));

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
    public void NodeAndPortDetailsKeepSeparateUniqueSourcesInEveryOrientation() {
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
                view.SetCalculation(PlanningMode.TargetDriven, null, [nodeIssue, inputIssue, outputIssue, inputIssue]);
                window.UpdateLayout();

                var nodeBadge = view.FindControl<CalculationIssueBadge>("NodeIssues")!;
                Assert.Equal([nodeIssue], nodeBadge.Diagnostics);
                var portBadges = view.GetVisualDescendants().OfType<NodePortView>().ToArray();
                Assert.Equal(2, portBadges.Length);
                Assert.All(portBadges, badge => Assert.Single(badge.Diagnostics));
                Assert.Contains(portBadges, badge => badge.Diagnostics.Contains(inputIssue));
                Assert.Contains(portBadges, badge => badge.Diagnostics.Contains(outputIssue));
                Assert.All(portBadges, port => {
                    Assert.Empty(port.GetVisualDescendants().OfType<CalculationIssueBadge>());
                    Assert.Empty(port.GetVisualDescendants().OfType<Button>());
                    Assert.False(port.DiagnosticAnchor.IsHitTestVisible);
                    Assert.False(port.DiagnosticAnchor.Focusable);
                    Assert.Equal(new Avalonia.Size(6, 6), port.DiagnosticAnchor.Bounds.Size);
                    Assert.True(port.FindControl<PathIcon>("ProductIcon")!.IsVisible);
                });
                Assert.True(nodeBadge.ClickToOpen);
                Assert.Null(ToolTip.GetTip(Assert.IsType<Button>(nodeBadge.Content)));
                Assert.True(CalculationIssueBadge.ContainsSource(nodeBadge.GetVisualDescendants().OfType<Button>().Single()));
                Assert.False(CalculationIssueBadge.ContainsSource(view));

                Assert.IsType<Button>(nodeBadge.Content).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(nodeBadge.IsExpanded);
                view.SetCalculation(PlanningMode.TargetDriven, null, new[] { nodeIssue, inputIssue, outputIssue }
                    .Select(diagnostic => new PlanDiagnostic(diagnostic.Code, diagnostic.Severity,
                        diagnostic.Message, diagnostic.Elements.ToArray())).ToArray());
                Assert.True(nodeBadge.IsExpanded);
                view.Rebuild();
                Assert.Same(nodeBadge, view.FindControl<CalculationIssueBadge>("NodeIssues"));
                Assert.True(nodeBadge.IsExpanded);

                view.SetCalculation(PlanningMode.TargetDriven, null, []);
                Assert.False(nodeBadge.IsExpanded);
                Assert.False(nodeBadge.IsVisible);
                Assert.All(view.GetVisualDescendants().OfType<CalculationIssueBadge>(), badge => Assert.False(badge.IsVisible));
            } finally {
                window.Close();
            }
        }
    }

    [AvaloniaFact]
    public void PortDetailsHandleManyIssuesAndDropReplacedPorts() {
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
                var badge = view.GetVisualDescendants().OfType<NodePortView>()
                    .Single(badge => badge.Diagnostics.Any(diagnostic => diagnostic.Elements.Any(element => element.PortId == inputs[0].Id)));
                Assert.Equal(12, badge.Diagnostics.Count);
                Assert.True(badge.DiagnosticAnchor.IsVisible);
                node.InputPorts[0] = new InputPort("Replacement");
                view.Rebuild();
                window.UpdateLayout();
                Assert.Null(badge.GetVisualParent());
                var currentBadges = view.GetVisualDescendants().OfType<NodePortView>().ToArray();
                Assert.Equal(60, currentBadges.Sum(current => current.Diagnostics.Count));
                Assert.DoesNotContain(currentBadges.SelectMany(current => current.Diagnostics), diagnostic => diagnostic.Elements.Any(element => element.PortId == inputs[0].Id));
                var obsoletePortAndConnection = new PlanDiagnostic("mixed", PlanDiagnosticSeverity.Warning, "Mixed ownership.",
                    [new(node.Id, inputs[0].Id), new(node.Id, ConnectionId: Guid.NewGuid())]);
                view.SetCalculation(PlanningMode.TargetDriven, null, [obsoletePortAndConnection]);
                Assert.All(currentBadges, current => { Assert.Empty(current.Diagnostics); Assert.False(current.DiagnosticAnchor.IsVisible); });
            } finally {
                window.Close();
            }
        }
    }

    private static PlanDiagnostic Issue(string code, PlanElementReference element) =>
        new(code, PlanDiagnosticSeverity.Warning, code, [element]);
}
