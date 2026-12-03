using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using Velopack;
using Velopack.Sources;

namespace FactoryPlanner.UI.Services;

/// <summary>Downloads an update and replaces the running app with it.</summary>
public interface IAppUpdateInstaller {
    /// <summary>Reports download progress from 0 to 100.</summary>
    Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken cancellationToken);

    void ApplyAndRestart();

    /// <summary>Installs the downloaded update after the app closes, without restarting it.</summary>
    void ApplyOnExit();
}

public sealed class VelopackAppUpdateInstaller(SemanticVersion current) : IAppUpdateInstaller {
    private readonly Lazy<UpdateManager> _manager = new(() => new UpdateManager(
        new GithubSource(GitHubReleaseFeed.RepositoryUrl, null, current.IsPrerelease)));
    private UpdateInfo? _downloaded;

    public async Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken cancellationToken) {
        var info = await _manager.Value.CheckForUpdatesAsync()
                   ?? throw new InvalidOperationException($"Release {update.Version} has no package for this install.");
        await _manager.Value.DownloadUpdatesAsync(
            info, percent => Dispatcher.UIThread.Post(() => progress(percent)), cancellationToken);
        _downloaded = info;
    }

    public void ApplyAndRestart() => _manager.Value.ApplyUpdatesAndRestart(Downloaded().TargetFullRelease);

    public void ApplyOnExit() => _manager.Value.WaitExitThenApplyUpdates(Downloaded().TargetFullRelease, true, false);

    private UpdateInfo Downloaded() => _downloaded ?? throw new InvalidOperationException("No update has been downloaded.");
}
