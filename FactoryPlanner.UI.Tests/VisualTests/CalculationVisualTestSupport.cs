using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Calculation;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.VisualTests;

internal static class CalculationVisualTestSupport {
    /// <summary>Waits until the editor under <paramref name="root"/> has published its first calculation.</summary>
    public static async Task WaitForCalculation(Control root) {
        var editor = root as PlanEditor ?? root.GetVisualDescendants().OfType<PlanEditor>().Single();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (editor.CalculationFeedback == null) {
            await Task.Delay(10, timeout.Token);
            Dispatcher.UIThread.RunJobs();
        }
        root.UpdateLayout();
    }

    /// <summary>
    /// Waits until the editor reports exactly the given feedback instance. The reference check
    /// cannot be satisfied by an earlier solve (for example the bind-time calculation of the
    /// seeded graph).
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
