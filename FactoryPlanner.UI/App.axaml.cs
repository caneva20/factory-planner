using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using FactoryPlanner.Definitions;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Views;
using FactoryPlanner.UI.Services;
using System;
using System.IO;
using System.Net.Http;

namespace FactoryPlanner.UI;

public partial class App : Application {
    private readonly SettingsService _settingsService;
    private readonly AppearanceService _appearanceService;
    private readonly WorkspaceApplication _workspaceApplication;

    public App() {
        _settingsService = new SettingsService();
        _appearanceService = new AppearanceService(_settingsService);
        _workspaceApplication = new WorkspaceApplication(CreateDefinitionSource(_settingsService));
    }

    private static RepositoryGameSource CreateDefinitionSource(SettingsService settingsService) {
        var client = new DefinitionRepositoryClient(
            new ContentReader(new HttpClient()),
            new FileDefinitionCache(Path.Combine(settingsService.SettingsDirectory, "definitions"))
        );

        return new RepositoryGameSource(
            client,
            () => settingsService.Repositories,
            typeof(App).Assembly.GetName().Version ?? new Version(0, 0)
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

        base.OnFrameworkInitializationCompleted();
    }
}
