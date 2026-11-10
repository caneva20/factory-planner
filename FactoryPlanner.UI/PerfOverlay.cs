using Avalonia.Controls;
using Avalonia.Rendering;
using FactoryPlanner.UI.Routing;
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace FactoryPlanner.UI;

/// <summary>
/// Opt-in desktop perf readout, enabled with FACTPLANNER_PERF_OVERLAY=1: Avalonia's frame overlays on the main
/// window, plus a console line per node drag with its frame pacing and the UI-thread routing work it caused.
/// </summary>
internal static class PerfOverlay {
    private static readonly bool IsEnabled = Environment.GetEnvironmentVariable("FACTPLANNER_PERF_OVERLAY") == "1";

    private static TopLevel? _topLevel;
    private static bool _isDragging;
    private static long _dragStarted;
    private static int _dragMoves;
    private static int _dragGen2Start;
    private static Func<bool> _wiresPending = () => false;
    private static TimeSpan? _lastFrame;
    private static readonly List<double> FrameIntervals = [];
    private static bool _isFrameStarted;
    private static int _laidOutFrames;
    private static int _staleFrames;

    public static void Attach(TopLevel topLevel) {
        if (!IsEnabled) return;
        _topLevel = topLevel;
        topLevel.RendererDiagnostics.DebugOverlays =
            RendererDebugOverlays.Fps | RendererDebugOverlays.RenderTimeGraph | RendererDebugOverlays.LayoutTimeGraph;
        topLevel.LayoutUpdated += (_, _) => OnLayoutUpdated();
    }

    /// <param name="wiresPending">Whether a node moved since its wires were last routed.</param>
    public static void DragStarted(Func<bool> wiresPending) {
        if (!IsEnabled) return;
        RoutingPerf.Reset();
        _isDragging = true;
        _dragStarted = Stopwatch.GetTimestamp();
        _dragMoves = 0;
        _dragGen2Start = GC.CollectionCount(2);
        _wiresPending = wiresPending;
        _lastFrame = null;
        FrameIntervals.Clear();
        _isFrameStarted = false;
        _laidOutFrames = 0;
        _staleFrames = 0;
        _topLevel?.RequestAnimationFrame(OnFrame);
    }

    public static void DragMoved() {
        if (IsEnabled) _dragMoves++;
    }

    // Animation frames run at the start of each frame the renderer accepts, so their timestamps give the
    // frame pacing; the layout pass of that frame then shows whether it went out with wires still unrouted.
    private static void OnFrame(TimeSpan now) {
        if (!_isDragging) return;
        if (_lastFrame is { } last) FrameIntervals.Add((now - last).TotalMilliseconds);
        _lastFrame = now;
        _isFrameStarted = true;
        _topLevel?.RequestAnimationFrame(OnFrame);
    }

    private static void OnLayoutUpdated() {
        if (!_isDragging || !_isFrameStarted) return;
        _isFrameStarted = false;
        _laidOutFrames++;
        if (_wiresPending()) _staleFrames++;
    }

    /// <summary>Routing queued by the final move but run after release is not included.</summary>
    public static void DragCompleted() {
        if (!IsEnabled) return;
        _isDragging = false;
        var seconds = Stopwatch.GetElapsedTime(_dragStarted).TotalSeconds;
        var jobs = RoutingPerf.Runs;
        var jobMs = RoutingPerf.JobMicros / 1000d;
        Console.Error.WriteLine(
            $"drag {seconds:0.00} s, {_dragMoves} moves ({_dragMoves / Math.Max(seconds, .001):0} /s); " +
            $"{FramePacing()}; wires behind in {_staleFrames}/{_laidOutFrames} laid-out frames; " +
            $"routing {jobs} jobs {jobMs:0} ms ({jobMs / Math.Max(jobs, 1):0.0} ms/job, " +
            $"router {RoutingPerf.RouterMicros / 1000d:0} ms, bundling {RoutingPerf.NudgeMicros / 1000d:0} ms, " +
            $"{RoutingPerf.Rerouted}/{RoutingPerf.WireCount} wires last job); " +
            $"gen2 GCs {GC.CollectionCount(2) - _dragGen2Start}");
    }

    // A frame counts as long when it took over 1.5 typical frames, i.e. at least one refresh was missed.
    private static string FramePacing() {
        if (FrameIntervals.Count == 0) return "no frames";
        var sorted = FrameIntervals.ToArray();
        Array.Sort(sorted);
        var median = sorted[sorted.Length / 2];
        var p90 = sorted[(int)(sorted.Length * .9)];
        var longFrames = Array.FindAll(sorted, interval => interval > median * 1.5).Length;
        return $"{sorted.Length + 1} frames, interval median {median:0.0} ms p90 {p90:0.0} max {sorted[^1]:0.0}, " +
               $"{longFrames} long";
    }
}
