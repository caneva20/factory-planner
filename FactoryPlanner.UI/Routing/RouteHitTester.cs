using Avalonia;
using System;
using System.Collections.Generic;

namespace FactoryPlanner.UI.Routing;

/// <summary>
/// Distance queries against routed polylines. Hit-testing the stored route points is far cheaper than
/// walking rendered geometry, and both orthogonal wire styles draw tracks that follow these points.
/// </summary>
internal static class RouteHitTester {
    /// <summary>Nearest point on a polyline within <paramref name="tolerance"/>, inclusive; null when farther away.</summary>
    public static (double Distance, Point Point)? FindNearest(IReadOnlyList<Point> points, Point position,
        double tolerance) {
        if (points.Count == 0) return null;
        if (points.Count == 1) {
            var only = Euclidean(points[0], position);
            return only <= tolerance ? (only, points[0]) : null;
        }

        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;
        foreach (var point in points) {
            if (point.X < minX) minX = point.X;
            if (point.X > maxX) maxX = point.X;
            if (point.Y < minY) minY = point.Y;
            if (point.Y > maxY) maxY = point.Y;
        }
        if (position.X < minX - tolerance || position.X > maxX + tolerance
            || position.Y < minY - tolerance || position.Y > maxY + tolerance) {
            return null;
        }

        (double Distance, Point Point)? best = null;
        for (var index = 1; index < points.Count; index++) {
            var from = points[index - 1];
            var to = points[index];
            if (position.X < Math.Min(from.X, to.X) - tolerance || position.X > Math.Max(from.X, to.X) + tolerance
                || position.Y < Math.Min(from.Y, to.Y) - tolerance
                || position.Y > Math.Max(from.Y, to.Y) + tolerance) {
                continue;
            }

            var delta = to - from;
            var squaredLength = delta.X * delta.X + delta.Y * delta.Y;
            var fraction = 0d;
            if (squaredLength > 0) {
                var offset = position - from;
                fraction = Math.Clamp((offset.X * delta.X + offset.Y * delta.Y) / squaredLength, 0, 1);
            }
            var nearest = from + delta * fraction;
            var distance = Euclidean(nearest, position);
            if (distance <= tolerance && (best == null || distance < best.Value.Distance)) {
                best = (distance, nearest);
            }
        }
        return best;
    }

    /// <summary>Nearest hit across legs, keeping the given leg ordering; earlier legs win ties.</summary>
    public static (int Leg, double Distance, Point Point)? FindNearest(IReadOnlyList<IReadOnlyList<Point>?> legs,
        Point position, double tolerance) {
        (int Leg, double Distance, Point Point)? best = null;
        for (var leg = 0; leg < legs.Count; leg++) {
            if (legs[leg] is not { } points) continue;
            var found = FindNearest(points, position, tolerance);
            if (found is { } candidate && (best == null || candidate.Distance < best.Value.Distance)) {
                best = (leg, candidate.Distance, candidate.Point);
            }
        }
        return best;
    }

    private static double Euclidean(Point a, Point b) {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
