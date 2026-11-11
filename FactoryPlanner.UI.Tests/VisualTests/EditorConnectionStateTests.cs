using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.UI.Views;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Tests.VisualTests;

/// <summary>
/// Mounted wire state, converted from the former Connections_* snapshot tests.
/// </summary>
public sealed class EditorConnectionStateTests {
    private static readonly Point Waypoint = new(475, 350);

    [AvaloniaFact]
    public async Task HighlightUsesSolidItemInkWithoutChangingTheRoute() {
        foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light }) {
            using var fixture = PlanEditorStateFixture.Open(1100, 720, theme,
                ConnectionStyle.AutoRoutedOrthogonal, waypoint: true);
            var paths = await SettleRoutes(fixture, all => all.Length == 4 && all.All(path => path.RoutingPoints.Count > 0));
            var wire = paths[0];
            wire.SetInsertionPreview(null);
            wire.SetHighlighted(false);
            var route = wire.RoutingPoints;
            var normal = wire.WirePen;
            Assert.Equal(3, normal.Thickness);
            Assert.Equal(new[] { 10d / 3, 2d }, normal.DashStyle!.Dashes);
            Assert.Equal(.9, wire.Opacity);

            wire.SetHighlighted(true);
            Assert.Equal(4, wire.WirePen.Thickness);
            Assert.Null(wire.WirePen.DashStyle);
            Assert.Same(normal.Brush, wire.WirePen.Brush);
            Assert.Equal(1, wire.Opacity);
            Assert.Same(route, wire.RoutingPoints);

            wire.SetHighlighted(false);
            Assert.Same(normal, wire.WirePen);
            wire.SetInsertionPreview(Waypoint);
            Assert.Equal(4, wire.WirePen.Thickness);
            Assert.Null(wire.WirePen.DashStyle);
            Assert.Same(route, wire.RoutingPoints);
        }
    }

    [AvaloniaFact]
    public async Task AutoRoutedWiresRouteThroughEditedWaypoints() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark,
            ConnectionStyle.AutoRoutedOrthogonal, waypoint: true);
        var paths = await SettleRoutes(fixture, all => all.Length == 4 && all.All(path => path.RoutingPoints.Count > 0));

        // Orthogonal routes keep every leg aligned to one axis.
        Assert.All(paths, path => {
            foreach (var (start, end) in path.RoutingPoints.Zip(path.RoutingPoints.Skip(1))) {
                Assert.True(Math.Abs(start.X - end.X) < .001 || Math.Abs(start.Y - end.Y) < .001);
            }
        });
        Assert.Single(paths.Where(path => path.RoutingPoints
            .Any(point => Math.Abs(point.X - Waypoint.X) < .5 && Math.Abs(point.Y - Waypoint.Y) < .5)));
    }

    [AvaloniaFact]
    public async Task CurvedWiresSweepThroughEditedWaypoints() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Light,
            ConnectionStyle.Curved, waypoint: true);
        var paths = await SettleRoutes(fixture, all => all.Length == 4
            && all.Any(path => path.HitTestRoute(Waypoint, .5) != null));

        // Curved routes draw arcs without publishing orthogonal merge points.
        Assert.All(paths, path => Assert.Empty(path.RoutingPoints));
        Assert.Single(paths.Where(path => path.HitTestRoute(Waypoint, .5) != null));
    }

    [AvaloniaFact]
    public async Task HoveringAWirePreviewsTheInsertionPointAndClearsAwayFromIt() {
        using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark,
            ConnectionStyle.AutoRoutedOrthogonal, waypoint: true);
        var paths = await SettleRoutes(fixture, all => all.Length == 4 && all.All(path => path.RoutingPoints.Count > 0));
        var hovered = paths.Single(path => path.RoutingPoints
            .Any(point => Math.Abs(point.X - Waypoint.X) < .5 && Math.Abs(point.Y - Waypoint.Y) < .5));

        var segment = hovered.RoutingPoints.Zip(hovered.RoutingPoints.Skip(1))
            .MaxBy(pair => Math.Abs(pair.Second.X - pair.First.X) + Math.Abs(pair.Second.Y - pair.First.Y));
        var midpoint = segment.First + (segment.Second - segment.First) / 2;
        fixture.Window.MouseMove(fixture.Screen(midpoint));
        paths = await SettleRoutes(fixture, all => all.Count(path => path.InsertionPreview != null) == 1);
        Assert.NotNull(hovered.InsertionPreview);

        fixture.Window.MouseMove(new Point(30, 30));
        paths = await SettleRoutes(fixture, all => all.All(path => path.InsertionPreview == null));
        Assert.All(paths, path => Assert.Null(path.InsertionPreview));
    }

    /// <summary>
    /// Wire routing settles through a dispatcher timer that a layout flush does
    /// not advance, so poll until the routes reached the expected state.
    /// </summary>
    private static async Task<ConnectionPathView[]> SettleRoutes(
        PlanEditorStateFixture fixture, Func<ConnectionPathView[], bool> ready) {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (true) {
            var paths = fixture.View.GetVisualDescendants().OfType<ConnectionPathView>().ToArray();
            if (ready(paths)) {
                return paths;
            }

            await Task.Delay(10, timeout.Token);
            Dispatcher.UIThread.RunJobs();
            fixture.Window.UpdateLayout();
        }
    }
}
