using FactoryPlanner.UI.Services;

namespace FactoryPlanner.UI.Tests;

public sealed class SourceFolderWatcherTests : IDisposable {
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(100);
    private readonly string _root = Path.Combine("/tmp/opencode", $"source-watcher-{Guid.NewGuid():N}");
    private int _rescans;

    private SourceFolderWatcher CreateWatcher() {
        Directory.CreateDirectory(_root);
        var watcher = new SourceFolderWatcher(() => [_root], () => {
            Interlocked.Increment(ref _rescans);
            return Task.CompletedTask;
        }, Debounce);
        watcher.Sync();
        return watcher;
    }

    private async Task<bool> RescansWithin(int expected) {
        for (var wait = 0; wait < 50; wait++) {
            if (Volatile.Read(ref _rescans) >= expected) return true;
            await Task.Delay(40, TestContext.Current.CancellationToken);
        }
        return false;
    }

    [Fact]
    public async Task WritingASourceIndexRescansOnce() {
        using var watcher = CreateWatcher();
        var source = Directory.CreateDirectory(Path.Combine(_root, "export"));
        await File.WriteAllTextAsync(Path.Combine(source.FullName, "icons.png"), "x", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(source.FullName, "index.json"), "{}", TestContext.Current.CancellationToken);
        await File.AppendAllTextAsync(Path.Combine(source.FullName, "index.json"), " ", TestContext.Current.CancellationToken);

        Assert.True(await RescansWithin(1));
        await Task.Delay(Debounce * 3, TestContext.Current.CancellationToken);
        Assert.Equal(1, _rescans);
    }

    [Fact]
    public async Task RemovingASourceFolderRescans() {
        var source = Directory.CreateDirectory(Path.Combine(_root, "export"));
        await File.WriteAllTextAsync(Path.Combine(source.FullName, "index.json"), "{}", TestContext.Current.CancellationToken);
        using var watcher = CreateWatcher();

        Directory.Delete(source.FullName, recursive: true);

        Assert.True(await RescansWithin(1));
    }

    [Fact]
    public async Task OtherFilesDoNotRescan() {
        using var watcher = CreateWatcher();
        var source = Directory.CreateDirectory(Path.Combine(_root, "export", "nested"));
        await File.WriteAllTextAsync(Path.Combine(source.FullName, "index.json"), "{}", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(_root, "export", "icons.png"), "x", TestContext.Current.CancellationToken);

        await Task.Delay(Debounce * 4, TestContext.Current.CancellationToken);
        Assert.Equal(0, _rescans);
    }

    [Fact]
    public async Task AFolderThatAppearsLaterIsWatchedAfterSync() {
        var later = Path.Combine(_root, "later");
        using var watcher = new SourceFolderWatcher(() => [later], () => {
            Interlocked.Increment(ref _rescans);
            return Task.CompletedTask;
        }, Debounce);
        watcher.Sync();
        Directory.CreateDirectory(Path.Combine(later, "export"));
        watcher.Sync();

        await File.WriteAllTextAsync(Path.Combine(later, "export", "index.json"), "{}", TestContext.Current.CancellationToken);

        Assert.True(await RescansWithin(1));
    }

    public void Dispose() {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
