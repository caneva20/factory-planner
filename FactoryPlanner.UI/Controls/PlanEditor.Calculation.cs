using Avalonia.Controls;
using Avalonia;
using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Services;
using System;
using System.Linq;
using System.Collections.Generic;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor {
    private PlanCalculationCoordinator? _calculation;
    private readonly Dictionary<NodeConnection, CalculationIssueBadge> _connectionIssues = [];
    public event Action<PlanCalculationFeedback?>? CalculationFeedbackChanged;
    public PlanCalculationFeedback? CalculationFeedback { get; private set; }

    public void EnableCalculation(IPlanCalculationService service) {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _calculation?.Dispose();
        _calculation = new PlanCalculationCoordinator(_planSession, service, PlanCalculationExecutor.Shared);
        _calculation.FeedbackChanged += ApplyCalculation;
        _calculation.Invalidate();
    }

    private void ApplyCalculation(PlanCalculationFeedback? feedback) {
        CalculationFeedback = feedback;
        var diagnostics = feedback?.Diagnostics ?? [];
        foreach (var (node, view) in _nodeViews) {
            var count = feedback != null && feedback.MachineCounts.TryGetValue(node.Id, out var computed)
                ? computed : (decimal?)null;
            view.SetCalculation(_planSession.Plan.Settings.Mode, count,
                CalculationDiagnosticTargets.ForNode(diagnostics, node.Id));
        }
        foreach (var (connection, path) in _paths) {
            var issues = CalculationDiagnosticTargets.ForConnection(diagnostics, connection.Id);
            path.SetIssueSeverity(issues.Length > 0 ? issues.Max(issue => issue.Severity) : null);
            if (!_connectionIssues.TryGetValue(connection, out var badge)) {
                if (issues.Length == 0) continue;
                badge = new CalculationIssueBadge { ZIndex = 20 };
                badge.SizeChanged += (_, _) => PositionConnectionIssue(connection, path);
                _connectionIssues.Add(connection, badge);
                NodeCanvas.Children.Add(badge);
            }
            badge.SetDiagnostics(issues);
            PositionConnectionIssue(connection, path);
        }
        CalculationFeedbackChanged?.Invoke(feedback);
    }

    private void PositionConnectionIssue(NodeConnection connection, Views.ConnectionPathView path) {
        if (_connectionIssues.TryGetValue(connection, out var badge) && path.IssueAnchor is { } anchor) {
            badge.Measure(Size.Infinity);
            Canvas.SetLeft(badge, anchor.X - badge.DesiredSize.Width / 2);
            Canvas.SetTop(badge, anchor.Y - badge.DesiredSize.Height / 2);
        }
    }

}
