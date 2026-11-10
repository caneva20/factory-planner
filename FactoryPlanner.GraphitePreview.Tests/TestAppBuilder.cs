using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using FactoryPlanner.GraphitePreview;

[assembly: AvaloniaTestApplication(typeof(FactoryPlanner.GraphitePreview.Tests.TestAppBuilder))]

namespace FactoryPlanner.GraphitePreview.Tests;

public static class TestAppBuilder {
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<PreviewApp>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
        .WithInterFont();
}
