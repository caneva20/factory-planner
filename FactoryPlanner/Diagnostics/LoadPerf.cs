using System.Diagnostics;

namespace FactoryPlanner.Diagnostics;

/// <summary>
/// Phase timings for opening a factory. With FACTPLANNER_LOAD_TRACE set to a file path, each phase
/// appends one line (elapsed milliseconds, phase, optional detail) to that file. Without it, phases
/// cost one environment lookup and record nothing.
/// </summary>
public static class LoadPerf {
    private static readonly string? TracePath = Environment.GetEnvironmentVariable("FACTPLANNER_LOAD_TRACE");
    private static readonly object Gate = new();

    public static Phase Begin(string name, string? detail = null) => new(name, detail);

    public static void Note(string message) => Append(message);

    private static void Append(string line) {
        if (TracePath is null) return;

        lock (Gate) {
            File.AppendAllText(TracePath, $"{DateTime.Now:HH:mm:ss.fff} {line}\n");
        }
    }

    public readonly struct Phase : IDisposable {
        private readonly string _name;
        private readonly string? _detail;
        private readonly long _start;

        internal Phase(string name, string? detail) {
            _name = name;
            _detail = detail;
            _start = TracePath is null ? 0 : Stopwatch.GetTimestamp();
        }

        public void Dispose() {
            if (TracePath is null) return;

            var elapsed = Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
            Append($"{elapsed,9:F1} ms  {_name}{(_detail is null ? "" : $"  [{_detail}]")}");
        }
    }
}
