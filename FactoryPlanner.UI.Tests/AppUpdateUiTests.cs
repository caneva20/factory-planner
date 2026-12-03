using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Installation;
using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;
using Velopack;

namespace FactoryPlanner.UI.Tests;

public sealed class AppUpdateUiTests : IDisposable {
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"app-update-ui-{Guid.NewGuid():N}");
    private static readonly SemanticVersion Current = SemanticVersion.Parse("0.2.0");

    private static AppUpdateViewModel CreateViewModel(
        IReadOnlyList<ReleaseInfo> releases,
        FakeInstaller installer,
        UpdateInstallKind kind = UpdateInstallKind.Velopack
    ) => new(new AppUpdateService(new FakeFeed(releases), Current, kind), installer, Current);

    private static ReleaseInfo Release(string tag) => new(tag, $"https://example.test/{tag}", false);

    private SettingsService CreateSettings(AppUpdateViewModel updates) =>
        new(Path.Combine(_root, "settings")) { AppUpdates = updates };

    [Fact]
    public async Task ACheckFindsAnUpdateAndDownloadsItBeforeRestart() {
        var installer = new FakeInstaller();
        var updates = CreateViewModel([Release("v0.3.0")], installer);

        await updates.CheckAsync();

        Assert.Equal(AppUpdatePhase.Available, updates.Phase);
        Assert.Equal("Update to 0.3.0", updates.ActionText);

        await updates.PerformActionAsync(_ => Task.CompletedTask);

        Assert.Equal(AppUpdatePhase.Ready, updates.Phase);
        Assert.Equal("Restart", updates.ActionText);
        Assert.False(installer.Restarted);

        await updates.PerformActionAsync(_ => Task.CompletedTask);

        Assert.True(installer.Restarted);
    }

    [Fact]
    public async Task ADownloadFailureOffersRetry() {
        var installer = new FakeInstaller { Failure = new IOException("disk full") };
        var updates = CreateViewModel([Release("v0.3.0")], installer);
        await updates.CheckAsync();

        await updates.PerformActionAsync(_ => Task.CompletedTask);

        Assert.Equal(AppUpdatePhase.DownloadFailed, updates.Phase);
        Assert.Equal("The update failed: disk full", updates.NoticeMessage);
        Assert.Equal(NoticeSeverity.Warning, updates.NoticeSeverity);
        Assert.Equal("Retry", updates.ActionText);

        installer.Failure = null;
        await updates.PerformActionAsync(_ => Task.CompletedTask);

        Assert.Equal(AppUpdatePhase.Ready, updates.Phase);
    }

    [Fact]
    public async Task AManualInstallOpensTheReleasePage() {
        var updates = CreateViewModel([Release("v0.3.0")], new FakeInstaller(), UpdateInstallKind.Manual);
        await updates.CheckAsync();
        string? opened = null;

        Assert.Equal("View release", updates.ActionText);
        await updates.PerformActionAsync(url => {
            opened = url;
            return Task.CompletedTask;
        });

        Assert.Equal("https://example.test/v0.3.0", opened);
        Assert.Equal(AppUpdatePhase.Available, updates.Phase);
    }

    [Fact]
    public async Task CheckResultsReportInTheStatusText() {
        var current = CreateViewModel([Release("v0.2.0")], new FakeInstaller());
        await current.CheckAsync();
        Assert.Equal("Up to date", current.StatusText);
        Assert.False(current.HasNotice);

        var failing = new AppUpdateViewModel(
            new AppUpdateService(new FakeFeed(null), Current, UpdateInstallKind.Velopack),
            new FakeInstaller(),
            Current);
        await failing.CheckAsync();
        Assert.Equal("Couldn't check for updates", failing.StatusText);
        Assert.False(failing.HasNotice);
    }

    [AvaloniaFact]
    public async Task HomeShowsTheUpdateNoticeWithItsAction() {
        var updates = CreateViewModel([Release("v0.3.0")], new FakeInstaller());
        var settings = CreateSettings(updates);
        var viewModel = new HomeViewModel(
            new WorkspaceApplication(TestDefinitions.Source),
            settings,
            _ => Task.FromResult<string?>(null),
            (_, _) => Task.CompletedTask,
            _ => Task.CompletedTask,
            _ => Task.CompletedTask,
            (_, _, _) => Task.FromResult<InstallStoppedException?>(null));
        var view = new HomeView { DataContext = viewModel };
        var window = new Window { Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try {
            var notice = view.GetVisualDescendants().OfType<InlineNotice>().Single();
            Assert.False(notice.IsVisible);

            await updates.CheckAsync();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var button = notice.GetVisualDescendants().OfType<AppButton>().Single();

            Assert.True(notice.IsVisible);
            Assert.Equal(NoticeSeverity.Information, notice.Severity);
            Assert.Equal("Factory Planner 0.3.0 is available.", notice.Message);
            Assert.True(button.IsVisible);
            Assert.Equal("Update to 0.3.0", button.Content);

            await viewModel.AppUpdateActionCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(NoticeSeverity.Success, notice.Severity);
            Assert.Equal("Factory Planner 0.3.0 is ready.", notice.Message);
            Assert.Equal("Restart", button.Content);
        } finally {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void InlineNoticeWithoutAnActionShowsNoButton() {
        var notice = new InlineNotice { Message = "Plain" };
        var window = new Window { Content = notice };
        window.Show();
        try {
            Assert.False(notice.GetVisualDescendants().OfType<AppButton>().Single().IsVisible);
        } finally {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task SettingsShowsTheVersionCheckResultAndTheStartupSwitch() {
        var updates = CreateViewModel([Release("v0.2.0")], new FakeInstaller());
        var settings = CreateSettings(updates);
        var viewModel = new SettingsViewModel(new WorkspaceApplication(TestDefinitions.Source), settings);
        var window = new SettingsWindow(viewModel);
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var status = window.FindControl<TextBlock>("AppUpdateStatusText")!;
            var button = window.FindControl<AppButton>("CheckForUpdatesButton")!;
            var toggle = window.FindControl<ToggleSwitch>("CheckAppUpdatesToggle")!;

            Assert.Equal("0.2.0", window.FindControl<TextBlock>("AppVersionText")!.Text);
            Assert.False(status.IsVisible);
            Assert.Equal("Check for updates", button.Content);
            Assert.True(toggle.IsChecked);

            await updates.CheckAsync();
            Dispatcher.UIThread.RunJobs();

            Assert.True(status.IsVisible);
            Assert.Equal("· Up to date", status.Text);

            toggle.IsChecked = false;
            Assert.False(new SettingsService(Path.Combine(_root, "settings")).CheckForAppUpdatesOnStartup);
        } finally {
            window.Close();
        }
    }

    public void Dispose() {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private sealed class FakeFeed(IReadOnlyList<ReleaseInfo>? releases) : IReleaseFeed {
        public Task<IReadOnlyList<ReleaseInfo>> ListAsync(CancellationToken cancellationToken) =>
            releases is null ? throw new HttpRequestException("offline") : Task.FromResult(releases);
    }

    private sealed class FakeInstaller : IAppUpdateInstaller {
        public Exception? Failure { get; set; }
        public bool Restarted { get; private set; }

        public Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken cancellationToken) {
            progress(50);
            return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
        }

        public void ApplyAndRestart() => Restarted = true;
    }
}
