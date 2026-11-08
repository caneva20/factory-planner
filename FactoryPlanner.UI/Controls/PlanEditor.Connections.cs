using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Views;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor {
    private NodeConnection? _selectedConnection;
    private readonly List<ConnectionWaypointHandle> _waypointHandles = [];
    private bool _routingPending;
    private bool _disposed;
    private bool _suppressCanvasDoubleTap;

    private void ClearConnectionHover() {
        foreach (var path in _paths.Values) path.SetInsertionPreview(null);
    }

    private void UpdateConnectionHover(PointerEventArgs e) {
        ClearConnectionHover();
        var properties = e.GetCurrentPoint(NodeCanvas).Properties;
        if (_isSelecting || _isDrawingConnection || !Equals(e.Source, NodeCanvas)
            || properties.IsLeftButtonPressed || properties.IsRightButtonPressed || properties.IsMiddleButtonPressed) return;
        var position = NodeViewport.ScreenToWorld(e.GetPosition(NodeViewport));
        var hit = _paths.Select(pair => (pair.Key, pair.Value, Hit: pair.Value.HitTestRoute(position, 8 / NodeViewport.Zoom)))
            .Where(pair => pair.Hit != null).OrderBy(pair => pair.Hit!.Value.Distance).FirstOrDefault();
        if (hit.Hit is not { } nearest) return;
        if (_selectedConnection != hit.Key) SelectConnection(hit.Key);
        var snapped = ApplyGridSnapping(new Position(nearest.Point.X, nearest.Point.Y));
        hit.Value.SetInsertionPreview(new Point(snapped.X, snapped.Y));
    }

    private void ScheduleConnectionRouting() {
        if (_routingPending || _disposed) return;
        _routingPending = true;
        Dispatcher.UIThread.Post(() => {
            _routingPending = false;
            if (!_disposed) RedrawConnections();
        }, DispatcherPriority.Background);
    }

    private void RedrawConnections() {
        ClearConnectionHover();
        var occupied = new List<IReadOnlyList<Point>>();
        var obstacles = _nodeViews.Keys.Select(node =>
            new Rect(new Point(node.Position.X, node.Position.Y), NodeLayout.GetSize(node)).Inflate(10)).ToArray();
        foreach (var (connection, path) in _paths
            .OrderBy(pair => pair.Key.OutputNode.Id).ThenBy(pair => pair.Key.OutputIndex)
            .ThenBy(pair => pair.Key.InputNode.Id).ThenBy(pair => pair.Key.InputIndex)) {
            UpdateConnection(connection, path, obstacles, occupied);
            occupied.Add(path.RoutingPoints);
        }
    }

    private bool HandleConnectionPointerPressed(PointerPressedEventArgs e) {
        _suppressCanvasDoubleTap = false;
        if (_isDrawingConnection || e.Source is ConnectionWaypointHandle) return false;
        var pointer = e.GetCurrentPoint(NodeCanvas);
        if (pointer.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed) return false;
        if (!Equals(e.Source, NodeCanvas)) {
            SelectConnection(null);
            return false;
        }
        var position = NodeViewport.ScreenToWorld(e.GetPosition(NodeViewport));
        var hit = _paths.Select(pair => (pair.Key, Hit: pair.Value.HitTestRoute(position, 8 / NodeViewport.Zoom)))
            .Where(pair => pair.Hit != null).OrderBy(pair => pair.Hit!.Value.Distance).FirstOrDefault();
        if (hit.Hit == null) {
            SelectConnection(null);
            return false;
        }
        if (e.ClickCount == 1) {
            _suppressCanvasDoubleTap = true;
            var nearest = hit.Hit.Value.Point;
            var snapped = ApplyGridSnapping(new Position(nearest.X, nearest.Y));
            hit.Key.Waypoints.Insert(hit.Hit.Value.Leg, snapped);
            SelectConnection(hit.Key);
            ClearConnectionHover();
            RedrawConnections();
            MarkDirty();
        } else {
            SelectConnection(hit.Key);
        }
        e.Handled = true;
        return true;
    }

    private void SelectConnection(NodeConnection? connection) {
        foreach (var handle in _waypointHandles) NodeCanvas.Children.Remove(handle);
        _waypointHandles.Clear();
        _selectedConnection = connection;
        if (connection == null) return;
        for (var index = 0; index < connection.Waypoints.Count; index++) {
            var pointIndex = index;
            var handle = new ConnectionWaypointHandle();
            var changed = false;
            PositionHandle(handle, connection.Waypoints[index]);
            handle.Moved += point => {
                var position = ApplyGridSnapping(new Position(point.X, point.Y));
                if (connection.Waypoints[pointIndex].Equals(position)) return;
                connection.Waypoints[pointIndex] = position;
                PositionHandle(handle, position);
                changed = true;
                ScheduleConnectionRouting();
            };
            handle.MoveCompleted += () => {
                if (!changed) return;
                changed = false;
                MarkDirty();
            };
            handle.RemoveRequested += () => {
                connection.Waypoints.RemoveAt(pointIndex);
                SelectConnection(connection);
                RedrawConnections();
                MarkDirty();
            };
            _waypointHandles.Add(handle);
            NodeCanvas.Children.Add(handle);
        }
    }

    private void PositionHandle(Control handle, Position position) {
        handle.Width = handle.Height = 24 / NodeViewport.Zoom;
        Canvas.SetLeft(handle, position.X - handle.Width / 2);
        Canvas.SetTop(handle, position.Y - handle.Height / 2);
    }
}
