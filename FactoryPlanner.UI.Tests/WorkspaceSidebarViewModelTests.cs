using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI.Tests;

public sealed class WorkspaceSidebarViewModelTests {
    [Fact]
    public void FiltersAndSortsOnlyWhenTheListIsLong() {
        var model = CreateModel();
        model.Plans = Enumerable.Range(1, 7).Select(index => Plan($"Plan {index}")).ToArray();
        Assert.False(model.ShowPlanTools);

        model.Plans = [.. model.Plans, Plan("Zinc", PlanSessionState.Dirty), Plan("Alloy", PlanSessionState.Draft)];
        Assert.True(model.ShowPlanTools);

        model.FilterText = " zi ";
        Assert.Equal(["Zinc"], model.VisiblePlans.Select(plan => plan.DisplayName));

        model.FilterText = "nothing";
        Assert.True(model.HasNoMatches);

        model.FilterText = "";
        model.SortIndex = (int)PlanSortMode.UnsavedFirst;
        Assert.Equal(["Zinc", "Alloy"], model.VisiblePlans.Take(2).Select(plan => plan.DisplayName));

        model.SortIndex = (int)PlanSortMode.Name;
        Assert.Equal("Alloy", model.VisiblePlans[0].DisplayName);
    }

    [Fact]
    public void LabelsUnsavedAndDraftPlans() {
        Assert.Equal("Unsaved", Plan("A", PlanSessionState.Dirty).StateLabel);
        Assert.Equal("Draft", Plan("A", PlanSessionState.Draft).StateLabel);
        Assert.Null(Plan("A").StateLabel);
    }

    [Fact]
    public void ReportsUpdateAvailabilityInTextAndAutomationName() {
        var model = CreateModel();
        model.UnsavedCount = 2;
        model.SetDefinition(12, new DefinitionCheck(DefinitionCheckState.Available, 14));

        Assert.True(model.IsUpdateAvailable);
        Assert.Equal("12 → 14", model.RevisionText);
        Assert.Equal("Update…", model.DefinitionActionText);
        Assert.Equal("Plans, 2 unsaved, definition update available", model.ReopenAutomationName);

        model.SetDefinition(12, new DefinitionCheck(DefinitionCheckState.Offline));
        Assert.Equal("12", model.RevisionText);
        Assert.Equal("Retry", model.DefinitionActionText);
        Assert.Equal("Offline", model.DefinitionStatusText);
    }

    [Fact]
    public void ChecksWhileUnavailableAndUpdatesWhenAvailable() {
        var calls = new List<string>();
        var model = new WorkspaceSidebarViewModel(
            () => Task.CompletedTask,
            () => Task.CompletedTask,
            () => Task.CompletedTask,
            () => Task.CompletedTask,
            () => { calls.Add("check"); return Task.CompletedTask; },
            () => { calls.Add("update"); return Task.CompletedTask; }
        );

        model.RunDefinitionActionCommand.Execute(null);
        model.SetDefinition(1, new DefinitionCheck(DefinitionCheckState.Available, 2));
        model.RunDefinitionActionCommand.Execute(null);
        model.SetDefinition(1, new DefinitionCheck(DefinitionCheckState.Checking));

        Assert.Equal(["check", "update"], calls);
        Assert.False(model.RunDefinitionActionCommand.CanExecute(null));
    }

    private static WorkspaceSidebarViewModel CreateModel() => new(
        () => Task.CompletedTask,
        () => Task.CompletedTask,
        () => Task.CompletedTask,
        () => Task.CompletedTask,
        () => Task.CompletedTask,
        () => Task.CompletedTask
    );

    private static PlanSidebarItemViewModel Plan(string name, PlanSessionState state = PlanSessionState.Saved) => new(
        name,
        false,
        state,
        false,
        new PlanPreview([], []),
        () => Task.CompletedTask,
        () => Task.CompletedTask,
        () => Task.CompletedTask,
        () => Task.CompletedTask,
        () => Task.CompletedTask,
        () => Task.CompletedTask,
        null
    );
}
