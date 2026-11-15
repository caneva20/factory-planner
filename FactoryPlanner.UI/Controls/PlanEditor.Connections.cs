using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Commands;
using FactoryPlanner.UI.Routing;
using FactoryPlanner.UI.Views;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor {

    private NodeConnection? _selectedConnection;
    private readonly List<ConnectionWaypointHandle> _waypointHandles = [];
    private bool _routingPending;
    private bool _fullRoutingNeeded;
    private readonly HashSet<Node> _movedNodes = [];
    // Where each still-moving node stood when the redraw batch began: the affected-wire footprint
    // sweep reroutes wires through both the old and new spot, so a wire routed around the old one
    // follows instead of showing a stale detour through the node.
    private readonly Dictionary<Node, Position> _dragFromPositions = [];
    private DispatcherTimer? _settleTimer;
    // Nodes reported moving since the last settle pass, plus every padded footprint they visited
    // during that time. The settle pass reroutes only the wires that touch this swept corridor; a
    // full reroute is left to structural changes instead of a drag that simply stopped.
    private readonly HashSet<Node> _settleNodes = [];
    private readonly HashSet<Rect> _dragCorridor = [];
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

    // While nodes move, only the wires they affect are rerouted. When movement settles, the sweep
    // covers every footprint the batch visited, so wires the moved nodes disturbed anywhere along
    // their path come back; structural changes still take a full pass. A moving node reports where
    // this batch first saw it (movedFrom) so the per-tick sweep covers its old spot too.
    private void ScheduleConnectionRouting(Node? moved = null, Position? movedFrom = null) {
        // A staged load routes once, when the last batch lands.
        if (_disposed || _isStagedLoading) return;
        if (moved != null) {
            if (_movedNodes.Add(moved) && movedFrom is { } start) _dragFromPositions[moved] = start;
            RecordDragVisit(moved, movedFrom);
            _settleTimer ??= CreateSettleTimer();
            _settleTimer.Stop();
            _settleTimer.Start();
        } else {
            _fullRoutingNeeded = true;
            RoutingPerf.CountEscalation();
        }
        if (_routingPending) return;
        _routingPending = true;
        // The animation frame runs at the start of the next frame, before its layout pass, so wires move in
        // the same frame as their nodes; a Background job alone runs after that frame is committed. Port
        // anchors follow their node until layout re-measures them (PortAnchor), so routing this early sees
        // the moved ports. The Background job covers frames the renderer holds back (it skips animation
        // frames while the compositor is busy) and hosts without a frame clock; whichever runs first routes.
        TopLevel.GetTopLevel(this)?.RequestAnimationFrame(_ => RunPendingRouting());
        Dispatcher.UIThread.Post(RunPendingRouting, DispatcherPriority.Background);
    }

    private void RunPendingRouting() {
        if (!_routingPending) return;
        var jobStarted = Stopwatch.GetTimestamp();
        try {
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
            foreach (var node in movedNodes) RecordDragVisit(node, null);
            _dragFromPositions.Clear();
        } finally {
            RoutingPerf.RecordJob((Stopwatch.GetTimestamp() - jobStarted) * 1_000_000 / Stopwatch.Frequency);
        }
    }

    private DispatcherTimer CreateSettleTimer() {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += (_, _) => {
            timer.Stop();
            if (!_disposed) SettleDragRouting();
        };
        return timer;
    }

    // Every visit of a moving node widens the settle window: one padded footprint per position, so
    // the settle sweep matches the exact path the batch moved through.
    private void RecordDragVisit(Node node, Position? visitedFrom) {
        if (_disposed) return;
        _settleNodes.Add(node);
        var size = NodeLayout.GetSize(node);
        if (visitedFrom is { } from) _dragCorridor.Add(new Rect(new Point(from.X, from.Y), size).Inflate(10));
        _dragCorridor.Add(new Rect(new Point(node.Position.X, node.Position.Y), size).Inflate(10));
    }

    // Movement stopped: re-route what the dragged nodes could have disturbed and nothing else.
    // Wires outside the swept corridor keep their routes; they were never asked to detour, and the
    // router treats them as ordinary lanes, so the result stays valid without a full pass. The
    // window resets afterwards; the next drag opens its own.
    private void SettleDragRouting() {
        var moved = _settleNodes.ToArray();
        var corridor = _dragCorridor.ToArray();
        _settleNodes.Clear();
        _dragCorridor.Clear();
        if (corridor.Length == 0 || _connectionStyle != ConnectionStyle.AutoRoutedOrthogonal) {
            RedrawConnections();
            return;
        }
        RedrawConnections(moved, corridor);
    }

    private void RedrawConnections(IReadOnlyCollection<Node>? moved = null, IReadOnlyList<Rect>? sweptCorridor = null) {
        ClearConnectionHover();
        if (_connectionStyle != ConnectionStyle.AutoRoutedOrthogonal) {
            foreach (var (connection, path) in _paths) UpdateConnection(connection, path);
            return;
        }

        var started = Stopwatch.GetTimestamp();
        var obstacles = _nodeViews.Keys.Select(node =>
            new Rect(new Point(node.Position.X, node.Position.Y), NodeLayout.GetSize(node)).Inflate(10)).ToArray();
        // Short wires route first and keep the direct lanes. Ids break ties so the layout is stable.
        var wires = _paths
            .OrderBy(pair => ConnectionLength(pair.Key))
            .ThenBy(pair => pair.Key.OutputNode.Id).ThenBy(pair => pair.Key.OutputIndex)
            .ThenBy(pair => pair.Key.InputNode.Id).ThenBy(pair => pair.Key.InputIndex)
            .ToArray();
        var reroute = moved == null ? null : AffectedWires(wires, moved, sweptCorridor);
        RouteWires(wires, obstacles, reroute);
        long nudgeMicros;
        if (_connectionBundling == ConnectionBundling.Spread) {
            var nudgeStarted = Stopwatch.GetTimestamp();
            NudgeSiblings(wires);
            nudgeMicros = (Stopwatch.GetTimestamp() - nudgeStarted) * 1_000_000 / Stopwatch.Frequency;
        } else {
            nudgeMicros = 0;
        }
        RoutingPerf.Record(wires.Length, reroute?.Count ?? wires.Length, moved == null,
            (Stopwatch.GetTimestamp() - started) * 1_000_000 / Stopwatch.Frequency, nudgeMicros);
    }

    // Wires that touch a moved node or run through its new position, plus their siblings so a
    // bundle is never left half rerouted. A full drag's corridor stands in for the per-node
    // footprints once movement settles.
    private HashSet<int> AffectedWires(IReadOnlyList<KeyValuePair<NodeConnection, ConnectionPathView>> wires,
        IReadOnlyCollection<Node> moved, IReadOnlyList<Rect>? sweptCorridor = null) {
        // Sweep a batch start and the present footprint per moving node: wires routed around the old
        // position reroute even after the node has moved away. The settle pass passes the whole
        // swept corridor in instead.
        var footprints = sweptCorridor ?? BuildFootprints(moved);
        var hit = new HashSet<int>();
        for (var index = 0; index < wires.Count; index++) {
            var (connection, path) = wires[index];
            if (moved.Contains(connection.OutputNode) || moved.Contains(connection.InputNode)
                || RunsThrough(path.RoutingPoints, footprints)) hit.Add(index);
        }
        var nets = hit.Select(index => NetOf(wires[index].Key)).Where(net => net != null).ToHashSet();
        for (var index = 0; index < wires.Count; index++) {
            if (NetOf(wires[index].Key) is { } net && nets.Contains(net)) hit.Add(index);
        }
        return hit;
    }

    private List<Rect> BuildFootprints(IReadOnlyCollection<Node> moved) {
        var rects = new List<Rect>();
        foreach (var node in moved) {
            var size = NodeLayout.GetSize(node);
            if (_dragFromPositions.TryGetValue(node, out var from)) {
                rects.Add(new Rect(new Point(from.X, from.Y), size).Inflate(10));
            }
            rects.Add(new Rect(new Point(node.Position.X, node.Position.Y), size).Inflate(10));
        }
        return rects;
    }

    private static bool RunsThrough(IReadOnlyList<Point> points, IReadOnlyList<Rect> rects) {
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
            var waypointsBefore = hit.Key.Waypoints.ToList();
            hit.Key.Waypoints.Insert(hit.Hit.Value.Leg, snapped);
            RecordWaypoints(hit.Key, waypointsBefore);
            SelectConnection(hit.Key);
            ClearConnectionHover();
            RedrawConnections();
            MarkDirty(PlanChangeKind.Layout);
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
            List<Position>? waypointsBefore = null;
            PositionHandle(handle, connection.Waypoints[index]);
            handle.Moved += point => {
                var position = ApplyGridSnapping(new Position(point.X, point.Y));
                if (connection.Waypoints[pointIndex].Equals(position)) return;
                waypointsBefore ??= connection.Waypoints.ToList();
                connection.Waypoints[pointIndex] = position;
                PositionHandle(handle, position);
                ScheduleConnectionRouting();
            };
            handle.MoveCompleted += () => {
                if (waypointsBefore == null) return;
                RecordWaypoints(connection, waypointsBefore);
                waypointsBefore = null;
                MarkDirty(PlanChangeKind.Layout);
            };
            handle.RemoveRequested += () => {
                var removalBefore = connection.Waypoints.ToList();
                connection.Waypoints.RemoveAt(pointIndex);
                RecordWaypoints(connection, removalBefore);
                SelectConnection(connection);
                RedrawConnections();
                MarkDirty(PlanChangeKind.Layout);
            };
            _waypointHandles.Add(handle);
            NodeCanvas.Children.Add(handle);
        }
    }

    private void RecordWaypoints(NodeConnection connection, IReadOnlyList<Position> before) {
        History.Record(new SetWaypointsCommand(_nodeConnectionService, connection, before, connection.Waypoints));
    }

    private void PositionHandle(Control handle, Position position) {
        handle.Width = handle.Height = 24 / NodeViewport.Zoom;
        Canvas.SetLeft(handle, position.X - handle.Width / 2);
        Canvas.SetTop(handle, position.Y - handle.Height / 2);
    }
}
