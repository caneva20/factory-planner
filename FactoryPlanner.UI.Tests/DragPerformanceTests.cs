using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Routing;
using FactoryPlanner.UI.Tests.E2E;
using FactoryPlanner.UI.Views;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using Xunit;

namespace FactoryPlanner.UI.Tests;

/// <summary>
/// Headless editor drag benchmark, gated behind FACTPLANNER_PERF=1 so ordinary runs skip it. Builds a
/// real plan with two disjoint clusters through the workspace catalog, reopens the plan via the
/// factory screen so the production binding and its per-tick fanout are in play, then drags a node
/// through the window's pointer pipeline one grid lane per tick. Every tick is timed against the
/// <see cref="RoutingPerf"/> counters, separating routing from the rest of the frame. Writes a report
/// to FACTPLANNER_PERF_OUT (defaults to /tmp/opencode/factoryplanner/perf/drag-report.txt; the routing
/// benchmark shares the variable, so capture the two filters separately).
/// </summary>
public sealed class DragPerformanceTests {
    private const string PerfFolder = "/tmp/opencode/factoryplanner/perf";
    private const int TickCount = 30;
    private const int ClusterSize = 12;
    private const int IntraClusterWires = 20;
    private const int CrossClusterWires = 4;
    private const double SlotPitchX = 450;
    private const double SlotPitchY = 225;
    private static readonly Point TickStep = new(12, 8); // roughly one grid lane per tick at the fitted zoom

    [AvaloniaFact]
    public void DragTicks() {
        if (Environment.GetEnvironmentVariable("FACTPLANNER_PERF") != "1") return;

        var report = new StringBuilder();
        using (var app = new AppHarness(1600, 1000)) {
            OpenTwoClusterPlan(app);
            var editor = app.Window.GetVisualDescendants().OfType<PlanEditor>().Single();
            var target = DragTarget(app);
            var wireCount = Plan(app).Connections.Count;

            // Fit both clusters into the viewport so the pointer targets land on screen.
            editor.FitToContent();
            AppHarness.Settle();

            report.AppendLine(CultureInfo.InvariantCulture,
                $"drag benchmark {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z  (ms per drag tick, lower is better)");
            report.AppendLine(CultureInfo.InvariantCulture,
                $"editor      {ClusterSize * 2} nodes, {wireCount} wires, two clusters, auto-orthogonal, bundling spread");

            var (center, endPoint) = PrimePointer(app, target);
            var ticks = new List<TickSample>();
            RoutingPerf.Reset(); // pointer priming must not count into the first tick
            for (var step = 1; step <= TickCount; step++) {
                RoutingPerf.Reset();
                var stopwatch = Stopwatch.StartNew();
                app.Window.MouseMove(center + TickStep * step);
                AppHarness.Settle();
                stopwatch.Stop();
                ticks.Add(new TickSample(
                    stopwatch.Elapsed.TotalMilliseconds,
                    RoutingPerf.Micros / 1000.0,
                    RoutingPerf.Rerouted,
                    RoutingPerf.Runs,
                    RoutingPerf.FullRuns,
                    RoutingPerf.Escalations));
            }
            WriteTickCountRow(report, ticks, wireCount);

            // Release is quiet: nothing is moved, so nothing is scheduled. The settle spike - the
            // pass the 250 ms settle timer's Tick makes (a locality pass: RedrawConnections over the
            // swept corridor, or a full pass when the window is empty) - is
            // measured directly: headless DispatcherTimer delivery is unreliable (the ProbeTimer
            // probe fired 0 of 3 pumps; one bench run caught FireTick inside Settle, another run
            // caught none), so a substituted-but-deterministic call beats an occasionally empty
            // row. The pending timer is stopped first so a natural FireTick cannot stack a second
            // settle pass into the measured window.
            RoutingPerf.Reset();
            var release = Stopwatch.StartNew();
            app.Window.MouseUp(endPoint, MouseButton.Left);
            AppHarness.Settle();
            release.Stop();
            WriteTailRow(report, "drag-release", release.Elapsed.TotalMilliseconds, wireCount);

            if (typeof(PlanEditor).GetField("_settleTimer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(editor)
                is DispatcherTimer { IsEnabled: true } pending) pending.Stop();
            Thread.Sleep(340);
            RoutingPerf.Reset();
            var idle = Stopwatch.StartNew();
            typeof(PlanEditor).GetMethod("SettleDragRouting", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(editor, null);
            AppHarness.Settle();
            idle.Stop();
            WriteSettleRow(report, "idle-settle", idle.Elapsed.TotalMilliseconds, wireCount);

            var positionChanged = target.Node.Position.X > SlotPitchX || target.Node.Position.Y > 0;
            Assert.True(positionChanged, $"the drag barely moved the node: {target.Node.Position}");
        }

        var path = Environment.GetEnvironmentVariable("FACTPLANNER_PERF_OUT")
                   ?? Path.Combine(PerfFolder, "drag-report.txt");
        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        var text = report.ToString();
        File.WriteAllText(path, text);
        Console.WriteLine(text);
    }

    private static Plan Plan(AppHarness app) => app.Application.ActiveWorkspace!.SelectedPlan!.Plan;

    // Builds both clusters as real plan data through the workspace catalog, then reopens the plan via
    // the factory screen so the production binding path (and its per-tick fanout) is in play.
    private static void OpenTwoClusterPlan(AppHarness app) {
        app.CreateFactory("Perf");
        app.CreatePlan("Main");

        var workspace = app.Application.ActiveWorkspace ?? throw new InvalidOperationException("No active workspace.");
        var session = workspace.SelectedPlan ?? throw new InvalidOperationException("No selected plan.");
        var recipes = workspace.Recipes;
        var smelt = recipes.Choices.Single(choice => choice.RecipeId == "smelt");
        var press = recipes.Choices.Single(choice => choice.RecipeId == "press");
        var (nodes, connections) = BuildClusters(recipes, smelt, press);

        foreach (var node in nodes) session.Plan.Nodes.Add(node);
        foreach (var connection in connections) session.Plan.Connections.Add(connection);

        workspace.MarkPlanDirty(session.Plan.Id);
        app.Press(Key.S, RawInputModifiers.Control);
        app.InvokeMenuItem("CloseFactoryMenuItem");
        app.Click(app.FindByText<AppButton>("Continue"));
        AppHarness.Settle();

        Assert.Equal(ClusterSize * 2, app.Window.GetVisualDescendants().OfType<NodeView>().Count());
        Assert.Equal(IntraClusterWires * 2 + CrossClusterWires, Plan(app).Connections.Count);
    }

    // The press node seeded at cluster A slot (450, 0): far from cluster B, wired to its neighbours.
    private static NodeView DragTarget(AppHarness app) =>
        app.Window.GetVisualDescendants().OfType<NodeView>().Single(view => view.Node is RecipeNode
            && view.Node.Position.X == SlotPitchX && view.Node.Position.Y == 0
            && ((RecipeNode)view.Node).RecipeId == "press");

    private static (Point Center, Point End) PrimePointer(AppHarness app, NodeView view) {
        var center = view.TranslatePoint(new Point(view.Bounds.Width / 2, view.Bounds.Height / 2), app.Window)!.Value;
        var endPoint = center + TickStep * TickCount;
        app.Window.MouseMove(center);
        app.Window.MouseDown(center, MouseButton.Left);
        AppHarness.Settle();
        return (center, endPoint);
    }

    // Smelt nodes produce ore, press nodes consume it, so every wire is smelt -> press. The pairing
    // walks a deterministic diagonal over the smelter x press grid so no (output, input) pair repeats:
    // duplicate wires stall the Ctrl+S save + reopen flow the bench depends on. Two clusters of
    // twelve nodes on a 450x225 pitch sit far apart; a few wires cross between the clusters.
    private static (List<RecipeNode> Nodes, List<NodeConnection> Connections) BuildClusters(
        RecipeCatalog recipes, RecipeChoice smelt, RecipeChoice press) {
        var nodes = new List<RecipeNode>();
        var connections = new List<NodeConnection>();
        for (var cluster = 0; cluster < 2; cluster++) {
            var originX = cluster == 0 ? 0 : 1900;
            var originY = cluster == 0 ? 0 : 1100;
            var members = new List<RecipeNode>();
            for (var slot = 0; slot < ClusterSize; slot++) {
                var node = recipes.CreateNode(slot % 2 == 0 ? smelt : press, default);
                node.Position = new Position(originX + slot % 3 * SlotPitchX, originY + slot / 3 * SlotPitchY);
                nodes.Add(node);
                members.Add(node);
            }
            var smelters = members.Where(node => node.RecipeId == "smelt").ToList();
            var presses = members.Where(node => node.RecipeId == "press").ToList();
            for (var wire = 0; wire < IntraClusterWires; wire++) {
                var output = smelters[wire % smelters.Count];
                var input = presses[(wire / smelters.Count + wire % smelters.Count) % presses.Count];
                connections.Add(new NodeConnection(output, output.OutputPorts[0], input, input.InputPorts[0]));
            }
        }
        var firstSmelters = nodes.Take(ClusterSize).Where(node => node.RecipeId == "smelt").ToList();
        var secondPresses = nodes.Skip(ClusterSize).Where(node => node.RecipeId == "press").ToList();
        for (var wire = 0; wire < CrossClusterWires; wire++) {
            var output = firstSmelters[wire % firstSmelters.Count];
            var input = secondPresses[wire % secondPresses.Count];
            connections.Add(new NodeConnection(output, output.OutputPorts[0], input, input.InputPorts[0]));
        }
        return (nodes, connections);
    }

    private static void WriteTickCountRow(StringBuilder report, List<TickSample> ticks, int wireCount) {
        var walls = ticks.Select(sample => sample.Wall).ToArray();
        var routes = ticks.Select(sample => sample.Route).ToArray();
        var overheads = ticks.Select(sample => sample.Wall - sample.Route).ToArray();
        var rerouted = ticks.Select(sample => (double)sample.Rerouted).ToArray();
        var withRuns = ticks.Count(sample => sample.Runs > 0);
        report.AppendLine(CultureInfo.InvariantCulture,
            $"drag-tick   {Percentile(walls, .5),8:F2} ms median, {Percentile(walls, .9),8:F2} p90, "
            + $"{walls.Min(),8:F2} min, {walls.Max(),8:F2} max, {walls.Average(),8:F2} mean");
        report.AppendLine(CultureInfo.InvariantCulture,
            $"        {withRuns} of {ticks.Count} ticks carried routing work; routing median {Percentile(routes, .5),8:F2} ms, "
            + $"non-routing overhead median {Percentile(overheads, .5),8:F2} ms");
        report.AppendLine(CultureInfo.InvariantCulture,
            $"        rerouted median {Percentile(rerouted, .5),5:F0} of {wireCount} wires; "
            + $"{ticks.Sum(sample => sample.Escalations)} full escalations across {ticks.Count} ticks; "
            + $"{ticks.Sum(sample => sample.FullRuns)} full passes");
    }

    private static void WriteTailRow(StringBuilder report, string row, double milliseconds, int wireCount) {
        report.AppendLine(CultureInfo.InvariantCulture,
            $"{row,-10}   {milliseconds,8:F2} ms"
            + $"   ({RoutingPerf.Runs} redraws, {RoutingPerf.FullRuns} full, rerouted {RoutingPerf.Rerouted} of {RoutingPerf.WireCount} wires [expect {wireCount}], escalations {RoutingPerf.Escalations})");
    }

    private static void WriteSettleRow(StringBuilder report, string row, double milliseconds, int wireCount) {
        report.AppendLine(CultureInfo.InvariantCulture,
            $"{row,-10}   {milliseconds,8:F2} ms"
            + $"   ({RoutingPerf.Runs} redraws, {RoutingPerf.FullRuns} full, rerouted {RoutingPerf.Rerouted} of {RoutingPerf.WireCount} wires [corridor pass, {wireCount} on a full pass], escalations {RoutingPerf.Escalations})"
            + $" routing {RoutingPerf.Micros / 1000.0:F2} ms, bundling {RoutingPerf.NudgeMicros / 1000.0:F2} ms");
    }

    private static double Percentile(double[] values, double fraction) {
        var sorted = values.OrderBy(value => value).ToArray();
        var index = Math.Clamp((int)Math.Ceiling(sorted.Length * fraction) - 1, 0, sorted.Length - 1);
        return sorted[index];
    }

    private sealed record TickSample(double Wall, double Route, int Rerouted, int Runs, int FullRuns, int Escalations);
}
