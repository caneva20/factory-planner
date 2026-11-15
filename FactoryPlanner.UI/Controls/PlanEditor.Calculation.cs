using Avalonia.Controls;
using Avalonia;
using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;
using System;
using System.Linq;
using System.Collections.Generic;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor {
    private PlanCalculationCoordinator? _calculation;
    private readonly Dictionary<NodeConnection, CalculationIssueBadge> _connectionIssues = [];
    private readonly List<(PlanGraphFeedback Graph, GraphIssueFrame Frame)> _graphFrames = [];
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
            view.SetPortRates(feedback?.PortRates ?? new Dictionary<Guid, double>());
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
        ApplyGraphFrames(feedback);
        CalculationFeedbackChanged?.Invoke(feedback);
    }

    private void ApplyGraphFrames(PlanCalculationFeedback? feedback) {
        var problems = feedback?.Graphs.Where(graph => graph.HasProblem).ToArray() ?? [];
        while (_graphFrames.Count > problems.Length) {
            NodeCanvas.Children.Remove(_graphFrames[^1].Frame);
            _graphFrames.RemoveAt(_graphFrames.Count - 1);
        }
        for (var i = 0; i < problems.Length; i++) {
            if (i == _graphFrames.Count) {
                var frame = new GraphIssueFrame { ZIndex = 15 };
                NodeCanvas.Children.Add(frame);
                _graphFrames.Add((problems[i], frame));
            }
            _graphFrames[i] = (problems[i], _graphFrames[i].Frame);
            _graphFrames[i].Frame.SetFeedback(problems[i]);
        }
        UpdateGraphFrames();
    }

    // Each frame wraps its graph's nodes one step outside any user group, so the two outlines nest.
    private void UpdateGraphFrames() {
        foreach (var (graph, frame) in _graphFrames) {
            var members = graph.NodeIds.ToHashSet();
            var bounds = _nodeViews.Keys.Where(node => members.Contains(node.Id))
                .Select(node => new Rect(new Point(node.Position.X, node.Position.Y), NodeLayout.GetSize(node)))
                .Aggregate((Rect?)null, (union, rect) => union?.Union(rect) ?? rect);
            frame.IsVisible = bounds != null;
            if (bounds is not { } box) continue;
            var padding = GroupPadding * 2;
            Canvas.SetLeft(frame, box.X - padding);
            Canvas.SetTop(frame, box.Y - padding - GroupHeaderHeight - GraphIssueFrame.HeaderHeight);
            frame.Width = box.Width + padding * 2;
            frame.Height = box.Height + padding * 2 + GroupHeaderHeight + GraphIssueFrame.HeaderHeight;
        }
    }

    private void PositionConnectionIssue(NodeConnection connection, Views.ConnectionPathView path) {
        if (_connectionIssues.TryGetValue(connection, out var badge) && path.IssueAnchor is { } anchor) {
            badge.Measure(Size.Infinity);
            Canvas.SetLeft(badge, anchor.X - badge.DesiredSize.Width / 2);
            Canvas.SetTop(badge, anchor.Y - badge.DesiredSize.Height / 2);
        }
    }

}
