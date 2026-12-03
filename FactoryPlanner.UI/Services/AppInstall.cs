using System.Linq;
using Velopack;
using Velopack.Locators;

namespace FactoryPlanner.UI.Services;

public static class AppInstall {
    public static UpdateInstallKind Detect() =>
        VelopackLocator.IsCurrentSet && new UpdateManager(GitHubReleaseFeed.RepositoryUrl).IsInstalled ? UpdateInstallKind.Velopack : UpdateInstallKind.Manual;

    /// <summary>The running version, read from the informational version that <c>-p:Version</c> sets.</summary>
    public static SemanticVersion CurrentVersion() {
        var text = typeof(AppInstall).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .Cast<System.Reflection.AssemblyInformationalVersionAttribute>()
            .FirstOrDefault()?.InformationalVersion ?? "0.0.0";
        return SemanticVersion.Parse(text.Split('+')[0]);
    }
}
