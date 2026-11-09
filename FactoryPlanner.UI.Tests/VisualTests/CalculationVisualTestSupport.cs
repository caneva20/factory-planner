using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.UI.Tests.VisualTests;

internal static class CalculationVisualTestSupport {
    public static async Task WaitForStatus(Control root, string expected) {
        var editor = root.GetVisualDescendants().OfType<PlanEditor>().Single();
        var status = editor.FindControl<TextBlock>("CalculationStatus")!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (status.Text != expected) {
            await Task.Delay(10, timeout.Token);
            Dispatcher.UIThread.RunJobs();
        }
        root.UpdateLayout();
    }
}
