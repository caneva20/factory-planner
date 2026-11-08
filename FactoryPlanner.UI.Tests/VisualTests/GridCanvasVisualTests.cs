using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Styling;
using Avalonia.Threading;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.UI.Tests.VisualTests;

public sealed class GridCanvasVisualTests {
    [AvaloniaTheory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Grid_PannedAndZoomed(bool dark, bool visible) {
        var application = Application.Current!;
        var previousTheme = application.RequestedThemeVariant;
        application.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var viewport = new GridCanvas { IsGridVisible = visible };
        viewport.Bind(GridCanvas.BackgroundBrushProperty, new DynamicResourceExtension("EditorBackgroundBrush"));
        viewport.Bind(GridCanvas.GridBrushProperty, new DynamicResourceExtension("EditorGridBrush"));
        viewport.SetViewport(-37, 23, 0.8);
        var window = new Window { Width = 400, Height = 300, Content = viewport };
        try {
            await Verify(window).UseDirectory("Snapshots").UseParameters(dark, visible);
        } finally {
            await Dispatcher.UIThread.InvokeAsync(() => {
                window.Close();
                application.RequestedThemeVariant = previousTheme;
            });
        }
    }

    [AvaloniaTheory]
    [InlineData(false, .8, false)]
    [InlineData(true, .8, false)]
    [InlineData(false, 0, true)]
    public async Task Grid_CustomAppearance(bool dark, double strength, bool majorLines) {
        var application = Application.Current!;
        var previousTheme = application.RequestedThemeVariant;
        application.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var viewport = new GridCanvas { GridStrength = strength, ShowMajorGridLines = majorLines };
        viewport.Bind(GridCanvas.BackgroundBrushProperty, new DynamicResourceExtension("EditorBackgroundBrush"));
        viewport.Bind(GridCanvas.GridBrushProperty, new DynamicResourceExtension("EditorGridBrush"));
        viewport.SetViewport(-37, 23, .8);
        var window = new Window { Width = 400, Height = 300, Content = viewport };
        try {
            await Verify(window).UseDirectory("Snapshots").UseParameters(dark, strength, majorLines);
        } finally {
            await Dispatcher.UIThread.InvokeAsync(() => {
                window.Close();
                application.RequestedThemeVariant = previousTheme;
            });
        }
    }
}
