using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace FactoryPlanner.GraphitePreview;

public sealed partial class PreviewApp : Application {
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted() {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
            var args = Environment.GetCommandLineArgs();
            desktop.MainWindow = args.Contains("--endpoints") ? new EndpointsWindow()
                : args.Contains("--power") ? new PowerWindow()
                : args.Contains("--machine-setup") ? new MachineSetupWindow()
                : args.Contains("--recipe-study") ? new RecipeStudyWindow()
                : args.Contains("--nodes") ? new NodesWindow() : new ControlsWindow();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
