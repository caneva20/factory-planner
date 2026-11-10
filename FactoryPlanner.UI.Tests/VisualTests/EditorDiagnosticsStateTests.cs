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
        fixture.EnableCalculation(new PlanCalculationFeedback(PlanCalculationStatus.Optimal, counts, []));
        await CalculationVisualTestSupport.WaitForStatus(fixture.View, "Calculated");

        fixture.EnableCalculation(PlanCalculationFeedback.Failure());
        await CalculationVisualTestSupport.WaitForStatus(fixture.View, "Calculation failed");

        Assert.Equal("Calculation failed", fixture.View.FindControl<TextBlock>("CalculationStatus")!.Text);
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
