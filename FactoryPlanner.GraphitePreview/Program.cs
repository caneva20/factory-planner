using Avalonia;

namespace FactoryPlanner.GraphitePreview;

internal static class Program {
    [STAThread]
    public static void Main(string[] args) => AppBuilder.Configure<PreviewApp>()
        .UsePlatformDetect().WithInterFont().LogToTrace()
        .StartWithClassicDesktopLifetime(args);
}
