using Avalonia;
using FactoryPlanner.UI.Routing;
using Xunit;

namespace FactoryPlanner.UI.Tests;

public sealed class RouteHitTesterTests {
    [Fact]
    public void HorizontalLegFindsNearestTrackPoint() {
        var points = new Point[] { new(0, 0), new(100, 0) };
        var hit = RouteHitTester.FindNearest(points, new Point(50, 4), 8);

        Assert.NotNull(hit);
        Assert.Equal(4, hit!.Value.Distance, 10);
        Assert.Equal(new Point(50, 0), hit.Value.Point);
    }

    [Fact]
    public void FartherThanToleranceReturnsNull() {
        var points = new Point[] { new(0, 0), new(100, 0) };

        Assert.Null(RouteHitTester.FindNearest(points, new Point(50, 9), 8));
        Assert.Null(RouteHitTester.FindNearest(points, new Point(50, 20), 8));
    }

    [Fact]
    public void ProjectionClampsToSegmentEnds() {
        var points = new Point[] { new(0, 0), new(100, 0) };
        var hit = RouteHitTester.FindNearest(points, new Point(140, 3), 50);

        Assert.NotNull(hit);
        Assert.Equal(new Point(100, 0), hit!.Value.Point);
        Assert.Equal(40.111, hit.Value.Distance, 2);
    }

    [Fact]
    public void BoundaryDistanceInclusive() {
        var points = new Point[] { new(0, 0), new(100, 0) };

        var at = RouteHitTester.FindNearest(points, new Point(50, 8), 8);
        Assert.NotNull(at);
        Assert.Equal(8, at!.Value.Distance, 10);

        Assert.Null(RouteHitTester.FindNearest(points, new Point(50, 9), 8));
    }

    [Fact]
    public void ZeroLengthSegmentsCollapseToTheirPoint() {
        var degeneratePair = new Point[] { new(50, 50), new(50, 50) };
        var pairHit = RouteHitTester.FindNearest(degeneratePair, new Point(55, 50), 8);
        Assert.NotNull(pairHit);
        Assert.Equal(5, pairHit!.Value.Distance, 10);
        Assert.Equal(new Point(50, 50), pairHit.Value.Point);

        var single = new Point[] { new(7, 9) };
        var onPoint = RouteHitTester.FindNearest(single, new Point(7, 9), 8);
        Assert.NotNull(onPoint);
        Assert.Equal(0, onPoint!.Value.Distance, 10);

        Assert.Null(RouteHitTester.FindNearest(single, new Point(30, 9), 8));
        Assert.Null(RouteHitTester.FindNearest(Array.Empty<Point>(), new Point(7, 9), 8));
    }

    [Fact]
    public void CornerPolylineReportsNearestSegment() {
        var points = new Point[] { new(0, 0), new(100, 0), new(100, 100) };
        var hit = RouteHitTester.FindNearest(points, new Point(96, 96), 8);

        Assert.NotNull(hit);
        Assert.Equal(4, hit!.Value.Distance, 10);
        Assert.Equal(new Point(100, 96), hit.Value.Point);
    }

    [Fact]
    public void LegSearchSkipsNullAndIndexesWinners() {
        IReadOnlyList<Point>?[] legs = [
            new Point[] { new(0, 0), new(10, 0) },
            null,
            new Point[] { new(0, 6), new(10, 6) },
        ];

        var hit = RouteHitTester.FindNearest(legs, new Point(5, 7), 8);

        Assert.NotNull(hit);
        Assert.Equal(2, hit!.Value.Leg);
        Assert.Equal(1, hit.Value.Distance, 10);
        Assert.Equal(new Point(5, 6), hit.Value.Point);
    }

    [Fact]
    public void EarlierLegWinsDistanceTies() {
        IReadOnlyList<Point>?[] legs = [
            new Point[] { new(0, 0), new(10, 0) },
            new Point[] { new(0, 2), new(10, 2) },
        ];

        var hit = RouteHitTester.FindNearest(legs, new Point(5, 1), 8);

        Assert.NotNull(hit);
        Assert.Equal(0, hit!.Value.Leg);
        Assert.Equal(1, hit.Value.Distance, 10);
    }

    [Fact]
    public void OutOfBoundsLegShortCircuits() {
        var legs = new IReadOnlyList<Point>?[] { new Point[] { new(0, 0), new(10, 0) } };

        Assert.Null(RouteHitTester.FindNearest(legs, new Point(500, 500), 8));
    }
}
