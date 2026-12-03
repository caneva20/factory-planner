using System.Text.Json;
using FactoryPlanner.UI.Services;
using Velopack;

namespace FactoryPlanner.UI.Tests;

public sealed class AppUpdateServiceTests : IDisposable {
    private readonly string _root = Path.Combine("/tmp/opencode", $"app-update-{Guid.NewGuid():N}");

    private static ReleaseInfo Release(string tag, bool prerelease = false) =>
        new(tag, $"https://example.test/{tag}", prerelease);

    private static AvailableUpdate? Select(string current, params ReleaseInfo[] releases) =>
        AppUpdateService.Select(releases, SemanticVersion.Parse(current), UpdateInstallKind.Velopack);

    [Fact]
    public void AStableBuildSeesTheNewestStableRelease() {
        var update = Select("0.2.0", Release("v0.2.0"), Release("v0.3.0"), Release("v0.2.5"), Release("v0.4.0-rc.1", true));
        Assert.Equal("0.3.0", update!.Version.ToString());
        Assert.Equal("https://example.test/v0.3.0", update.ReleaseUrl);
    }

    [Fact]
    public void AStableBuildIgnoresPrereleasesByFlagOrByVersion() {
        Assert.Null(Select("0.2.0", Release("v0.3.0-rc.1", true), Release("v0.3.0-rc.2")));
    }

    [Fact]
    public void APrereleaseBuildAlsoSeesPrereleases() {
        var update = Select("0.3.0-rc.1", Release("v0.3.0-rc.2", true), Release("v0.2.0"));
        Assert.Equal("0.3.0-rc.2", update!.Version.ToString());
    }

    [Fact]
    public void APrereleaseBuildPrefersTheStableReleaseOfTheSameVersion() {
        var update = Select("0.3.0-rc.2", Release("v0.3.0-rc.3", true), Release("v0.3.0"));
        Assert.Equal("0.3.0", update!.Version.ToString());
    }

    [Fact]
    public void NothingIsOfferedWhenTheAppIsCurrentOrNewer() {
        Assert.Null(Select("0.3.0", Release("v0.3.0"), Release("v0.2.0")));
        Assert.Null(Select("0.3.0-rc.1", Release("v0.2.0")));
    }

    [Fact]
    public void UnparseableTagsAreSkipped() {
        Assert.Equal("0.3.0", Select("0.2.0", Release("nightly"), Release("v0.3.0"))!.Version.ToString());
    }

    [Theory]
    [InlineData(UpdateInstallKind.Velopack)]
    [InlineData(UpdateInstallKind.Manual)]
    public void TheUpdateCarriesTheInstallKind(UpdateInstallKind kind) {
        var update = AppUpdateService.Select([Release("v0.3.0")], SemanticVersion.Parse("0.2.0"), kind);
        Assert.Equal(kind, update!.InstallKind);
    }

    [Fact]
    public async Task CheckAsyncReadsTheFeed() {
        var service = new AppUpdateService(new FakeFeed([Release("v0.3.0")]), SemanticVersion.Parse("0.2.0"), UpdateInstallKind.Manual);
        Assert.Equal("0.3.0", (await service.CheckAsync(TestContext.Current.CancellationToken))!.Version.ToString());
    }

    [Fact]
    public void TheGitHubFeedSkipsDrafts() {
        using var document = JsonDocument.Parse("""
            [
              {"tag_name":"v0.3.0","html_url":"https://github.com/x/v0.3.0","prerelease":false,"draft":false},
              {"tag_name":"v0.4.0","html_url":"https://github.com/x/v0.4.0","prerelease":false,"draft":true},
              {"tag_name":"v0.3.1-rc.1","html_url":"https://github.com/x/v0.3.1-rc.1","prerelease":true,"draft":false}
            ]
            """);
        Assert.Equal(
            [Release("v0.3.0") with { Url = "https://github.com/x/v0.3.0" },
             Release("v0.3.1-rc.1", true) with { Url = "https://github.com/x/v0.3.1-rc.1" }],
            GitHubReleaseFeed.Parse(document));
    }

    [Fact]
    public void UpdateSwitchesDefaultToCheckingOnlyAndPersist() {
        var directory = Path.Combine(_root, "settings");
        var settings = new SettingsService(directory);
        Assert.True(settings.CheckForAppUpdatesOnStartup);
        Assert.False(settings.InstallAppUpdatesAutomatically);

        settings.CheckForAppUpdatesOnStartup = false;
        settings.InstallAppUpdatesAutomatically = true;

        var reloaded = new SettingsService(directory);
        Assert.False(reloaded.CheckForAppUpdatesOnStartup);
        Assert.True(reloaded.InstallAppUpdatesAutomatically);
    }

    public void Dispose() {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private sealed class FakeFeed(IReadOnlyList<ReleaseInfo> releases) : IReleaseFeed {
        public Task<IReadOnlyList<ReleaseInfo>> ListAsync(CancellationToken cancellationToken) => Task.FromResult(releases);
    }
}
