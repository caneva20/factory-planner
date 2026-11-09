using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.VisualTests;

internal static class CalculationVisualTestSupport {
    public static async Task WaitForStatus(Control root, string expected) {
        var workspace = root as WorkspaceView ?? root.GetVisualDescendants().OfType<WorkspaceView>().Single();
        var status = workspace.FindControl<TextBlock>("CalculationStatus")!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (status.Text != expected) {
            await Task.Delay(10, timeout.Token);
            Dispatcher.UIThread.RunJobs();
        }
        root.UpdateLayout();
    }
}
