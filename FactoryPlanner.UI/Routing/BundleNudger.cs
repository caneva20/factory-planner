using Avalonia;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Routing;

/// <param name="Net">Wires with the same non-null net are siblings. Wires without a net are never moved.</param>
internal sealed record NudgeWire(IReadOnlyList<Point> Points, object? Net);

/// <summary>
/// Spreads sibling wires that share a grid line onto parallel tracks so they stay visible side by side.
/// The first and last segment of each wire stay put because they are anchored to ports.
/// </summary>
internal static class BundleNudger {
    // The connection outline is 7 px wide, so tracks closer than this would touch.
    internal const double MinimumGap = 8;
    internal const double MaximumGap = 10;
    private const double SameLineTolerance = 6;

    private readonly record struct Step(int X, int Y);

    private sealed record Track(int Wire, int Segment, bool Horizontal, double Line, double Low, double High,
        bool Forward);

    /// <returns>One entry per wire: its new points, or null when the wire does not move.</returns>
    public static IReadOnlyList<Point>?[] Nudge(IReadOnlyList<NudgeWire> wires) {
        var polylines = wires.Select(wire => SplitPortStubs(OrthogonalRouter.Simplify(wire.Points))).ToArray();
        var offsets = polylines.Select(points => new double[Math.Max(0, points.Count - 1)]).ToArray();

        var siblings = wires.Select((wire, index) => (wire.Net, Index: index))
            .Where(wire => wire.Net != null)
            .GroupBy(wire => wire.Net!)
            .Where(group => group.Count() > 1);
        foreach (var group in siblings) {
            var tracks = group.SelectMany(wire => CreateTracks(wire.Index, polylines[wire.Index])).ToList();
            foreach (var line in SplitIntoLines(tracks)) {
                foreach (var bundle in SplitIntoBundles(line)) AssignOffsets(bundle, polylines, offsets);
            }
        }

        return polylines.Select((points, index) => Apply(points, offsets[index])).ToArray();
    }

    // Simplify merges the stub at a port into the run after it. Keep the stub as its own segment so the
    // run can fan out while the stub stays attached to the port.
    private static IReadOnlyList<Point> SplitPortStubs(IReadOnlyList<Point> points) {
        if (points.Count < 3) return points;
        var result = new List<Point>(points);
        var last = result.Count - 1;
        if (Length(result[last - 1], result[last]) > EditorConstants.GridSpacing) {
            result.Insert(last, Toward(result[last], result[last - 1], EditorConstants.GridSpacing));
        }
        if (Length(result[0], result[1]) > EditorConstants.GridSpacing) {
            result.Insert(1, Toward(result[0], result[1], EditorConstants.GridSpacing));
        }
        return result;
    }

    private static double Length(Point a, Point b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    private static Point Toward(Point from, Point to, double distance) =>
        new(from.X + Math.Sign(to.X - from.X) * distance, from.Y + Math.Sign(to.Y - from.Y) * distance);

    private static IEnumerable<Track> CreateTracks(int wire, IReadOnlyList<Point> points) {
        // Segment s runs from points[s] to points[s + 1]. Segments 0 and Count - 2 touch the ports.
        for (var s = 1; s <= points.Count - 3; s++) {
            var from = points[s];
            var to = points[s + 1];
            var horizontal = from.Y == to.Y;
            var forward = horizontal ? from.X < to.X : from.Y < to.Y;
            yield return horizontal
                ? new Track(wire, s, true, from.Y, Math.Min(from.X, to.X), Math.Max(from.X, to.X), forward)
                : new Track(wire, s, false, from.X, Math.Min(from.Y, to.Y), Math.Max(from.Y, to.Y), forward);
        }
    }

    // Lines closer than a wire's width draw as one line, so their tracks belong together.
    private static IEnumerable<List<Track>> SplitIntoLines(IEnumerable<Track> tracks) {
        foreach (var direction in tracks.GroupBy(track => track.Horizontal)) {
            var line = new List<Track>();
            foreach (var track in direction.OrderBy(track => track.Line)) {
                if (line.Count > 0 && track.Line - line[^1].Line >= SameLineTolerance) {
                    yield return line;
                    line = [];
                }
                line.Add(track);
            }
            if (line.Count > 0) yield return line;
        }
    }

    // Tracks on one line form a bundle while their extents overlap.
    private static IEnumerable<List<Track>> SplitIntoBundles(IEnumerable<Track> line) {
        var bundle = new List<Track>();
        var reach = double.NegativeInfinity;
        foreach (var track in line.OrderBy(track => track.Low)) {
            if (bundle.Count > 0 && track.Low >= reach) {
                yield return bundle;
                bundle = [];
            }
            bundle.Add(track);
            reach = bundle.Count == 1 ? track.High : Math.Max(reach, track.High);
        }
        if (bundle.Count > 0) yield return bundle;
    }

    private static void AssignOffsets(List<Track> bundle, IReadOnlyList<Point>[] polylines, double[][] offsets) {
        if (bundle.Count < 2) return;
        var ordered = new List<Track>();
        foreach (var track in bundle.OrderBy(track => track.Wire)) {
            var index = ordered.Count;
            while (index > 0 && Compare(track, ordered[index - 1], polylines) < 0) index--;
            ordered.Insert(index, track);
        }
        var gap = Math.Clamp(EditorConstants.GridSpacing / ordered.Count, MinimumGap, MaximumGap);
        for (var rank = 0; rank < ordered.Count; rank++) {
            offsets[ordered[rank].Wire][ordered[rank].Segment] = (rank - (ordered.Count - 1) / 2d) * gap;
        }
    }

    // Two wires that share a stretch must keep the same relative side through every corner of it, or
    // they would cross at a bend. The side is fixed where they part, so follow them to that point.
    // Returns negative when the first track belongs on the lower coordinate.
    private static int Compare(Track first, Track second, IReadOnlyList<Point>[] polylines) {
        if (first.Forward == second.Forward) {
            var a = polylines[first.Wire];
            var b = polylines[second.Wire];
            var travel = first.Horizontal ? new Step(first.Forward ? 1 : -1, 0) : new Step(0, first.Forward ? 1 : -1);
            var overlapStart = first.Forward ? Math.Max(first.Low, second.Low) : Math.Min(first.High, second.High);
            var overlapEnd = first.Forward ? Math.Min(first.High, second.High) : Math.Max(first.Low, second.Low);

            var side = SideWhereTheyPart(a, first.Segment, b, second.Segment,
                PointOn(first, overlapStart), travel);
            if (side == 0) {
                // They run together to the end of the wires, so look at where they joined instead.
                side = SideWhereTheyPart(Reverse(a), a.Count - 2 - first.Segment, Reverse(b), b.Count - 2 - second.Segment,
                    PointOn(first, overlapEnd), new Step(-travel.X, -travel.Y));
                travel = new Step(-travel.X, -travel.Y);
            }
            if (side != 0) {
                // Facing along the travel direction, "left" is the lower coordinate for horizontal travel
                // toward +x and for vertical travel toward -y.
                var leftIsLower = first.Horizontal ? travel.X > 0 : travel.Y < 0;
                return side > 0 == leftIsLower ? -1 : 1;
            }
        }
        return first.Wire.CompareTo(second.Wire);
    }

    private static Point PointOn(Track track, double along) =>
        track.Horizontal ? new Point(along, track.Line) : new Point(track.Line, along);

    private static IReadOnlyList<Point> Reverse(IReadOnlyList<Point> points) => points.Reverse().ToArray();

    // Follows both wires from a shared point. Returns 1 if the first wire leaves to the left of the
    // second one, -1 if to the right, and 0 if they never part before one of them ends.
    private static int SideWhereTheyPart(IReadOnlyList<Point> a, int segmentA, IReadOnlyList<Point> b, int segmentB,
        Point position, Step travel) {
        while (true) {
            var distanceA = Math.Abs(a[segmentA + 1].X - position.X) + Math.Abs(a[segmentA + 1].Y - position.Y);
            var distanceB = Math.Abs(b[segmentB + 1].X - position.X) + Math.Abs(b[segmentB + 1].Y - position.Y);
            var step = Math.Min(distanceA, distanceB);
            position = new Point(position.X + travel.X * step, position.Y + travel.Y * step);
            var nextA = distanceA == step ? TurnAtEnd(a, ref segmentA) : travel;
            var nextB = distanceB == step ? TurnAtEnd(b, ref segmentB) : travel;
            if (nextA is not { } directionA || nextB is not { } directionB) return 0;
            if (directionA == directionB) {
                travel = directionA;
                continue;
            }
            return Math.Sign(Leftness(travel, directionA) - Leftness(travel, directionB));
        }
    }

    // Screen coordinates, y down: facing +x, up is left.
    private static int Leftness(Step travel, Step direction) => travel.Y * direction.X - travel.X * direction.Y;

    private static Step? TurnAtEnd(IReadOnlyList<Point> points, ref int segment) {
        if (segment + 2 >= points.Count) return null;
        segment++;
        return new Step(Math.Sign(points[segment + 1].X - points[segment].X),
            Math.Sign(points[segment + 1].Y - points[segment].Y));
    }

    // A corner joins a horizontal and a vertical segment: it takes its y from the horizontal one's
    // track and its x from the vertical one's.
    private static IReadOnlyList<Point>? Apply(IReadOnlyList<Point> points, double[] offsets) {
        if (offsets.All(offset => offset == 0)) return null;
        var result = new List<Point>(points.Count + 2) { points[0] };
        for (var corner = 1; corner < points.Count - 1; corner++) {
            var incoming = offsets[corner - 1];
            var outgoing = offsets[corner];
            var corner0 = points[corner];
            var horizontalIn = points[corner - 1].Y == corner0.Y;
            var horizontalOut = corner0.Y == points[corner + 1].Y;
            if (horizontalIn == horizontalOut) {
                // A straight join between two tracks: step across between them.
                result.Add(horizontalIn ? new Point(corner0.X, corner0.Y + incoming) : new Point(corner0.X + incoming, corner0.Y));
                if (incoming != outgoing) {
                    result.Add(horizontalIn ? new Point(corner0.X, corner0.Y + outgoing) : new Point(corner0.X + outgoing, corner0.Y));
                }
            } else {
                result.Add(horizontalIn ? new Point(corner0.X + outgoing, corner0.Y + incoming)
                    : new Point(corner0.X + incoming, corner0.Y + outgoing));
            }
        }
        result.Add(points[^1]);
        return result;
    }
}
