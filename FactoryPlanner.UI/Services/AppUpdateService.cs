using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Velopack;

namespace FactoryPlanner.UI.Services;

/// <summary>How a newer version reaches this install.</summary>
public enum UpdateInstallKind {
    /// <summary>Installed by Setup.exe, Portable.zip or the AppImage; Velopack replaces the app.</summary>
    Velopack,
    /// <summary>The .tar.gz and dev builds; the user downloads the release.</summary>
    Manual
}

public sealed record ReleaseInfo(string Tag, string Url, bool IsPrerelease);

public sealed record AvailableUpdate(SemanticVersion Version, string ReleaseUrl, UpdateInstallKind InstallKind);

public interface IReleaseFeed {
    Task<IReadOnlyList<ReleaseInfo>> ListAsync(CancellationToken cancellationToken);
}

/// <summary>Finds the newest release the running app should offer.</summary>
public sealed class AppUpdateService(IReleaseFeed feed, SemanticVersion current, UpdateInstallKind installKind) {
    /// <summary>Returns the newest newer release, or null when the app is current. Feed errors propagate.</summary>
    public async Task<AvailableUpdate?> CheckAsync(CancellationToken cancellationToken) =>
        Select(await feed.ListAsync(cancellationToken), current, installKind);

    /// <summary>A stable build sees stable releases only. A prerelease build also sees prereleases.</summary>
    public static AvailableUpdate? Select(
        IEnumerable<ReleaseInfo> releases,
        SemanticVersion current,
        UpdateInstallKind installKind
    ) {
        var includePrereleases = current.IsPrerelease;
        return releases
            .Select(release => (Release: release, Version: ParseTag(release.Tag)))
            .Where(candidate => candidate.Version is not null
                && candidate.Version > current
                && (includePrereleases || !(candidate.Release.IsPrerelease || candidate.Version.IsPrerelease)))
            .OrderByDescending(candidate => candidate.Version)
            .Select(candidate => new AvailableUpdate(candidate.Version!, candidate.Release.Url, installKind))
            .FirstOrDefault();
    }

    private static SemanticVersion? ParseTag(string tag) =>
        SemanticVersion.TryParse(tag.StartsWith('v') ? tag[1..] : tag, out var version) ? version : null;
}
