using Avalonia;
using FactoryPlanner.UI.Routing;

namespace FactoryPlanner.UI.Tests;

public sealed class OrthogonalRouterTests {
    [Fact]
    public void RoutesAroundObstaclesWithNegativeCoordinatesDeterministically() {
        var start = new Point(-200, -20);
        var end = new Point(200, -20);
        Rect[] obstacles = [new(-60, -80, 120, 120)];

        var route = OrthogonalRouter.Route(start, end, obstacles, []);

        Assert.False(route.UsedFallback);
        Assert.Equal(start, route.Points[0]);
        Assert.Equal(end, route.Points[^1]);
        AssertClear(route.Points, obstacles);
        Assert.Equal(route.Points, OrthogonalRouter.Route(start, end, obstacles, []).Points);
    }

    [Fact]
    public void PrefersParallelLaneToSharingAnExistingRoute() {
        var start = new Point(0, 0);
        var end = new Point(400, 0);
        var direct = OrthogonalRouter.Route(start, end, [], []);
        var routed = OrthogonalRouter.Route(start, end, [], [direct.Points]);

        Assert.False(routed.UsedFallback);
        Assert.Contains(routed.Points, point => point.Y != 0);
        Assert.All(routed.Points, point => {
            Assert.Equal(0, point.X % EditorConstants.GridSpacing);
            Assert.Equal(0, point.Y % EditorConstants.GridSpacing);
        });
        Assert.Equal(start, routed.Points[0]);
        Assert.Equal(end, routed.Points[^1]);
    }

    [Fact]
    public void CrossingRemainsAllowedWhenDetourCostsMore() {
        var route = OrthogonalRouter.Route(new Point(-100, 0), new Point(100, 0), [],
            [[new Point(0, -10000), new Point(0, 10000)]]);
        Assert.False(route.UsedFallback);
        Assert.All(route.Points, point => Assert.Equal(0, point.Y));
    }

    [Fact]
    public void EmbeddedAnchorCanEscapeWithoutIgnoringOtherObstacles() {
        var containing = new Rect(-50, -50, 100, 100);
        var blocking = new Rect(80, -60, 40, 120);
        var route = OrthogonalRouter.Route(new Point(0, 0), new Point(200, 0), [containing, blocking], []);
        Assert.False(route.UsedFallback);
        AssertClear(route.Points, [blocking]);
        Assert.Equal(new Point(0, 0), route.Points[0]);
    }

    [Fact]
    public void AvoidsAnExistingRouteWhenTheEndIsAboveTheStart() {
        var start = new Point(0, 0);
        var end = new Point(525, -350);
        var direct = OrthogonalRouter.Route(start, end, [], []);
        var routed = OrthogonalRouter.Route(start, end, [], [direct.Points]);

        Assert.False(routed.UsedFallback);
        Assert.NotEqual(direct.Points, routed.Points);
    }

    [Fact]
    public void OversizedSearchUsesBoundedOrthogonalFallback() {
        var obstacles = Enumerable.Range(0, 200).Select(i => new Rect(i * 35, i * 37, 2, 3)).ToArray();
        var route = OrthogonalRouter.Route(new Point(-100, -100), new Point(7000, 7400), obstacles, []);
        Assert.True(route.UsedFallback);
        Assert.Equal(new Point(-100, -100), route.Points[0]);
        Assert.Equal(new Point(7000, 7400), route.Points[^1]);
        AssertOrthogonal(route.Points);
    }

    [Fact]
    public void RepeatedOccupiedRoutesCannotBypassWorkBudgetWithASmallGrid() {
        IReadOnlyList<Point> occupied = [new(0, 0), new(400, 0)];
        var routes = Enumerable.Repeat(occupied, 9000).ToArray();
        var route = OrthogonalRouter.Route(new Point(0, 0), new Point(400, 0), [], routes);
        Assert.True(route.UsedFallback);
        Assert.Equal(new Point(0, 0), route.Points[0]);
        Assert.Equal(new Point(400, 0), route.Points[^1]);
        AssertOrthogonal(route.Points);
    }

    [Fact]
    public void CoincidentAnchorsRemainValid() {
        var point = new Point(10, -20);
        var route = OrthogonalRouter.Route(point, point, [], []);
        Assert.Equal([point], route.Points);
        Assert.False(route.UsedFallback);
    }

    [Fact]
    public void OffGridAnchorsUseOnlyTheirOwnRowsAndColumnsOffTheGrid() {
        var start = new Point(-213, -17);
        var end = new Point(287, 113);
        Rect[] obstacles = [new(-60, -80, 120, 160)];
        var route = OrthogonalRouter.Route(start, end, obstacles, []);
        Assert.False(route.UsedFallback);
        Assert.Equal(start, route.Points[0]);
        Assert.Equal(end, route.Points[^1]);
        AssertClear(route.Points, obstacles);
        for (var i = 1; i < route.Points.Count; i++) {
            var a = route.Points[i - 1];
            var b = route.Points[i];
            var lane = a.Y == b.Y ? a.Y : a.X;
            if (lane % EditorConstants.GridSpacing == 0) continue;
            var endpointLanes = a.Y == b.Y ? new[] { start.Y, end.Y } : [start.X, end.X];
            Assert.Contains(lane, endpointLanes);
        }
    }

    [Fact]
    public void DistantRoutesCanReuseTheSameGridLane() {
        var route = OrthogonalRouter.Route(new Point(500, 0), new Point(900, 0), [],
            [[new Point(0, 0), new Point(400, 0)]]);
        Assert.False(route.UsedFallback);
        Assert.Equal([new Point(500, 0), new Point(900, 0)], route.Points);
    }

    [Fact]
    public void RepeatedOccupiedAnchorsDoNotChangeLanePreference() {
        var start = new Point(0, 0);
        var end = new Point(400, 0);
        var first = OrthogonalRouter.Route(start, end, [], [[start, end]]);
        var repeated = OrthogonalRouter.Route(start, end, [], [[start, start, end, end]]);
        Assert.Equal(first.Points, repeated.Points);
    }

    [Fact]
    public void OverlapRemainsAllowedInASingleLaneCorridor() {
        var start = new Point(0, 0);
        var end = new Point(400, 0);
        Rect[] obstacles = [new(-10000, -10000, 20400, 9999), new(-10000, 1, 20400, 9999)];
        var route = OrthogonalRouter.Route(start, end, obstacles, [[start, end]]);
        Assert.False(route.UsedFallback);
        Assert.Equal([start, end], route.Points);
        AssertClear(route.Points, obstacles);
    }

    private static void AssertClear(IReadOnlyList<Point> points, IReadOnlyList<Rect> obstacles) {
        AssertOrthogonal(points);
        for (var i = 1; i < points.Count; i++) {
            Assert.All(obstacles, obstacle => Assert.False(OrthogonalRouter.CrossesInterior(points[i - 1], points[i], obstacle)));
        }
    }

    private static void AssertOrthogonal(IReadOnlyList<Point> points) {
        for (var i = 1; i < points.Count; i++) {
            Assert.True(points[i - 1].X == points[i].X || points[i - 1].Y == points[i].Y);
        }
    }
}
