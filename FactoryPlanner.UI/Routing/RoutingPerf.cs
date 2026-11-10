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

    public static void CountEscalation() {
        Escalations++;
        Trace($"escalation {Escalations}");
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
        WireCount = 0;
        Rerouted = 0;
        Runs = 0;
        FullRuns = 0;
        Escalations = 0;
    }
}
