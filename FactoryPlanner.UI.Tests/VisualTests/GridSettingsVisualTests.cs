using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.VisualTests;

public sealed class GridSettingsVisualTests {
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GridSettings_Default(bool dark) {
        var application = Application.Current!;
        var previousTheme = application.RequestedThemeVariant;
        application.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var dialog = new GridSettingsDialog(.5, true);
        try {
            await Verify(dialog).UseDirectory("Snapshots").UseParameters(dark);
        } finally {
            await Dispatcher.UIThread.InvokeAsync(() => {
                dialog.Close();
                application.RequestedThemeVariant = previousTheme;
            });
        }
    }
}
