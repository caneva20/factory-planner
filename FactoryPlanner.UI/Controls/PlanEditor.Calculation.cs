using Avalonia.Controls;
using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Services;
using System;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor {
    private PlanCalculationCoordinator? _calculation;

    public void EnableCalculation(IPlanCalculationService service) {
        _calculation?.Dispose();
        _calculation = new PlanCalculationCoordinator(_planSession, service, PlanCalculationExecutor.Shared);
        _calculation.FeedbackChanged += ApplyCalculation;
        _calculation.Invalidate();
    }

    private void ApplyCalculation(PlanCalculationFeedback? feedback) {
        CalculationPanel.IsVisible = _planSession.Plan.Nodes.Count > 0;
        CalculationStatus.Text = feedback?.Status switch {
            null => "Calculating…",
            PlanCalculationStatus.Optimal => "Calculated",
            PlanCalculationStatus.Feasible => "Feasible",
            PlanCalculationStatus.InvalidPlan => "Incomplete plan",
            PlanCalculationStatus.Infeasible => "No feasible solution",
            PlanCalculationStatus.Unbounded => "Unbounded plan",
            _ => "Calculation failed"
        };
        CalculationMessages.Children.Clear();
        if (feedback != null) {
            foreach (var diagnostic in feedback.Diagnostics) {
                var text = new TextBlock { Text = diagnostic.Message, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
                ToolTip.SetTip(text, diagnostic.Code);
                CalculationMessages.Children.Add(text);
            }
        }
        foreach (var (node, view) in _nodeViews) {
            var count = feedback != null && feedback.MachineCounts.TryGetValue(node.Id, out var computed)
                ? computed : (decimal?)null;
            view.SetCalculation(_planSession.Plan.Settings.Mode, count,
                feedback?.Diagnostics.Where(diagnostic => diagnostic.Elements.Any(element => element.NodeId == node.Id)).ToArray() ?? []);
        }
    }
}
