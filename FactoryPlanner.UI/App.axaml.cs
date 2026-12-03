using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using FactoryPlanner.Definitions;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Views;
using FactoryPlanner.UI.Services;
using System;
using System.IO;

namespace FactoryPlanner.UI;

public partial class App : Application {
    private readonly SettingsService _settingsService;
    private readonly AppearanceService _appearanceService;
    private readonly WorkspaceApplication _workspaceApplication;
    private SourceFolderWatcher? _sourceWatcher;

    public App() {
        _settingsService = new SettingsService();
        _appearanceService = new AppearanceService(_settingsService);
        _workspaceApplication = new WorkspaceApplication(CreateDefinitionSource(_settingsService));
    }

    private static RepositoryGameSource CreateDefinitionSource(SettingsService settingsService) {
        return DefinitionRepositoryFactory.CreateGameSource(
            Path.Combine(settingsService.SettingsDirectory, "definitions"),
            () => settingsService.Sources.Locations,
            typeof(App).Assembly.GetName().Version ?? new Version(0, 0),
            settingsService.Sources.LoadIndexAsync
        );
    }

    public override void Initialize() {
        AvaloniaXamlLoader.Load(this);
        _appearanceService.ApplyCurrentMode();
    }

    public override void OnFrameworkInitializationCompleted() {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
            desktop.MainWindow = new MainWindow(
                _workspaceApplication,
                _settingsService
            );
            PerfOverlay.Attach(desktop.MainWindow);
        }

        _ = _settingsService.DiscoverSourcesAsync();
        if (_settingsService.CheckForAppUpdatesOnStartup) {
            _ = _settingsService.AppUpdates.CheckAsync();
        }
        _sourceWatcher = _settingsService.WatchDiscoveryFolders();

        base.OnFrameworkInitializationCompleted();
    }
}
