using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.VisualTests;

public sealed class SettingsWindowVisualTests {
    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task SettingsWindow_Pages(int page) {
        var directory = Path.Combine(Path.GetTempPath(), "settings-window-visual");
        var viewModel = new SettingsViewModel(
            new WorkspaceApplication(TestDefinitions.Source),
            new SettingsService(directory)
        ) {
            SelectedPage = page
        };
        await viewModel.Repositories.Refresh();
        var window = new SettingsWindow(viewModel);

        try {
            await Verify(window).UseDirectory("Snapshots").UseParameters(page);
        } finally {
            await Dispatcher.UIThread.InvokeAsync(window.Close);

            if (Directory.Exists(directory)) {
                Directory.Delete(directory, true);
            }
        }
    }
}
