using FactoryPlanner.Models;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI.Tests;

public sealed class PlanSettingsEditorViewModelTests {
    [Fact]
    public void NewPlanRequiresANameAndUsesDefaultSettings() {
        var model = new PlanSettingsEditorViewModel(true);
        Assert.Null(model.Validate());
        Assert.Equal("Enter a name.", model.Error);
        model.Name = "  Iron  ";
        var result = Assert.IsType<PlanSettingsEdit>(model.Validate());
        Assert.Equal("Iron", result.Name);
        Assert.Equal(new PlanSettings(), result.Settings);
        Assert.Null(model.Error);
    }

    [Theory]
    [InlineData(PlanningMode.TargetDriven, PlanningObjective.MinimizeExternalSupply)]
    [InlineData(PlanningMode.TargetDriven, PlanningObjective.MinimizeSurplus)]
    [InlineData(PlanningMode.CapacityDriven, PlanningObjective.MaximizeTargetOutput)]
    public void EditingRestoresSettingsWithoutRequiringAName(PlanningMode mode, PlanningObjective objective) {
        var settings = new PlanSettings { Mode = mode, Objective = objective };
        var model = new PlanSettingsEditorViewModel(false, settings);
        Assert.Equal(settings, model.Validate()!.Settings);
        Assert.Equal(objective, model.SelectedObjective.Value);
    }

    [Fact]
    public void SwitchingModesSelectsAnAllowedObjective() {
        var model = new PlanSettingsEditorViewModel(false);
        Assert.Equal(2, model.Objectives.Count);
        model.SelectedMode = PlanSettingsEditorViewModel.Modes[1];
        Assert.Equal(PlanningObjective.MaximizeTargetOutput, Assert.Single(model.Objectives).Value);
        model.Validate()!.Settings.Validate();
        model.SelectedMode = PlanSettingsEditorViewModel.Modes[0];
        Assert.Equal(2, model.Objectives.Count);
        Assert.Equal(PlanningObjective.MinimizeExternalSupply, model.SelectedObjective.Value);
        model.Validate()!.Settings.Validate();
    }
}
