using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI.Tests.E2E;

public sealed class PlanManagementTests {
    [AvaloniaFact]
    public void RenamingThePlanFromPlanSettingsUpdatesTheSidebar() {
        using var app = OpenFactoryWithPlan("Main");
        app.Press(Key.S, RawInputModifiers.Control);

        app.Click(RailItem(app, "Plan Settings"));
        app.Click(app.FindByText<AppButton>("Rename Plan"));
        var dialog = app.Dialog;
        var input = app.Find<TextBox>("ValueInput", dialog);
        input.SelectAll();
        app.Type("Smelting");
        app.Click(app.FindByText<AppButton>("Rename", dialog));

        Assert.Equal("Smelting", Assert.Single(app.Application.ActiveWorkspace!.Workspace.Plans).Name);

        app.Click(RailItem(app, "Plans"));
        Assert.Contains(PlanRowNames(app), name => name == "Smelting");
    }

    [AvaloniaFact]
    public void TrashingAPlanMovesItToTrashAndRestoreBringsItBack() {
        using var app = OpenFactoryWithPlan("Main");
        app.Press(Key.S, RawInputModifiers.Control);

        TrashFirstPlan(app);
        app.Click(app.FindByText<AppButton>("Move to Trash", app.Dialog));

        var workspace = app.Application.ActiveWorkspace!;
        Assert.Single(workspace.TrashedPlans);
        Assert.DoesNotContain("Main", PlanRowNames(app));

        app.Click(RailItem(app, "Trash"));
        app.Click(app.FindByText<AppButton>("Restore"));

        Assert.Empty(workspace.TrashedPlans);
        Assert.Single(workspace.PlanEntries);
    }

    private static NavigationRailItem RailItem(AppHarness app, string label) =>
        app.Window.GetVisualDescendants()
            .OfType<NavigationRailItem>()
            .First(item => item.IsEffectivelyVisible && item.Label == label);

    [AvaloniaFact]
    public void ExportingAPlanThenImportingItAddsACopy() {
        using var app = OpenFactoryWithPlan("Main");
        app.Press(Key.S, RawInputModifiers.Control);
        var file = Path.Combine(app.FactoriesDirectory, "main.json");
        var transfer = new FakeTransferInteraction { PlanExportDestination = file, PlanToImport = file, Confirmation = true };
        UseTransfer(app, transfer);

        ExportFirstPlan(app);
        Assert.True(File.Exists(file), string.Join(",", transfer.Confirmations.Concat(transfer.InformationTitles)));
        Assert.Contains("Plan Exported", transfer.InformationTitles);

        app.InvokeMenuItem("_Import Plan...");

        Assert.Equal(2, app.Application.ActiveWorkspace!.PlanEntries.Count);
    }

    [AvaloniaFact]
    public void SavingTheFactoryAsWritesACopyAtTheChosenFolder() {
        using var app = OpenFactoryWithPlan("Main");
        app.Press(Key.S, RawInputModifiers.Control);
        var destination = Path.Combine(app.FactoriesDirectory, "copy");
        var transfer = new FakeTransferInteraction { FactoryDestination = destination, Confirmation = false };
        UseTransfer(app, transfer);

        app.InvokeMenuItem("Save Factory _As...");

        Assert.True(Directory.Exists(destination));
        Assert.Equal("Alpha", app.Application.ActiveWorkspace!.Workspace.Name);
        Assert.Contains("Factory Copied", transfer.Confirmations);
    }

    private static void UseTransfer(AppHarness app, FakeTransferInteraction transfer) {
        app.Window.TransferInteraction = transfer;
        app.Window.GetVisualDescendants().OfType<WorkspaceSidebar>().Single().TransferInteraction = transfer;
    }

    private static void ExportFirstPlan(AppHarness app) {
        var row = app.Window.GetVisualDescendants().OfType<PlanSidebarRow>().First(r => r.IsEffectivelyVisible);

        Assert.IsType<PlanSidebarItemViewModel>(row.DataContext).ExportCommand.Execute(null);
        AppHarness.Settle();
    }

    /// <summary>Runs a row context-menu command; its menu items bind only once the popup opens.</summary>
    private static void TrashFirstPlan(AppHarness app) {
        var row = app.Window.GetVisualDescendants().OfType<PlanSidebarRow>().First(r => r.IsEffectivelyVisible);
        var viewModel = Assert.IsType<PlanSidebarItemViewModel>(row.DataContext);

        viewModel.TrashCommand.Execute(null);
        AppHarness.Settle();
    }

    private static IEnumerable<string> PlanRowNames(AppHarness app) =>
        app.Window.GetVisualDescendants()
            .OfType<PlanSidebarRow>()
            .SelectMany(row => row.GetVisualDescendants().OfType<TextBlock>())
            .Select(label => label.Text ?? string.Empty);

    private static AppHarness OpenFactoryWithPlan(string planName) {
        var app = new AppHarness();
        app.CreateFactory("Alpha");
        app.CreatePlan(planName);

        return app;
    }
}
