using Avalonia;
using Avalonia.Controls;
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
    // Debug/profile mode stretches the same tick loop so an external profiler has a wide window to
    // sample (150 ticks is ~14 s); FACTPLANNER_PERF_TICKS overrides it for profiling runs that must
    // outlast a trace collection so the collector can write its rundown before the process exits.
    private static int TickCount {
        get {
            if (int.TryParse(Environment.GetEnvironmentVariable("FACTPLANNER_PERF_TICKS"), out var override_)) {
                return override_;
            }
            return FactDebug ? 150 : 30;
        }
    }
    private const int ClusterSize = 12;
    private const int IntraClusterWires = 20;
    private const int CrossClusterWires = 4;
    private const double SlotPitchX = 450;
    private const double SlotPitchY = 225;
    private static readonly Point TickStep = new(12, 8); // roughly one grid lane per tick at the fitted zoom

    // Frame-attribution variants: "auto" is the default editor setup; "nobundle" drops the bundling
    // sweep; "curved" swaps router-and-dash geometry for bezier legs, leaving pointer pipeline, node
    // moves and wire renders; "nocoms" builds a wireless plan, so the tick frame is nodes and
    // chrome only. Pick one per run with FACTPLANNER_PERF_VARIANT.
    private static string Variant => Environment.GetEnvironmentVariable("FACTPLANNER_PERF_VARIANT") ?? "auto";

    private static bool FactDebug => Environment.GetEnvironmentVariable("FACTPLANNER_PERF_DEBUG") == "1";

    private static void ApplyVariant(PlanEditor editor) {
        switch (Variant) {
            case "auto":
            case "nocoms":
                break;
            case "nobundle":
                editor.SetConnectionBundling(ConnectionBundling.None);
                break;
            case "curved":
                editor.SetConnectionStyle(ConnectionStyle.Curved);
                break;
            default:
                throw new ArgumentException($"Unknown FACTPLANNER_PERF_VARIANT '{Variant}'.");
        }
    }

    // Dispatches a pointer move straight through the headless window impl instead of the test
    // extension's run-jobs-and-render pumps, so input, the job drain and the forced render tick
    // are measured separately in the tick loop.
    private static void DispatchPointerMove(TopLevel window, Point point) {
        var impl = window.PlatformImpl ?? throw new InvalidOperationException("window has no platform impl.");
        var method = impl.GetType()
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Single(candidate => candidate.Name == "MouseMove" || candidate.Name.EndsWith(".MouseMove"));
        method.Invoke(impl, new object?[] { point, RawInputModifiers.None });
    }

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
            ApplyVariant(editor);
            editor.FitToContent();
            RoutingPerf.Reset();
            var firstFrame = Stopwatch.StartNew();
            AppHarness.Settle();
            firstFrame.Stop();
            report.AppendLine(CultureInfo.InvariantCulture,
                $"drag benchmark {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z  (ms per drag tick, lower is better)");
            report.AppendLine(CultureInfo.InvariantCulture,
                $"editor      {ClusterSize * 2} nodes, {wireCount} wires, two clusters, variant {Variant}");
            report.AppendLine(CultureInfo.InvariantCulture,
                $"frame-fit      {firstFrame.Elapsed.TotalMilliseconds,8:F2} ms"
                + $"   (first full frame after build: layout plus a render of every node and wire)");

            // Idle control: the floor of a quiet frame - nothing moved, nothing scheduled. Tick rows
            // below should be read as drag cost above this baseline.
            var idleAlloc = GC.GetTotalAllocatedBytes(precise: true);
            var idleSwipe = Stopwatch.StartNew();
            for (var pass = 0; pass < 15; pass++) {
                AppHarness.Settle();
            }
            idleSwipe.Stop();
            report.AppendLine(CultureInfo.InvariantCulture,
                $"frame-idle    {idleSwipe.Elapsed.TotalMilliseconds / 15,8:F2} ms per settle"
                + $"   (15 idle settlings, alloc {(GC.GetTotalAllocatedBytes(precise: true) - idleAlloc) / 1048576.0,7:F1} MB total)");

            // One force-ticked full-scene redraw: dirty the editor scene only, drain, and render once.
            // Prices the raster of a single frame with none of the input or routing in the way.
            var redrawOnce = Stopwatch.StartNew();
            editor.InvalidateVisual();
            AppHarness.Settle();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            redrawOnce.Stop();
            var redrawAfter = Stopwatch.StartNew();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            redrawAfter.Stop();
            report.AppendLine(CultureInfo.InvariantCulture,
                $"frame-redraw  {redrawOnce.Elapsed.TotalMilliseconds,8:F2} ms and {redrawAfter.Elapsed.TotalMilliseconds,7:F2} ms clean   (a single forced full-scene render, input and routing excluded)");

            var (center, endPoint) = PrimePointer(app, target);
            var ticks = new List<TickSample>();
            var tickDetail = new StringBuilder();
            RoutingPerf.Reset(); // pointer priming must not count into the first tick
            var prevGc = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
            for (var step = 1; step <= TickCount; step++) {
                var pause = GC.GetTotalPauseDuration();
                var allocBytes = GC.GetTotalAllocatedBytes(precise: false);
                RoutingPerf.Reset();
                var stopwatch = Stopwatch.StartNew();
                var input = Stopwatch.StartNew();
                DispatchPointerMove(app.Window, center + TickStep * step);
                input.Stop();
                // Tiered drain: RunJobs drains every job with priority >= the given one, so each
                // successive call peels off the next band of the queue. Send covers the input
                // pipeline handlers, Render the layout and BeforeRender/Normal bands, Loaded the
                // headless render-timer tick (at Loaded+1, the software raster) plus bindings, and
                // the final settle takes everything left (Background route jobs land here).
                var sendBand = Stopwatch.StartNew();
                Dispatcher.UIThread.RunJobs(DispatcherPriority.Send);
                sendBand.Stop();
                var renderBand = Stopwatch.StartNew();
                Dispatcher.UIThread.RunJobs(DispatcherPriority.Render);
                renderBand.Stop();
                var loadedBand = Stopwatch.StartNew();
                Dispatcher.UIThread.RunJobs(DispatcherPriority.Loaded);
                loadedBand.Stop();
                var rest = Stopwatch.StartNew();
                AppHarness.Settle();
                rest.Stop();
                var render = Stopwatch.StartNew();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                render.Stop();
                stopwatch.Stop();
                var nowGc = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
                ticks.Add(new TickSample(
                    stopwatch.Elapsed.TotalMilliseconds,
                    RoutingPerf.Micros / 1000.0,
                    RoutingPerf.JobMicros / 1000.0,
                    RoutingPerf.UpdateMicros / 1000.0,
                    RoutingPerf.RouterMicros / 1000.0,
                    RoutingPerf.StrokeMicros / 1000.0,
                    RoutingPerf.AccentMicros / 1000.0,
                    RoutingPerf.Rerouted,
                    RoutingPerf.Runs,
                    RoutingPerf.FullRuns,
                    RoutingPerf.Escalations,
                    RoutingPerf.CacheSkips,
                    RoutingPerf.CacheRouted,
                    RoutingPerf.RouterSetupMicros / 1000.0,
                    RoutingPerf.RouterSearchMicros / 1000.0,
                    nowGc.Item1 - prevGc.Item1,
                    nowGc.Item2 - prevGc.Item2,
                    nowGc.Item3 - prevGc.Item3,
                    input.Elapsed.TotalMilliseconds,
                    sendBand.Elapsed.TotalMilliseconds,
                    renderBand.Elapsed.TotalMilliseconds,
                    loadedBand.Elapsed.TotalMilliseconds,
                    rest.Elapsed.TotalMilliseconds,
                    render.Elapsed.TotalMilliseconds,
                    (GC.GetTotalAllocatedBytes(precise: false) - allocBytes) / 1048576.0,
                    (GC.GetTotalPauseDuration() - pause).TotalMilliseconds));
                prevGc = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
                if (FactDebug) {
                    tickDetail.AppendLine(CultureInfo.InvariantCulture,
                        $"tick {step,2}: wall {stopwatch.Elapsed.TotalMilliseconds,8:F2}  input {input.Elapsed.TotalMilliseconds,8:F2}  "
                        + $"send {sendBand.Elapsed.TotalMilliseconds,8:F2}  rgb {renderBand.Elapsed.TotalMilliseconds,8:F2}  "
                        + $"lbd {loadedBand.Elapsed.TotalMilliseconds,8:F2}  rest {rest.Elapsed.TotalMilliseconds,8:F2}  "
                        + $"render {render.Elapsed.TotalMilliseconds,8:F2}  job {RoutingPerf.JobMicros / 1000.0,8:F2}  "
                        + $"rtr {RoutingPerf.RouterMicros / 1000.0,8:F2}  update {RoutingPerf.UpdateMicros / 1000.0,8:F2}  "
                        + $"setup {RoutingPerf.RouterSetupMicros / 1000.0,7:F2}  search {RoutingPerf.RouterSearchMicros / 1000.0,7:F2}  "
                        + $"compare {RoutingPerf.CacheMicros / 1000.0,6:F2}  cache skip {RoutingPerf.CacheSkips} routed {RoutingPerf.CacheRouted}");
                }
            }
            if (FactDebug) report.Append(tickDetail.ToString());
            WriteTickCountRow(report, ticks, wireCount);

            var afterTicks = Stopwatch.StartNew();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            afterTicks.Stop();
            report.AppendLine(CultureInfo.InvariantCulture,
                $"frame-after   {afterTicks.Elapsed.TotalMilliseconds,8:F2} ms   (forced tick after the last tick; large means the tick left a dirty frame unbuilt)");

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
        var (nodes, connections) = BuildClusters(recipes, smelt, press,
            wireless: Variant == "nocoms");

        foreach (var node in nodes) session.Plan.Nodes.Add(node);
        foreach (var connection in connections) session.Plan.Connections.Add(connection);

        workspace.MarkPlanDirty(session.Plan.Id);
        app.Press(Key.S, RawInputModifiers.Control);
        app.InvokeMenuItem("CloseFactoryMenuItem");
        app.Click(app.FindByText<AppButton>("Continue"));
        AppHarness.Settle();

        Assert.Equal(ClusterSize * 2, app.Window.GetVisualDescendants().OfType<NodeView>().Count());
        if (Variant != "nocoms") {
            Assert.Equal(IntraClusterWires * 2 + CrossClusterWires, Plan(app).Connections.Count);
        }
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
        RecipeCatalog recipes, RecipeChoice smelt, RecipeChoice press, bool wireless) {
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
            for (var wire = 0; !wireless && wire < IntraClusterWires; wire++) {
                var output = smelters[wire % smelters.Count];
                var input = presses[(wire / smelters.Count + wire % smelters.Count) % presses.Count];
                connections.Add(new NodeConnection(output, output.OutputPorts[0], input, input.InputPorts[0]));
            }
        }
        if (wireless) return (nodes, connections);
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
        var runs = ticks.Select(sample => (double)sample.Runs).ToArray();
        var inputs = ticks.Select(sample => sample.Input).ToArray();
        var sendBands = ticks.Select(sample => sample.SendBand).ToArray();
        var renderBands = ticks.Select(sample => sample.RenderBand).ToArray();
        var loadedBands = ticks.Select(sample => sample.LoadedBand).ToArray();
        var rests = ticks.Select(sample => sample.Rest).ToArray();
        var routers = ticks.Select(sample => sample.Router).ToArray();
        var strokes = ticks.Select(sample => sample.Stroke).ToArray();
        var accents = ticks.Select(sample => sample.Accent).ToArray();
        var jobs = ticks.Select(sample => sample.Job).ToArray();
        var updates = ticks.Select(sample => sample.Update).ToArray();
        var setups = ticks.Select(sample => sample.Setup).ToArray();
        var searches = ticks.Select(sample => sample.Search).ToArray();
        var pauses = ticks.Select(sample => sample.PauseMs).ToArray();
        var allocs = ticks.Select(sample => sample.AllocMb).ToArray();
        var renders = ticks.Select(sample => sample.Render).ToArray();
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
        report.AppendLine(CultureInfo.InvariantCulture,
            $"        runs median {Percentile(runs, .5),5:F1} per tick; gc collections "
            + $"gen0 {ticks.Sum(sample => sample.Gc0)}, gen1 {ticks.Sum(sample => sample.Gc1)}, "
            + $"gen2 {ticks.Sum(sample => sample.Gc2)} across {ticks.Count} ticks");
        report.AppendLine(CultureInfo.InvariantCulture,
            $"        drain tiers median ms: send {Percentile(sendBands, .5),7:F2}, render-band {Percentile(renderBands, .5),7:F2}, "
            + $"loaded+tick {Percentile(loadedBands, .5),7:F2}, rest {Percentile(rests, .5),7:F2}, forced render {Percentile(renders, .5),7:F2}");
        report.AppendLine(CultureInfo.InvariantCulture,
            $"        within the job: all route jobs {Percentile(jobs, .5),7:F2} ms, route core {Percentile(routes, .5),7:F2} ms, "
            + $"per-wire updates {Percentile(updates, .5),7:F2} ms");
        report.AppendLine(CultureInfo.InvariantCulture,
            $"        per-wire slices median ms: router {Percentile(routers, .5),7:F2}, stroke {Percentile(strokes, .5),7:F2}, "
            + $"accent {Percentile(accents, .5),7:F2}");
        report.AppendLine(CultureInfo.InvariantCulture,
            $"        router phases median ms: setup {Percentile(setups, .5),7:F2}, search {Percentile(searches, .5),7:F2}; "
            + $"cache across the run: {ticks.Sum(sample => sample.CacheSkips)} skips vs "
            + $"{ticks.Sum(sample => sample.CacheRouted)} router calls");
        report.AppendLine(CultureInfo.InvariantCulture,
            $"        input {Percentile(inputs, .5),8:F2} ms, gc pauses {Percentile(pauses, .5),8:F2} ms, alloc {Percentile(allocs, .5),9:F1} MB per tick");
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

    private sealed record TickSample(double Wall, double Route, double Job, double Update, double Router,
        double Stroke, double Accent, int Rerouted, int Runs, int FullRuns, int Escalations,
        int CacheSkips, int CacheRouted, double Setup, double Search, int Gc0, int Gc1, int Gc2,
        double Input, double SendBand, double RenderBand, double LoadedBand, double Rest, double Render,
        double AllocMb, double PauseMs);
}
