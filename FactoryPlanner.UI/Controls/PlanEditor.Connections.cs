using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Routing;
using FactoryPlanner.UI.Views;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor {

    private NodeConnection? _selectedConnection;
    private readonly List<ConnectionWaypointHandle> _waypointHandles = [];
    private bool _routingPending;
    private bool _fullRoutingNeeded;
    private readonly HashSet<Node> _movedNodes = [];
    private DispatcherTimer? _settleTimer;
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

    // While nodes move, only the wires they affect are rerouted. A full pass runs once movement settles.
    private void ScheduleConnectionRouting(Node? moved = null) {
        if (_disposed) return;
        if (moved != null) {
            _movedNodes.Add(moved);
            _settleTimer ??= CreateSettleTimer();
            _settleTimer.Stop();
            _settleTimer.Start();
        } else {
            _fullRoutingNeeded = true;
        }
        if (_routingPending) return;
        _routingPending = true;
        Dispatcher.UIThread.Post(() => {
            _routingPending = false;
            if (_disposed) return;
            var movedNodes = _movedNodes.ToArray();
            _movedNodes.Clear();
            if (_fullRoutingNeeded) {
                _fullRoutingNeeded = false;
                RedrawConnections();
            } else {
                RedrawConnections(movedNodes);
            }
        }, DispatcherPriority.Background);
    }

    private DispatcherTimer CreateSettleTimer() {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += (_, _) => {
            timer.Stop();
            if (!_disposed) RedrawConnections();
        };
        return timer;
    }

    private void RedrawConnections(IReadOnlyCollection<Node>? moved = null) {
        ClearConnectionHover();
        if (_connectionStyle != ConnectionStyle.AutoRoutedOrthogonal) {
            foreach (var (connection, path) in _paths) UpdateConnection(connection, path);
            return;
        }

        var obstacles = _nodeViews.Keys.Select(node =>
            new Rect(new Point(node.Position.X, node.Position.Y), NodeLayout.GetSize(node)).Inflate(10)).ToArray();
        // Short wires route first and keep the direct lanes. Ids break ties so the layout is stable.
        var wires = _paths
            .OrderBy(pair => ConnectionLength(pair.Key))
            .ThenBy(pair => pair.Key.OutputNode.Id).ThenBy(pair => pair.Key.OutputIndex)
            .ThenBy(pair => pair.Key.InputNode.Id).ThenBy(pair => pair.Key.InputIndex)
            .ToArray();
        RouteWires(wires, obstacles, moved == null ? null : AffectedWires(wires, moved));
        if (_connectionBundling == ConnectionBundling.Spread) NudgeSiblings(wires);
    }

    // Wires that touch a moved node or run through its new position, plus their siblings so a
    // bundle is never left half rerouted.
    private HashSet<int> AffectedWires(IReadOnlyList<KeyValuePair<NodeConnection, ConnectionPathView>> wires,
        IReadOnlyCollection<Node> moved) {
        var rects = moved.Select(node =>
            new Rect(new Point(node.Position.X, node.Position.Y), NodeLayout.GetSize(node)).Inflate(10)).ToArray();
        var hit = new HashSet<int>();
        for (var index = 0; index < wires.Count; index++) {
            var (connection, path) = wires[index];
            if (moved.Contains(connection.OutputNode) || moved.Contains(connection.InputNode)
                || RunsThrough(path.RoutingPoints, rects)) hit.Add(index);
        }
        var nets = hit.Select(index => NetOf(wires[index].Key)).Where(net => net != null).ToHashSet();
        for (var index = 0; index < wires.Count; index++) {
            if (NetOf(wires[index].Key) is { } net && nets.Contains(net)) hit.Add(index);
        }
        return hit;
    }

    private static bool RunsThrough(IReadOnlyList<Point> points, Rect[] rects) {
        for (var i = 1; i < points.Count; i++) {
            foreach (var rect in rects) {
                if (OrthogonalRouter.CrossesInterior(points[i - 1], points[i], rect)) return true;
            }
        }
        return false;
    }

    // Each wire routes around the wires before it in order. When only some wires reroute, the others
    // keep their routes and count as occupied from the start.
    private void RouteWires(IReadOnlyList<KeyValuePair<NodeConnection, ConnectionPathView>> wires, Rect[] obstacles,
        HashSet<int>? reroute) {
        var count = wires.Count;
        // One OccupiedRoute per wire, built at first use: frozen wires never change, and a rerouted
        // wire is only referenced by wires after it, which see its redrawn points. A redraw therefore
        // allocates one entry per wire instead of one per wire pair.
        var entries = new OccupiedRoute[count];
        var slice = new OccupiedRoute[count];
        for (var index = 0; index < count; index++) {
            if (reroute != null && !reroute.Contains(index)) continue;
            var (connection, path) = wires[index];
            var taken = 0;
            for (var other = 0; other < count; other++) {
                if (other == index) continue;
                if (reroute == null ? other >= index : reroute.Contains(other) && other >= index) continue;
                slice[taken++] = entries[other] ??= new OccupiedRoute(
                    wires[other].Value.RoutingPoints, NetOf(wires[other].Key));
            }
            UpdateConnection(connection, path, obstacles, new ArraySegment<OccupiedRoute>(slice, 0, taken));
        }
    }

    private void NudgeSiblings(IReadOnlyList<KeyValuePair<NodeConnection, ConnectionPathView>> wires) {
        // Wires with control points are the user's own layout, so they are never moved.
        var movable = wires.Where(wire => wire.Key.Waypoints.Count == 0).ToArray();
        var nudged = BundleNudger.Nudge(
            movable.Select(wire => new NudgeWire(wire.Value.RoutingPoints, NetOf(wire.Key))).ToArray());
        for (var index = 0; index < movable.Length; index++) {
            if (nudged[index] is not { } points) continue;
            movable[index].Value.DrawBundled(points);
            PositionConnectionIssue(movable[index].Key, movable[index].Value);
        }
    }

    private object? NetOf(NodeConnection connection) => _connectionBundling switch {
        ConnectionBundling.None => null,
        ConnectionBundling.Merge => new TrunkNet(connection.OutputPort),
        _ => connection.OutputPort
    };

    private double ConnectionLength(NodeConnection connection) =>
        GetPortPosition(connection.OutputPort) is { } start && GetPortPosition(connection.InputPort) is { } end
            ? Math.Abs(start.X - end.X) + Math.Abs(start.Y - end.Y)
            : 0;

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
