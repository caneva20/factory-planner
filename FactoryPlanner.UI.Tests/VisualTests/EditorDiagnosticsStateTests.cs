using Avalonia.Controls;
using Avalonia.Headless.XUnit;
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

namespace FactoryPlanner.UI.Tests.VisualTests;

/// <summary>
/// Editor-level calculation-diagnostics state, converted from the former
/// Diagnostics_Failure and Diagnostics_Settings snapshots.
/// </summary>
public sealed class EditorDiagnosticsStateTests {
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
        var failure = fixture.View.FindControl<TextBlock>("CalculationFailure")!;
        Assert.True(failure.IsVisible);
        Assert.Equal("Calculation failed.", failure.Text);
        Assert.All(fixture.View.GetVisualDescendants().OfType<CalculationIssueBadge>(),
            badge => Assert.False(badge.IsVisible));
        Assert.All(fixture.View.GetVisualDescendants().OfType<NodeView>(), nodeView => {
            Assert.Null(nodeView.FindControl<Border>("CalculationOutline")!.BorderBrush);
            if (nodeView.Node is RecipeNode) {
                var computed = nodeView.FindControl<TextBlock>("ComputedCountText")!;
                Assert.True(computed.IsVisible);
                Assert.Equal("1.5", computed.Text);
            }
        });
        Assert.All(fixture.View.GetVisualDescendants().OfType<ConnectionPathView>(),
            path => Assert.Null(path.IssueSeverity));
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
        Assert.False(fixture.View.FindControl<TextBlock>("CalculationFailure")!.IsVisible);
        Assert.All(fixture.View.GetVisualDescendants().OfType<CalculationIssueBadge>(),
            badge => Assert.False(badge.IsVisible));
        Assert.All(fixture.View.GetVisualDescendants().OfType<ConnectionPathView>(),
            path => Assert.Null(path.IssueSeverity));
        Assert.All(fixture.View.GetVisualDescendants().OfType<NodeView>(),
            nodeView => Assert.Null(nodeView.FindControl<Border>("CalculationOutline")!.BorderBrush));
    }
}
