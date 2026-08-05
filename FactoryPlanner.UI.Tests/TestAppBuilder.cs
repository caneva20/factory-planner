using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;

[assembly: AvaloniaTestApplication(typeof(FactoryPlanner.UI.Tests.TestAppBuilder))]

namespace FactoryPlanner.UI.Tests;

public static class TestAppBuilder {
    public static AppBuilder BuildAvaloniaApp() => AppBuilder
        .Configure<App>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions {
            UseHeadlessDrawing = false
        })
        .WithInterFont();
}
