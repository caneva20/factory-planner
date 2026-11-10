using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using FactoryPlanner.UI.Routing;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace FactoryPlanner.UI.Tests;

/// <summary>
/// Deterministic routing benchmarks, gated behind FACTPLANNER_PERF=1 so ordinary test runs skip them.
/// Writes a report to FACTPLANNER_PERF_OUT. When FACTPLANNER_GOLDEN points at a file, the run pins the
/// combined route-output fingerprint to it: an absent file is created, an existing file must match, so
/// perf work can be checked for influence on routed shapes.
/// </summary>
public sealed class RoutingBenchmarkTests {
    private const double LaneSpacing = 25;
    private const double CanvasWidth = 2400;
    private const double CanvasHeight = 1800;
    private const string PerfFolder = "/tmp/opencode/factoryplanner/perf";

    [AvaloniaFact]
    public void Benchmarks() {
        if (Environment.GetEnvironmentVariable("FACTPLANNER_PERF") != "1") return;
        RoutingPerf.Reset(); // the run prints the router's internal phase totals, so start at zero
        var report = new BenchReport();
        var fingerprints = new List<string>();
        RunAll(report, fingerprints);
        CheckGoldenFingerprint(report, fingerprints);

        var path = Environment.GetEnvironmentVariable("FACTPLANNER_PERF_OUT") ?? Path.Combine(PerfFolder, "report.txt");
        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        var text = report.Render();
        File.WriteAllText(path, text);
        Console.WriteLine(text);
    }

    private static void RunAll(BenchReport report, List<string> fingerprints) {
        var sparse = NodePairsScenario("sparse", new Lcg(1234), 60, 80);
        var dense = NodePairsScenario("dense", new Lcg(5678), 100, 150);
        var corridor = CorridorScenario();
        var spread = BundleScenario("bundle-spread", 4, trunk: false, fanout: 6);
        var trunk = BundleScenario("bundle-trunk", 4, trunk: true, fanout: 6);
        var clusters = ClustersScenario();

        MeasureScenario(report, fingerprints, sparse, passes: 3);
        var denseResult = MeasureScenario(report, fingerprints, dense, passes: 3);
        MeasureScenario(report, fingerprints, corridor, passes: 3);
        MeasureScenario(report, fingerprints, spread, passes: 3);
        MeasureScenario(report, fingerprints, trunk, passes: 3);
        var clustersResult = MeasureScenario(report, fingerprints, clusters, passes: 3);
        MeasurePartialReroute(report, dense);
        MeasurePartialLocalReroute(report, clusters);

        MeasureHoverSweep(report, denseResult.Points);
        MeasurePolylineSweep(report, denseResult.Points);

        report.Add(
            $"route core   {(RoutingPerf.RouterSetupMicros + RoutingPerf.RouterSearchMicros) / 1000.0,9:F2} ms",
            $"setup {RoutingPerf.RouterSetupMicros / 1000.0:F2} ms, search {RoutingPerf.RouterSearchMicros / 1000.0:F2} ms "
            + "across every route above (setup = coordinate grid plus edge tables, search = the queue loop)");
    }

    private sealed record Scenario(string Name, Rect[] Obstacles, (Point Start, Point End, object? Net)[] Wires);

    private sealed record PassResult(IReadOnlyList<Point>[] Points, int FallbackCount);

    private sealed class BenchReport {
        private readonly List<(string Row, string? Note)> _entries = [];

        public void Add(string row, string note = "") => _entries.Add((row, note.Length > 0 ? note : null));

        public string Render() {
            var builder = new StringBuilder();
            builder.AppendLine(CultureInfo.InvariantCulture,
                $"routing benchmark {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z  (timed rows in ms, lower is better)");
            foreach (var (row, note) in _entries) {
                builder.AppendLine(row);
                if (note != null) builder.AppendLine(CultureInfo.InvariantCulture, $"        {note}");
            }
            return builder.ToString();
        }
    }

    // Deterministic generator so runs and machines see identical workloads.
    private struct Lcg {
        private ulong _state;
        public Lcg(ulong seed) => _state = seed;
        public double Next() => ((_state = _state * 6364136223846793005ul + 1442695040888963407ul) >> 11)
            * (1.0 / 9007199254740992.0);
        public int Below(int max) => (int)(Next() * max);
    }

    private static List<Rect> PlaceNodes(Lcg random, int count) =>
        PlaceNodesIn(random, count, new Rect(0, 0, CanvasWidth, CanvasHeight));

    private static List<Rect> PlaceNodesIn(Lcg random, int count, Rect bounds) {
        var nodes = new List<Rect>();
        for (var created = 0; created < count; created++) {
            for (var attempt = 0; attempt < 40; attempt++) {
                var width = LaneSpacing * (1 + random.Below(6));
                var height = LaneSpacing * (2 + random.Below(4));
                var x = Math.Round((bounds.X + random.Next() * (bounds.Width - width * 3)) / LaneSpacing) * LaneSpacing;
                var y = Math.Round((bounds.Y + random.Next() * (bounds.Height - height * 3)) / LaneSpacing) * LaneSpacing;
                if (nodes.Any(existing => existing.Inflate(LaneSpacing * 2).Intersects(new Rect(x, y, width, height)))) continue;
                nodes.Add(new Rect(x, y, width, height));
                break;
            }
        }
        return nodes;
    }

    // Ports sit on node edges like the editor: right edge of the output node, left edge of the input node.
    private static (Point Start, Point End) WireEndpoints(Lcg random, List<Rect> nodes) {
        Rect outputNode, inputNode;
        do {
            outputNode = nodes[random.Below(nodes.Count)];
            inputNode = nodes[random.Below(nodes.Count)];
        } while (outputNode == inputNode);

        var startRow = Math.Round(outputNode.Top + LaneSpacing * (1 + random.Below((int)(outputNode.Height / LaneSpacing) - 1)));
        var endRow = Math.Round(inputNode.Top + LaneSpacing * (1 + random.Below((int)(inputNode.Height / LaneSpacing) - 1)));
        return (new Point(outputNode.Right, startRow), new Point(inputNode.Left, endRow));
    }

    private static Scenario NodePairsScenario(string name, Lcg random, int nodeCount, int wireCount) {
        var nodes = PlaceNodes(random, nodeCount);
        var requests = new (Point Start, Point End, object? Net)[wireCount];
        for (var i = 0; i < wireCount; i++) {
            var (start, end) = WireEndpoints(random, nodes);
            requests[i] = (start, end, null);
        }
        return new Scenario(name, nodes.Select(rect => rect.Inflate(10)).ToArray(), requests);
    }

    // One output feeding several inputs: sibling and trunk nets share lanes on purpose.
    private static Scenario BundleScenario(string name, int branchCount, bool trunk, int fanout) {
        var ports = new List<Point>();
        for (var port = 0; port < branchCount; port++) ports.Add(new Point(LaneSpacing * 4, LaneSpacing * (10 + port * 8)));
        var requests = new (Point Start, Point End, object? Net)[ports.Count * fanout];
        var index = 0;
        foreach (var port in ports) {
            var output = port + new Vector(LaneSpacing, 0);
            for (var wire = 0; wire < fanout; wire++) {
                var end = new Point(LaneSpacing * (80 + wire * 6),
                    LaneSpacing * (18 + wire * 12 + ((int)(port.Y / LaneSpacing - 10) % 3)));
                requests[index++] = (output, end, trunk ? new TrunkNet(port) : port);
            }
        }
        return new Scenario(name, [], requests);
    }

    // Wall columns with stacked nodes force every wire through the same few openings.
    private static Scenario CorridorScenario() {
        var obstacles = new List<Rect>();
        for (var wall = 0; wall < 2; wall++) {
            var column = LaneSpacing * (28 + wall * 32);
            for (var y = LaneSpacing * 4; y + LaneSpacing * 2 <= CanvasHeight - LaneSpacing * 4; y += LaneSpacing * 3) {
                obstacles.Add(new Rect(column, y, LaneSpacing * 2, LaneSpacing * 2).Inflate(10));
            }
        }
        var leftNodes = new List<Rect>();
        var rightNodes = new List<Rect>();
        for (var y = LaneSpacing * 16; y <= CanvasHeight - LaneSpacing * 16; y += LaneSpacing * 14) {
            leftNodes.Add(new Rect(LaneSpacing * 2, y, LaneSpacing * 6, LaneSpacing * 4));
            rightNodes.Add(new Rect(CanvasWidth - LaneSpacing * 8, y + LaneSpacing * 7, LaneSpacing * 6, LaneSpacing * 4));
        }
        var random = new Lcg(99);
        var requests = new (Point Start, Point End, object? Net)[28];
        for (var i = 0; i < requests.Length; i++) {
            var output = leftNodes[random.Below(leftNodes.Count)];
            var input = rightNodes[random.Below(rightNodes.Count)];
            requests[i] = (
                new Point(output.Right, output.Top + LaneSpacing * 2),
                new Point(input.Left, input.Top + LaneSpacing * 2), null);
        }
        return new Scenario("corridor", obstacles.ToArray(), requests);
    }

    // Two disjoint dense clusters far apart plus a few inter-cluster wires, modelling plans that
    // hold several unrelated graphs: dragging inside cluster A should only cost wires near it.
    // The clusters deliberately extend beyond the shared canvas constants.
    private static Scenario ClustersScenario() {
        var random = new Lcg(777);
        var clusterA = PlaceNodesIn(random, 12, new Rect(LaneSpacing, LaneSpacing, LaneSpacing * 64, LaneSpacing * 24));
        var clusterB = PlaceNodesIn(random, 12, new Rect(LaneSpacing * 92, LaneSpacing * 52, LaneSpacing * 64, LaneSpacing * 24));
        var nodes = clusterA.Concat(clusterB).ToList();
        var requests = new List<(Point Start, Point End, object? Net)>();
        foreach (var cluster in new[] { clusterA, clusterB }) {
            for (var wire = 0; wire < 20; wire++) {
                var (start, end) = WireEndpoints(random, cluster);
                requests.Add((start, end, null));
            }
        }
        for (var wire = 0; wire < 4; wire++) {
            var (start, _) = WireEndpoints(random, clusterA);
            var (_, end) = WireEndpoints(random, clusterB);
            requests.Add((start, end, null));
        }
        return new Scenario("two-clusters", nodes.Select(rect => rect.Inflate(10)).ToArray(), requests.ToArray());
    }

    // Sequential full passes mirror PlanEditor.RouteWires: each wire routes against every predecessor,
    // sharing one OccupiedRoute per wire through a reused slice buffer.
    private static PassResult RunPass(Scenario scenario) {
        var count = scenario.Wires.Length;
        var entries = new OccupiedRoute[count];
        var slice = new OccupiedRoute[count];
        var results = new IReadOnlyList<Point>[count];
        var fallbackCount = 0;
        for (var index = 0; index < count; index++) {
            var (start, end, net) = scenario.Wires[index];
            var taken = 0;
            for (var other = 0; other < index; other++) {
                slice[taken++] = entries[other] ??= new OccupiedRoute(results[other], scenario.Wires[other].Net);
            }
            var route = OrthogonalRouter.Route(new RouteRequest(start, end, net), scenario.Obstacles,
                new ArraySegment<OccupiedRoute>(slice, 0, taken));
            if (route.UsedFallback) fallbackCount++;
            results[index] = route.Points;
        }
        return new PassResult(results, fallbackCount);
    }

    private static PassResult MeasureScenario(BenchReport report, List<string> fingerprints, Scenario scenario,
        int passes) {
        var warmup = RunPass(scenario); // discarded, feeds the fingerprint
        fingerprints.Add(Fingerprint(scenario.Name, warmup));

        var fastest = double.MaxValue;
        PassResult? result = null;
        for (var pass = 0; pass < passes; pass++) {
            var sw = Stopwatch.StartNew();
            result = RunPass(scenario);
            sw.Stop();
            fastest = Math.Min(fastest, sw.Elapsed.TotalMilliseconds);
        }
        report.Add(
            $"fullpass  {scenario.Name,-16}{fastest,9:F2} ms",
            $"{scenario.Wires.Length} wires, {scenario.Obstacles.Length} obstacles, {result!.FallbackCount} fallback routes, fingerprint {Fingerprint(scenario.Name, result)}");
        return result!;
    }

    // Partial passes mirror the drag pipeline: a few wires reroute, the rest count as occupied as-is.
    private static void MeasurePartialReroute(BenchReport report, Scenario scenario, int rerouteCount = 12) {
        var baseline = RunPass(scenario);
        RunPartial(scenario, baseline, Enumerable.Range(0, rerouteCount).ToHashSet()); // warmup, discarded

        var fastest = double.MaxValue;
        for (var pass = 0; pass < 3; pass++) {
            var sw = Stopwatch.StartNew();
            RunPartial(scenario, baseline, Enumerable.Range(0, rerouteCount).ToHashSet());
            sw.Stop();
            fastest = Math.Min(fastest, sw.Elapsed.TotalMilliseconds);
        }
        report.Add(
            $"drag-partial {scenario.Name,-11}{fastest,9:F2} ms",
            $"{rerouteCount} of {scenario.Wires.Length} wires reroute, {scenario.Wires.Length - rerouteCount} frozen");
    }

    // The proposed drag-tick selection: wires whose endpoints touch a moved node's old or new
    // footprint, or whose route polyline crosses either head of the sweep, mirroring the future
    // old+new sweep in PlanEditor.AffectedWires. Frozen wires count as occupied from the start.
    private static void MeasurePartialLocalReroute(BenchReport report, Scenario scenario) {
        var baseline = RunPass(scenario);
        var footprint = scenario.Obstacles[0]; // a cluster A node, inflated by the editor's 10 px margin
        var swept = new Rect(footprint.X + LaneSpacing * 2, footprint.Y + LaneSpacing, footprint.Width, footprint.Height);
        var selection = new HashSet<int>();
        for (var index = 0; index < scenario.Wires.Length; index++) {
            var (start, end, _) = scenario.Wires[index];
            if (TouchesFootprint(baseline.Points[index], start, end, footprint)
                || TouchesFootprint(baseline.Points[index], start, end, swept)) {
                selection.Add(index);
            }
        }
        RunPartial(scenario, baseline, selection); // warmup, discarded

        var fastest = double.MaxValue;
        for (var pass = 0; pass < 3; pass++) {
            var sw = Stopwatch.StartNew();
            RunPartial(scenario, baseline, selection);
            sw.Stop();
            fastest = Math.Min(fastest, sw.Elapsed.TotalMilliseconds);
        }
        report.Add(
            $"drag-local  {scenario.Name,-11}{fastest,9:F2} ms",
            $"{selection.Count} of {scenario.Wires.Length} wires reroute (one node moved, old+new footprint sweep), {scenario.Wires.Length - selection.Count} frozen");
    }

    // Endpoint contact plus per-leg interior crossing, exactly what the editor will select on.
    private static bool TouchesFootprint(IReadOnlyList<Point> polyline, Point start, Point end, Rect footprint) {
        if (footprint.Contains(start) || footprint.Contains(end)) return true;
        for (var leg = 1; leg < polyline.Count; leg++) {
            if (OrthogonalRouter.CrossesInterior(polyline[leg - 1], polyline[leg], footprint)) return true;
        }
        return false;
    }

    private static void RunPartial(Scenario scenario, PassResult baseline, IReadOnlySet<int> reroute) {
        // Selected wires reroute in wire order, the other wires never reroute. Sibling nets follow each
        // occupied wire, and entries are built at first reference like the editor's redraw.
        var count = scenario.Wires.Length;
        var entries = new OccupiedRoute[count];
        var slice = new OccupiedRoute[count];
        var fresh = new IReadOnlyList<Point>[count];
        for (var i = 0; i < count; i++) {
            if (!reroute.Contains(i)) continue;
            var (start, end, net) = scenario.Wires[i];
            var taken = 0;
            for (var other = 0; other < count; other++) {
                if (other == i) continue;
                if (reroute.Contains(other) && other >= i) continue;
                var points = reroute.Contains(other) ? fresh[other] : baseline.Points[other];
                slice[taken++] = entries[other] ??= new OccupiedRoute(points, scenario.Wires[other].Net);
            }
            var route = OrthogonalRouter.Route(new RouteRequest(start, end, net), scenario.Obstacles,
                new ArraySegment<OccupiedRoute>(slice, 0, taken));
            fresh[i] = route.Points;
        }
    }

    // Current hover cost: point probes against every wire, walking drawn geometry like the current
    // ConnectionPathView.HitTestRoute. Rendering owns geometry building in the app, so build cost is
    // a separate row from the sweep.
    private static void MeasureHoverSweep(BenchReport report, IReadOnlyList<Point>[] wirePoints, int probeCount = 20) {
        var buildStart = Stopwatch.GetTimestamp();
        var geometries = wirePoints.Select(BuildLegacyLegs).ToArray();
        var buildMs = (Stopwatch.GetTimestamp() - buildStart) * 1000 / Stopwatch.Frequency;

        var probes = Probes(new Lcg(4242), probeCount);
        GeometryHitSweep(geometries, probes); // warmup, discarded

        var fastest = double.MaxValue;
        for (var pass = 0; pass < 3; pass++) {
            var sw = Stopwatch.StartNew();
            GeometryHitSweep(geometries, probes);
            sw.Stop();
            fastest = Math.Min(fastest, sw.Elapsed.TotalMilliseconds);
        }
        report.Add(
            $"sweep-hover geometry    {fastest,9:F2} ms",
            $"{wirePoints.Length} wires x {probeCount} probes, tolerance 8, geometry walk");
        report.Add(
            $"sweep-hover build       {buildMs,9:F2} ms",
            "one-time leg geometry build feeding the sweep above");
    }

    // Candidate hover cost for item A: the same probes against raw route polylines through
    // RouteHitTester, including per-leg bounding-box prefilters.
    private static void MeasurePolylineSweep(BenchReport report, IReadOnlyList<Point>[] wirePoints, int probeCount = 20) {
        var probes = Probes(new Lcg(4242), probeCount);
        PolylineHitSweep(wirePoints, probes); // warmup, discarded

        var fastest = double.MaxValue;
        for (var pass = 0; pass < 3; pass++) {
            var sw = Stopwatch.StartNew();
            PolylineHitSweep(wirePoints, probes);
            sw.Stop();
            fastest = Math.Min(fastest, sw.Elapsed.TotalMilliseconds);
        }
        report.Add(
            $"sweep-hover polyline    {fastest,9:F2} ms",
            $"{wirePoints.Length} wires x {probeCount} probes, tolerance 8, RouteHitTester");
    }

    private static Point[] Probes(Lcg random, int count) {
        var probes = new Point[count];
        for (var i = 0; i < count; i++) {
            probes[i] = new Point(random.Next() * CanvasWidth, random.Next() * CanvasHeight);
        }
        return probes;
    }

    private static void GeometryHitSweep(PathGeometry[] legs, Point[] probes) {
        foreach (var probe in probes) {
            (int, double, Point)? hit = null;
            for (var wire = 0; wire < legs.Length; wire++) {
                var found = WalkGeometry(legs[wire], probe, 8);
                if (found is { } candidate && (hit == null || candidate.Distance < hit.Value.Item2)) hit = (wire, candidate.Distance, candidate.Point);
            }
        }
    }

    private static void PolylineHitSweep(IReadOnlyList<Point>[] wirePoints, Point[] probes) {
        foreach (var probe in probes) {
            (int, double, Point)? hit = null;
            for (var wire = 0; wire < wirePoints.Length; wire++) {
                var found = RouteHitTester.FindNearest(wirePoints[wire], probe, 8);
                if (found is { } candidate && (hit == null || candidate.Distance < hit.Value.Item2)) hit = (wire, candidate.Distance, candidate.Point);
            }
        }
    }

    private static (double Distance, Point Point)? WalkGeometry(PathGeometry geometry, Point position,
        double tolerance) {
        (double Distance, Point Point)? hit = null;
        var length = geometry.ContourLength;
        var steps = Math.Clamp((int)Math.Ceiling(length / Math.Max(2, tolerance / 2)), 1, 8192);
        Point? previous = null;
        for (var step = 0; step <= steps; step++) {
            if (!geometry.TryGetPointAtDistance(length * step / steps, out var point)) continue;
            var nearest = point;
            if (previous is { } from) {
                var delta = point - from;
                var squaredLength = delta.X * delta.X + delta.Y * delta.Y;
                if (squaredLength > 0) {
                    var offset = position - from;
                    var fraction = Math.Clamp((offset.X * delta.X + offset.Y * delta.Y) / squaredLength, 0, 1);
                    nearest = from + delta * fraction;
                }
            }
            previous = point;
            var distance = Euclidean(nearest, position);
            if (distance <= tolerance && (hit == null || distance < hit.Value.Distance)) hit = (distance, nearest);
        }
        return hit;
    }

    // Mirrors ConnectionPathView.CreateRoundedPolyline so sweep workloads match drawn legs.
    private static PathGeometry BuildLegacyLegs(IReadOnlyList<Point> points) {
        var simplified = new List<Point>();
        foreach (var point in points) {
            if (simplified.Count > 0 && simplified[^1] == point) continue;
            if (simplified.Count > 1 && AreCollinear(simplified[^2], simplified[^1], point)) {
                simplified[^1] = point;
            } else {
                simplified.Add(point);
            }
        }

        var figure = new PathFigure { StartPoint = simplified[0], IsClosed = false, Segments = [] };
        for (var index = 1; index < simplified.Count - 1; index++) {
            var corner = simplified[index];
            var previous = simplified[index - 1];
            var next = simplified[index + 1];
            var radius = Math.Min(LaneSpacing * .35,
                Math.Min(Euclidean(previous, corner), Euclidean(corner, next)) / 2);
            figure.Segments.Add(new LineSegment { Point = MoveTowards(corner, previous, radius) });
            figure.Segments.Add(new QuadraticBezierSegment { Point1 = corner, Point2 = MoveTowards(corner, next, radius) });
        }
        figure.Segments.Add(new LineSegment { Point = simplified[^1] });
        return new PathGeometry { Figures = [figure] };
    }

    private static bool AreCollinear(Point first, Point second, Point third) {
        return Math.Abs(
            (second.X - first.X) * (third.Y - second.Y)
            - (second.Y - first.Y) * (third.X - second.X)
        ) < .001 && (second.X - first.X) * (third.X - second.X)
            + (second.Y - first.Y) * (third.Y - second.Y) >= 0;
    }

    private static Point MoveTowards(Point from, Point to, double distance) {
        var length = Euclidean(from, to);
        return new Point(from.X + (to.X - from.X) * distance / length,
            from.Y + (to.Y - from.Y) * distance / length);
    }

    private static double Euclidean(Point a, Point b) {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private static string Fingerprint(string scenarioName, PassResult pass) {
        var builder = new StringBuilder();
        foreach (var wire in pass.Points) {
            foreach (var point in wire) {
                builder.Append(CultureInfo.InvariantCulture, $"{point.X:R},{point.Y:R};");
            }
        }
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())))[..16];
        return $"{scenarioName}:{hash}";
    }

    private static void CheckGoldenFingerprint(BenchReport report, List<string> fingerprints) {
        var combined = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", fingerprints))))[..16];
        var goldenPath = Environment.GetEnvironmentVariable("FACTPLANNER_GOLDEN");
        if (goldenPath == null) {
            report.Add($"golden         {combined}", "routed-points fingerprint; set FACTPLANNER_GOLDEN to pin it");
        } else if (!File.Exists(goldenPath)) {
            var folder = Path.GetDirectoryName(goldenPath);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            File.WriteAllText(goldenPath, combined + Environment.NewLine);
            report.Add($"golden         {combined} created", goldenPath);
        } else {
            var expected = File.ReadAllText(goldenPath).Trim();
            Assert.True(expected == combined,
                "routed points changed since the pinned baseline:\n"
                + $"golden {expected}, current {combined}\n{string.Join("\n", fingerprints)}");
            report.Add($"golden         {combined} matches", goldenPath);
        }
    }
}
