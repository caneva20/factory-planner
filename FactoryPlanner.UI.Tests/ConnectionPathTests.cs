using Avalonia;
using Avalonia.Headless.XUnit;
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
}
