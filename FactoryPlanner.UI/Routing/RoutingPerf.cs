using System;
using System.Diagnostics;
using System.IO;

namespace FactoryPlanner.UI.Routing;

/// <summary>
/// Routing counters for the perf benchmarks. PlanEditor records every automatic routing redraw here;
/// the FACTPLANNER_PERF tests reset the counters to bracket one drag tick (or one bench run) and read
/// the totals afterwards. There is no consumer in the shipped app.
/// </summary>
internal static class RoutingPerf {
    /// <summary>Total routing plus bundling time in microseconds since the last reset.</summary>
    public static long Micros { get; private set; }

    /// <summary>Bundling sweep time in microseconds since the last reset (part of <see cref="Micros"/>).</summary>
    public static long NudgeMicros { get; private set; }

    /// <summary>Whole scheduled route job, first statement to last (a superset of <see cref="Micros"/>),
    /// in microseconds since the last reset. Everything the Background-priority dispatcher lambda
    /// runs, so the difference between the benchmark's Background-tier drain and this value is other
    /// queued work (layout, timers, flushes), not the router.</summary>
    public static long JobMicros { get; private set; }

    /// <summary>Cumulative per-wire <c>UpdateConnection</c> time in microseconds (mostly inside
    /// <see cref="Micros"/>).</summary>
    public static long UpdateMicros { get; private set; }

    /// <summary>Time in <c>OrthogonalRouter.Route</c> itself, in microseconds since the last reset
    /// (a subset of <see cref="UpdateMicros"/>).</summary>
    public static long RouterMicros { get; private set; }

    /// <summary>Time in per-wire stroke/pen preparation (<c>UpdateStroke</c>), in microseconds.</summary>
    public static long StrokeMicros { get; private set; }

    /// <summary>Time in the per-wire accent assignment (brush/pen brush rebuilds), in microseconds.</summary>
    public static long AccentMicros { get; private set; }

    /// <summary>Route legs the per-leg caches skipped outright, since the last reset: identical leg
    /// inputs and windowed routing inputs, so the router was not called for them.</summary>
    public static int CacheSkips { get; private set; }

    /// <summary>Route legs whose caches could not serve them, so <c>OrthogonalRouter.Route</c> ran,
    /// since the last reset.</summary>
    public static int CacheRouted { get; private set; }

    /// <summary>Time spent comparing per-leg route caches, in microseconds since the last reset.
    /// Not part of any other counter.</summary>
    public static long CacheMicros { get; private set; }

    /// <summary>Inside <see cref="RouterMicros"/>: the coordinate grid plus edge tables of each route
    /// attempt, in microseconds since the last reset. Recorded inside <c>OrthogonalRouter</c>, so
    /// the router bench's routes are included too.</summary>
    public static long RouterSetupMicros { get; private set; }

    /// <summary>Inside <see cref="RouterMicros"/>: the priority-queue search of each route attempt,
    /// result path building excluded, in microseconds since the last reset.</summary>
    public static long RouterSearchMicros { get; private set; }

    /// <summary>Wire count of the last recorded automatic redraw.</summary>
    public static int WireCount { get; private set; }

    /// <summary>Wires the last recorded automatic redraw rerouted (every wire on a full pass).</summary>
    public static int Rerouted { get; private set; }

    /// <summary>Automatic redraws recorded since the last reset.</summary>
    public static int Runs { get; private set; }

    /// <summary>Recorded redraws that rerouted every wire since the last reset.</summary>
    public static int FullRuns { get; private set; }

    /// <summary>
    /// Times a moving node's port updates escalated the next pass to a full reroute, since the last
    /// reset. Non-zero during a drag means wasted work: the partial pass was followed by a full one.
    /// </summary>
    public static int Escalations { get; private set; }

    public static void Record(int wires, int rerouted, bool full, long micros, long nudgeMicros = 0) {
        WireCount = wires;
        Rerouted = rerouted;
        if (full) FullRuns++;
        Runs++;
        Micros += micros;
        NudgeMicros += nudgeMicros;
        Trace($"record full={full} wires={wires}");
    }

    /// <summary>Adds the full duration of one executed route job (see <see cref="JobMicros"/>).</summary>
    public static void RecordJob(long micros) {
        JobMicros += micros;
        Trace($"record job {micros}us");
    }

    /// <summary>Adds one <c>UpdateConnection</c> duration (see <see cref="UpdateMicros"/>).</summary>
    public static void RecordUpdate(long micros) {
        UpdateMicros += micros;
        if (micros > 10_000) Trace($"record update {micros}us");
    }

    /// <summary>Adds one <c>OrthogonalRouter.Route</c> duration (see <see cref="RouterMicros"/>).</summary>
    public static void RecordRouter(long micros) {
        RouterMicros += micros;
        if (micros > 10_000) Trace($"record router {micros}us");
    }

    /// <summary>Adds one <c>UpdateStroke</c> duration (see <see cref="StrokeMicros"/>).</summary>
    public static void RecordStroke(long micros) {
        StrokeMicros += micros;
        if (micros > 10_000) Trace($"record stroke {micros}us");
    }

    /// <summary>Adds one accent assignment duration (see <see cref="AccentMicros"/>).</summary>
    public static void RecordAccent(long micros) {
        AccentMicros += micros;
        if (micros > 10_000) Trace($"record accent {micros}us");
    }

    public static void CountEscalation() {
        Escalations++;
        Trace($"escalation {Escalations}");
    }

    /// <summary>Adds one per-leg cache use: its comparison duration, plus whether it skipped the
    /// router (see <see cref="CacheSkips"/>) or the router ran (see <see cref="CacheRouted"/>).</summary>
    public static void RecordCache(long micros, bool skipped) {
        CacheMicros += micros;
        if (skipped) CacheSkips++;
        else CacheRouted++;
    }

    /// <summary>Adds one route attempt's internal phases (see <see cref="RouterSetupMicros"/> and
    /// <see cref="RouterSearchMicros"/>).</summary>
    public static void RecordRouterPhases(long setupMicros, long searchMicros) {
        RouterSetupMicros += setupMicros;
        RouterSearchMicros += searchMicros;
    }

    /// <summary>Debug affordance for the perf benches: with FACTPLANNER_PERF_TRACE set to a file path,
    /// each counter update appends its caller stack to that file. Not used in the shipped app.</summary>
    private static void Trace(string message) {
        if (Environment.GetEnvironmentVariable("FACTPLANNER_PERF_TRACE") is not { } tracePath) return;
        File.AppendAllText(tracePath, $"{message}\n{Environment.StackTrace}\n");
    }

    public static void Reset() {
        Micros = 0;
        NudgeMicros = 0;
        JobMicros = 0;
        UpdateMicros = 0;
        RouterMicros = 0;
        StrokeMicros = 0;
        AccentMicros = 0;
        CacheSkips = 0;
        CacheRouted = 0;
        CacheMicros = 0;
        RouterSetupMicros = 0;
        RouterSearchMicros = 0;
        WireCount = 0;
        Rerouted = 0;
        Runs = 0;
        FullRuns = 0;
        Escalations = 0;
    }
}
