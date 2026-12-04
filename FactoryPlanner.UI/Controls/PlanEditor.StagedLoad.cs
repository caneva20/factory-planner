using Avalonia;
using Avalonia.Threading;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Views;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor {
    internal static TimeSpan StagedBatchBudget { get; set; } = TimeSpan.FromMilliseconds(12);
    private static readonly Size AssumedViewportSize = new(1100, 720);

    private readonly List<Node> _pendingNodes = [];
    private readonly List<NodeConnection> _pendingConnections = [];
    private bool _isStagedLoading;

    /// <summary>True until a staged load has built every node, wire and group.</summary>
    internal bool IsLoadingContent => _isStagedLoading;

    private void BeginStagedLoad() {
        _isStagedLoading = true;
        _pendingNodes.AddRange(_nodeService.Nodes);
        _pendingConnections.AddRange(_nodeConnectionService.Connections);
        // The first batch runs after layout, when the viewport size is known.
        Dispatcher.UIThread.Post(() => {
            if (_disposed) return;

            var center = ViewCenterInWorld();
            _pendingNodes.Sort(Comparer<Node>.Create((a, b) =>
                DistanceToCenter(a, center).CompareTo(DistanceToCenter(b, center))));
            LoadNextBatch();
        }, DispatcherPriority.Background);
    }

    private Point ViewCenterInWorld() {
        var size = NodeViewport.Bounds.Width > 0 ? NodeViewport.Bounds.Size : AssumedViewportSize;

        return NodeViewport.ScreenToWorld(new Point(size.Width / 2, size.Height / 2));
    }

    private static double DistanceToCenter(Node node, Point center) {
        var size = NodeLayout.GetSize(node);
        var dx = node.Position.X + size.Width / 2 - center.X;
        var dy = node.Position.Y + size.Height / 2 - center.Y;

        return dx * dx + dy * dy;
    }

    private void LoadNextBatch() {
        if (_disposed || !_isStagedLoading) return;

        var started = Stopwatch.GetTimestamp();

        while (_pendingNodes.Count > 0 && Stopwatch.GetElapsedTime(started) < StagedBatchBudget) {
            var node = _pendingNodes[0];
            _pendingNodes.RemoveAt(0);
            AddNode(node);
        }

        AddReadyConnections();

        if (_pendingNodes.Count > 0) {
            Dispatcher.UIThread.Post(LoadNextBatch, DispatcherPriority.Background);

            return;
        }

        FinishStagedLoad();
    }

    private void AddReadyConnections() {
        var ready = _pendingConnections
            .Where(connection => _nodeViews.ContainsKey(connection.InputNode) && _nodeViews.ContainsKey(connection.OutputNode))
            .ToList();

        foreach (var connection in ready) {
            _pendingConnections.Remove(connection);
            AddConnectionPath(connection);
        }
    }

    private void FinishStagedLoad() {
        foreach (var connection in _pendingConnections.ToList()) {
            _pendingConnections.Remove(connection);
            AddConnectionPath(connection);
        }

        foreach (var group in _nodeGroupService.Groups.Where(group => !_groupViews.ContainsKey(group))) {
            AddGroup(group);
        }

        _isStagedLoading = false;

        // Results that arrived mid-load only reached the views built by then.
        if (CalculationFeedback != null) ApplyCalculation(CalculationFeedback);
        ScheduleConnectionRouting();
        RefreshHighlights();
    }
}
