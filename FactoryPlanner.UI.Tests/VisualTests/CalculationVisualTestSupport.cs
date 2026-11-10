using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Calculation;
using FactoryPlanner.UI.Controls;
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

    /// <summary>
    /// Waits until the editor reports exactly the given feedback instance. Unlike waiting on the
    /// status text, the reference check cannot be satisfied by an earlier solve of the same plan
    /// status (for example the bind-time calculation of the seeded graph).
    /// </summary>
    public static async Task WaitForFeedback(PlanEditor editor, PlanCalculationFeedback expected) {
        for (var attempt = 0; attempt < 200 && !ReferenceEquals(editor.CalculationFeedback, expected); attempt++) {
            await Task.Delay(10);
            Dispatcher.UIThread.RunJobs();
        }
        Assert.Same(expected, editor.CalculationFeedback);
        editor.UpdateLayout();
    }
}
