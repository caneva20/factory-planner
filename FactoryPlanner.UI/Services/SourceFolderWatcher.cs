using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Services;

/// <summary>Rescans after a source's <c>index.json</c> is written or a source folder is removed, once writes settle.</summary>
public sealed class SourceFolderWatcher : IDisposable {
    private const string IndexFile = "index.json";

    private readonly Func<IReadOnlyList<string>> _folders;
    private readonly Func<Task> _rescan;
    private readonly TimeSpan _debounce;
    private readonly Lock _gate = new();
    private readonly Timer _timer;
    private Dictionary<string, FileSystemWatcher> _watchers = new(StringComparer.Ordinal);
    private bool _disposed;

    public SourceFolderWatcher(Func<IReadOnlyList<string>> folders, Func<Task> rescan, TimeSpan debounce) {
        _folders = folders;
        _rescan = rescan;
        _debounce = debounce;
        _timer = new Timer(_ => _ = _rescan(), null, Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>Starts watching folders that exist and drops watchers for folders no longer listed. Safe to call repeatedly.</summary>
    public void Sync() {
        lock (_gate) {
            if (_disposed) return;
            var wanted = _folders().Where(Directory.Exists).Select(Path.GetFullPath).ToHashSet(StringComparer.Ordinal);
            var kept = new Dictionary<string, FileSystemWatcher>(StringComparer.Ordinal);
            foreach (var (folder, watcher) in _watchers) {
                if (wanted.Contains(folder)) kept[folder] = watcher;
                else watcher.Dispose();
            }
            foreach (var folder in wanted.Where(folder => !kept.ContainsKey(folder))) {
                if (Watch(folder) is { } watcher) kept[folder] = watcher;
            }
            _watchers = kept;
        }
    }

    public void Dispose() {
        lock (_gate) {
            if (_disposed) return;
            _disposed = true;
            foreach (var watcher in _watchers.Values) watcher.Dispose();
            _watchers.Clear();
        }
        _timer.Dispose();
    }

    private FileSystemWatcher? Watch(string folder) {
        try {
            var watcher = new FileSystemWatcher(folder) {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite
            };
            watcher.Created += (_, e) => OnChange(folder, e.FullPath, removed: false);
            watcher.Changed += (_, e) => OnChange(folder, e.FullPath, removed: false);
            watcher.Deleted += (_, e) => OnChange(folder, e.FullPath, removed: true);
            watcher.Renamed += (_, e) => {
                OnChange(folder, e.OldFullPath, removed: true);
                OnChange(folder, e.FullPath, removed: false);
            };
            watcher.EnableRaisingEvents = true;
            return watcher;
        } catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException) {
            return null;
        }
    }

    // A source is <folder>/<name>/index.json, so only that file and the removal of a source folder or file matter.
    private void OnChange(string root, string path, bool removed) {
        var parts = Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar);
        var isIndex = parts.Length == 2 && parts[1] == IndexFile;
        var isSourceFolderRemoval = removed && parts.Length == 1;
        if (!isIndex && !isSourceFolderRemoval) return;
        lock (_gate) {
            if (!_disposed) _timer.Change(_debounce, Timeout.InfiniteTimeSpan);
        }
    }
}
