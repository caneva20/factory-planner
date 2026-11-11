using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace FactoryPlanner.GraphitePreview;

public sealed partial class PreviewApp : Application {
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted() {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = Environment.GetCommandLineArgs().Contains("--nodes")
                ? new NodesWindow() : new ControlsWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
