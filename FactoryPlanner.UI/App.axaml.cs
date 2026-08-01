using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Views;
using FactoryPlanner.UI.Services;

namespace FactoryPlanner.UI;

public partial class App : Application {
    private readonly SettingsService _settingsService;
    private readonly AppearanceService _appearanceService;
    private readonly WorkspaceApplication _workspaceApplication;

    public App() {
        _settingsService = new SettingsService();
        _appearanceService = new AppearanceService(_settingsService);
        _workspaceApplication = new WorkspaceApplication(GameCatalog.Default);
    }

    public override void Initialize() {
        AvaloniaXamlLoader.Load(this);
        _appearanceService.ApplyCurrentMode();
    }

    public override void OnFrameworkInitializationCompleted() {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
            desktop.MainWindow = new MainWindow(
                _workspaceApplication,
                _appearanceService,
                _settingsService
            );
        }

        base.OnFrameworkInitializationCompleted();
    }
}
