using Avalonia;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Routing;

/// <summary>
/// Memo of one connection leg's last routed segment. An unchanged redraw (identical anchors,
/// directions, net, and the route's windowed dependency set) reproduces the stored segment exactly,
/// so the leg skips <see cref="OrthogonalRouter.Route"/> entirely.
///
/// The windowed dependency set mirrors Route's own prefilter: the obstacles a port sits in or that
/// intersect the route window, plus the occupied routes whose bounds intersect the window, in call
/// order. The cache stores obstacle values and occupied list references (callers rebuild their lists
/// per redraw, and a wire that has not rerouted keeps its RoutingPoints), so a match proves the
/// router would produce the same segment again. Fallback segments depend on the full input lists
/// rather than the windowed subset, so they are never stored; the next leg routes normally.
/// </summary>
internal sealed class RouteLegCache {
    private Point _start, _end;
    private Vector _outgoing, _incoming;
    private bool _outLeadsOut, _inLeadsIn;
    private object? _net;
    private IReadOnlyList<Point> _points = [];
    private readonly List<Rect> _obstacles = [];
    private readonly List<(IReadOnlyList<Point> Points, object? Net)> _occupied = [];

    /// <summary>Whether the stored segment can serve again: identical leg inputs and unchanged
    /// windowed routing inputs.</summary>
    public bool Reuse(Point start, Point end, Vector outgoing, Vector incoming, bool outgoingLeadsOut,
        bool incomingLeadsIn, object? net, IReadOnlyList<Rect> obstacles,
        IReadOnlyList<OccupiedRoute> occupiedRoutes) {
        var cacheStart = Stopwatch.GetTimestamp();
        bool reused;
        if (_points.Count == 0 || start != _start || end != _end || outgoing != _outgoing
            || incoming != _incoming || outgoingLeadsOut != _outLeadsOut || incomingLeadsIn != _inLeadsIn
            || !Equals(net, _net)) {
            reused = false;
        } else {
            var leadStart = outgoingLeadsOut ? start + outgoing * GridSpacing : start;
            var leadEnd = incomingLeadsIn ? end + incoming * GridSpacing : end;
            var window = OrthogonalRouter.RouteWindow(leadStart, leadEnd);
            reused = SameWindowed(obstacles, occupiedRoutes, leadStart, leadEnd, window);
        }
        RoutingPerf.RecordCache((Stopwatch.GetTimestamp() - cacheStart) * 1_000_000 / Stopwatch.Frequency, reused);
        return reused;
    }

    /// <summary>Stores one fresh non-fallback routed leg together with its windowed dependency set;
    /// a fallback depends on the full input lists and invalidates the stored segment instead.</summary>
    public void Store(Point start, Point end, Vector outgoing, Vector incoming, bool outgoingLeadsOut,
        bool incomingLeadsIn, object? net, OrthogonalRoute route, IReadOnlyList<Rect> obstacles,
        IReadOnlyList<OccupiedRoute> occupiedRoutes) {
        if (route.UsedFallback) {
            _points = [];
            return;
        }
        _start = start;
        _end = end;
        _outgoing = outgoing;
        _incoming = incoming;
        _outLeadsOut = outgoingLeadsOut;
        _inLeadsIn = incomingLeadsIn;
        _net = net;
        _points = route.Points;
        var leadStart = outgoingLeadsOut ? start + outgoing * GridSpacing : start;
        var leadEnd = incomingLeadsIn ? end + incoming * GridSpacing : end;
        var window = OrthogonalRouter.RouteWindow(leadStart, leadEnd);
        _obstacles.Clear();
        for (var index = 0; index < obstacles.Count; index++) {
            var rect = obstacles[index];
            if (OrthogonalRouter.AffectsWindow(rect, leadStart, leadEnd, window)) _obstacles.Add(rect);
        }
        _occupied.Clear();
        for (var index = 0; index < occupiedRoutes.Count; index++) {
            var occupied = occupiedRoutes[index];
            if (!occupied.Bounds.Intersects(window)) continue;
            _occupied.Add((occupied.Points, occupied.Net));
        }
    }

    /// <summary>The stored segment as the view draws this leg: anchors on both ends.</summary>
    public IReadOnlyList<Point> Compose(Point start, Point end) {
        var points = new List<Point>(_points.Count + 2) { start };
        points.AddRange(_points);
        points.Add(end);
        return points;
    }

    private bool SameWindowed(IReadOnlyList<Rect> obstacles, IReadOnlyList<OccupiedRoute> occupiedRoutes,
        Point leadStart, Point leadEnd, Rect window) {
        var stored = 0;
        for (var index = 0; index < obstacles.Count; index++) {
            var rect = obstacles[index];
            if (!OrthogonalRouter.AffectsWindow(rect, leadStart, leadEnd, window)) continue;
            if (stored >= _obstacles.Count || _obstacles[stored] != rect) return false;
            stored++;
        }
        if (stored != _obstacles.Count) return false;
        stored = 0;
        for (var index = 0; index < occupiedRoutes.Count; index++) {
            var occupied = occupiedRoutes[index];
            if (!occupied.Bounds.Intersects(window)) continue;
            if (stored >= _occupied.Count) return false;
            var entry = _occupied[stored];
            if (!Equals(occupied.Net, entry.Net) || !SamePoints(occupied.Points, entry.Points)) return false;
            stored++;
        }
        return stored == _occupied.Count;
    }

    private static bool SamePoints(IReadOnlyList<Point> stored, IReadOnlyList<Point> current) {
        if (ReferenceEquals(stored, current)) return true;
        if (stored.Count != current.Count) return false;
        for (var index = 0; index < stored.Count; index++) {
            if (stored[index] != current[index]) return false;
        }
        return true;
    }
}
