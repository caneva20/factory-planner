using Avalonia;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Routing;

internal sealed record OrthogonalRoute(IReadOnlyList<Point> Points, bool UsedFallback);

internal static class OrthogonalRouter {
    private const double LaneSpacing = EditorConstants.GridSpacing;
    private const int MaximumGridPoints = 24000;
    private const int MaximumExpansions = 72000;
    private const int MaximumInputEntries = 8192;
    private const int MaximumConstraintChecks = 2000000;

    public static OrthogonalRoute Route(Point start, Point end, IReadOnlyList<Rect> obstacles,
        IReadOnlyList<IReadOnlyList<Point>> occupiedRoutes) {
        if (start == end) return new OrthogonalRoute([start], false);

        long inputEntries = (long)obstacles.Count + occupiedRoutes.Count;
        if (inputEntries > MaximumInputEntries) return Fallback(start, end);
        foreach (var route in occupiedRoutes) {
            inputEntries += route.Count;
            if (inputEntries > MaximumInputEntries) return Fallback(start, end);
        }
        // Each expansion tests up to four edges against obstacles and occupied segments.
        var expansionLimit = (int)Math.Min(MaximumExpansions,
            MaximumConstraintChecks / Math.Max(1L, 4 * inputEntries));

        var xs = new SortedSet<double> { start.X, end.X };
        var ys = new SortedSet<double> { start.Y, end.Y };
        AddLanes(xs, start.X);
        AddLanes(xs, end.X);
        AddLanes(ys, start.Y);
        AddLanes(ys, end.Y);
        foreach (var obstacle in obstacles) {
            xs.Add(GridFloor(obstacle.Left));
            xs.Add(GridCeiling(obstacle.Right));
            ys.Add(GridFloor(obstacle.Top));
            ys.Add(GridCeiling(obstacle.Bottom));
        }
        foreach (var route in occupiedRoutes) {
            foreach (var point in route) {
                AddLanes(xs, point.X);
                AddLanes(ys, point.Y);
            }
        }

        if ((long)xs.Count * ys.Count > MaximumGridPoints) return Fallback(start, end);

        var x = xs.ToArray();
        var y = ys.ToArray();
        var startConnector = ConnectorBounds(start, obstacles);
        var endConnector = ConnectorBounds(end, obstacles);
        var startIndex = Array.BinarySearch(y, start.Y) * x.Length + Array.BinarySearch(x, start.X);
        var endIndex = Array.BinarySearch(y, end.Y) * x.Length + Array.BinarySearch(x, end.X);
        var initial = startIndex * 3 + 2;
        var costs = new Dictionary<int, double> { [initial] = 0 };
        var parents = new Dictionary<int, int>();
        var queue = new PriorityQueue<(int State, double Cost), (double Cost, int Order)>();
        var order = 0;
        queue.Enqueue((initial, 0), (Distance(start, end), order++));
        var expansions = 0;

        while (queue.TryDequeue(out var entry, out _) && expansions++ < expansionLimit) {
            if (entry.Cost != costs[entry.State]) continue;
            var index = entry.State / 3;
            var column = index % x.Length;
            var row = index / x.Length;
            var point = new Point(x[column], y[row]);
            if (index == endIndex) {
                var points = new List<Point>();
                var state = entry.State;
                while (true) {
                    var node = state / 3;
                    points.Add(new Point(x[node % x.Length], y[node / x.Length]));
                    if (!parents.TryGetValue(state, out state)) break;
                }
                points.Reverse();
                return new OrthogonalRoute(Simplify(points), false);
            }

            Visit(column - 1, row, 0);
            Visit(column + 1, row, 0);
            Visit(column, row - 1, 1);
            Visit(column, row + 1, 1);

            void Visit(int nextColumn, int nextRow, int direction) {
                if (nextColumn < 0 || nextColumn >= x.Length || nextRow < 0 || nextRow >= y.Length) return;
                var next = new Point(x[nextColumn], y[nextRow]);
                if (!IsGridEdge(point, next)
                    && !IsAnchorConnector(point, next, start, startConnector)
                    && !IsAnchorConnector(point, next, end, endConnector)) return;
                // An embedded manual anchor may enter or leave its node on a straight ray only.
                if (obstacles.Any(rect => CrossesInterior(point, next, rect)
                    && !AllowsAnchorLead(start, point, next, rect)
                    && !AllowsAnchorLead(end, next, point, rect))) return;

                var nextState = (nextRow * x.Length + nextColumn) * 3 + direction;
                var cost = entry.Cost + Distance(point, next)
                    + (entry.State % 3 != 2 && entry.State % 3 != direction ? 20 : 0)
                    + OccupancyCost(point, next, occupiedRoutes);
                if (costs.TryGetValue(nextState, out var previous) && previous <= cost) return;
                costs[nextState] = cost;
                parents[nextState] = entry.State;
                queue.Enqueue((nextState, cost), (cost + Distance(next, end), order++));
            }
        }

        return Fallback(start, end);
    }

    internal static bool CrossesInterior(Point a, Point b, Rect rect) => a.Y == b.Y
        ? a.Y > rect.Top && a.Y < rect.Bottom && Math.Max(a.X, b.X) > rect.Left && Math.Min(a.X, b.X) < rect.Right
        : a.X > rect.Left && a.X < rect.Right && Math.Max(a.Y, b.Y) > rect.Top && Math.Min(a.Y, b.Y) < rect.Bottom;

    private static double GridFloor(double value) => Math.Floor(value / LaneSpacing) * LaneSpacing;
    private static double GridCeiling(double value) => Math.Ceiling(value / LaneSpacing) * LaneSpacing;

    private static void AddLanes(SortedSet<double> coordinates, double value) {
        coordinates.Add(GridFloor(value) - LaneSpacing);
        coordinates.Add(GridFloor(value));
        coordinates.Add(GridCeiling(value));
        coordinates.Add(GridCeiling(value) + LaneSpacing);
    }

    private static bool IsGridEdge(Point a, Point b) => a.Y == b.Y
        ? a.Y == GridFloor(a.Y) : a.X == GridFloor(a.X);

    private static Rect ConnectorBounds(Point anchor, IReadOnlyList<Rect> obstacles) {
        var left = GridFloor(anchor.X);
        var right = GridCeiling(anchor.X);
        var top = GridFloor(anchor.Y);
        var bottom = GridCeiling(anchor.Y);
        foreach (var obstacle in obstacles) {
            if (!obstacle.Contains(anchor)) continue;
            left = Math.Min(left, GridFloor(obstacle.Left));
            right = Math.Max(right, GridCeiling(obstacle.Right));
            top = Math.Min(top, GridFloor(obstacle.Top));
            bottom = Math.Max(bottom, GridCeiling(obstacle.Bottom));
        }
        return new Rect(new Point(left, top), new Point(right, bottom));
    }

    private static bool IsAnchorConnector(Point a, Point b, Point anchor, Rect bounds) => a.Y == b.Y
        ? a.Y == anchor.Y && Math.Min(a.X, b.X) >= bounds.Left && Math.Max(a.X, b.X) <= bounds.Right
        : a.X == anchor.X && Math.Min(a.Y, b.Y) >= bounds.Top && Math.Max(a.Y, b.Y) <= bounds.Bottom;

    private static bool AllowsAnchorLead(Point anchor, Point from, Point to, Rect rect) =>
        anchor.X > rect.Left && anchor.X < rect.Right && anchor.Y > rect.Top && anchor.Y < rect.Bottom
        && (from.X == anchor.X && to.X == anchor.X || from.Y == anchor.Y && to.Y == anchor.Y)
        && (from.X - anchor.X) * (to.X - anchor.X) >= 0
        && (from.Y - anchor.Y) * (to.Y - anchor.Y) >= 0
        && Distance(to, anchor) > Distance(from, anchor);

    private static double OccupancyCost(Point a, Point b, IReadOnlyList<IReadOnlyList<Point>> routes) {
        var cost = 0d;
        foreach (var route in routes) {
            for (var i = 1; i < route.Count; i++) {
                var c = route[i - 1];
                var d = route[i];
                if (c == d) continue;
                if (a.Y == b.Y && c.Y == d.Y && a.Y == c.Y) {
                    cost += Overlap(a.X, b.X, c.X, d.X) * 4;
                } else if (a.X == b.X && c.X == d.X && a.X == c.X) {
                    cost += Overlap(a.Y, b.Y, c.Y, d.Y) * 4;
                } else if (a.Y == b.Y && c.X == d.X
                    && Between(c.X, a.X, b.X) && Between(a.Y, c.Y, d.Y)
                    || a.X == b.X && c.Y == d.Y
                    && Between(a.X, c.X, d.X) && Between(c.Y, a.Y, b.Y)) {
                    cost += 30;
                }
            }
        }
        return cost;
    }

    private static bool Between(double value, double a, double b) => value >= Math.Min(a, b) && value <= Math.Max(a, b);
    private static double Overlap(double a, double b, double c, double d) =>
        Math.Max(0, Math.Min(Math.Max(a, b), Math.Max(c, d)) - Math.Max(Math.Min(a, b), Math.Min(c, d)));
    private static double Distance(Point a, Point b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    private static OrthogonalRoute Fallback(Point start, Point end) =>
        new(Simplify([start, new Point(GridFloor(start.X), start.Y),
            new Point(GridFloor(start.X), GridFloor(start.Y)),
            new Point(GridFloor(end.X), GridFloor(start.Y)),
            new Point(GridFloor(end.X), end.Y), end]), true);

    private static IReadOnlyList<Point> Simplify(IEnumerable<Point> points) {
        var result = new List<Point>();
        foreach (var point in points) {
            if (result.Count > 0 && result[^1] == point) continue;
            if (result.Count > 1 && (result[^2].X == result[^1].X && result[^1].X == point.X
                || result[^2].Y == result[^1].Y && result[^1].Y == point.Y)
                && (result[^1].X - result[^2].X) * (point.X - result[^1].X)
                    + (result[^1].Y - result[^2].Y) * (point.Y - result[^1].Y) >= 0) result[^1] = point;
            else result.Add(point);
        }
        return result;
    }
}
