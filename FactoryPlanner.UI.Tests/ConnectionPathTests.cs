using Avalonia;
using Avalonia.Headless.XUnit;
using FactoryPlanner.UI.Routing;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class ConnectionPathTests {
    [AvaloniaTheory]
    [InlineData(ConnectionStyle.Orthogonal)]
    [InlineData(ConnectionStyle.Curved)]
    [InlineData(ConnectionStyle.AutoRoutedOrthogonal)]
    public void EveryStylePassesThroughExactOrderedWaypoints(ConnectionStyle style) {
        var path = new ConnectionPathView();
        Point[] points = [new(173, -77), new(-52, 253), new(451, 51)];
        path.Draw(new Point(0, 0), PortSide.Right, new Point(600, 200), PortSide.Left, style, points);

        foreach (var point in points) {
            var hit = path.HitTestRoute(point, .01);
            Assert.NotNull(hit);
            Assert.Equal(0, hit.Value.Distance, 5);
        }
        Assert.Null(path.HitTestRoute(new Point(2000, 2000), 8));
    }

    [AvaloniaTheory]
    [InlineData(ConnectionStyle.Orthogonal)]
    [InlineData(ConnectionStyle.Curved)]
    [InlineData(ConnectionStyle.AutoRoutedOrthogonal)]
    public void HitTestingIdentifiesInsertionLeg(ConnectionStyle style) {
        var path = new ConnectionPathView();
        path.Draw(new Point(0, 0), PortSide.Right, new Point(600, 0), PortSide.Left,
            style, [new Point(200, 0), new Point(400, 0)]);
        Assert.Equal(0, path.HitTestRoute(new Point(100, 0), 8)!.Value.Leg);
        Assert.Equal(1, path.HitTestRoute(new Point(300, 0), 8)!.Value.Leg);
        Assert.Equal(2, path.HitTestRoute(new Point(500, 0), 8)!.Value.Leg);
    }

    [AvaloniaFact]
    public void UnchangedLegsSkipTheRouter() {
        var path = new ConnectionPathView();
        var obstacles = new List<Rect> { new Rect(180, 40, 80, 80) };
        RoutingPerf.Reset();
        var draw = () => path.Draw(new Point(0, 0), PortSide.Right, new Point(500, 0), PortSide.Left,
            ConnectionStyle.AutoRoutedOrthogonal, obstacles: obstacles);

        draw();
        var routedOnFirstDraw = RoutingPerf.CacheRouted;
        draw();
        Assert.Equal(routedOnFirstDraw, RoutingPerf.CacheRouted);
        Assert.True(RoutingPerf.CacheSkips > 0, "an unchanged redraw should serve the leg from its cache.");

        // An obstacle inside the route window is part of the dependency set: the cache must miss.
        obstacles.Add(new Rect(300, 10, 40, 40));
        draw();
        Assert.True(RoutingPerf.CacheRouted > routedOnFirstDraw, "a changed windowed obstacle must route again.");
    }
}
