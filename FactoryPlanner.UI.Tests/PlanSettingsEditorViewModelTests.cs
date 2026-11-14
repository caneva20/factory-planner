using FactoryPlanner.Models;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI.Tests;

public sealed class PlanSettingsEditorViewModelTests {
    [Fact]
    public void NewPlanRequiresANameAndUsesDefaultSettings() {
        var model = new PlanSettingsEditorViewModel(true);
        Assert.Null(model.Validate());
        Assert.Equal("Enter a name.", model.Error);
        Assert.True(model.HasNameError);
        model.Name = "  Iron  ";
        var result = Assert.IsType<PlanSettingsEdit>(model.Validate());
        Assert.Equal("Iron", result.Name);
        Assert.Equal(new PlanSettings(), result.Settings);
        Assert.Null(model.Error);
        Assert.False(model.HasNameError);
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
        Assert.Equal(mode == PlanningMode.TargetDriven, model.IsTargetDriven);
        Assert.Equal(mode == PlanningMode.CapacityDriven, model.IsCapacityDriven);
        Assert.Equal(objective == PlanningObjective.MinimizeExternalSupply, model.UsesLessExternalSupply);
        Assert.Equal(objective == PlanningObjective.MinimizeSurplus, model.MakesLessSurplus);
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

    [Fact]
    public void RadioChoicesUseTheSameModeAndObjectiveState() {
        var model = new PlanSettingsEditorViewModel(false);
        model.MakesLessSurplus = true;
        Assert.Equal(PlanningObjective.MinimizeSurplus, model.SelectedObjective.Value);
        Assert.False(model.UsesLessExternalSupply);

        model.IsCapacityDriven = true;
        Assert.False(model.IsTargetDriven);
        Assert.False(model.MakesLessSurplus);
        Assert.Equal(PlanningObjective.MaximizeTargetOutput, model.SelectedObjective.Value);
        model.UsesLessExternalSupply = true;
        Assert.Equal(PlanningObjective.MaximizeTargetOutput, model.SelectedObjective.Value);

        model.IsTargetDriven = true;
        Assert.True(model.UsesLessExternalSupply);
        Assert.False(model.IsCapacityDriven);
        model.IsTargetDriven = false;
        Assert.True(model.IsTargetDriven);
        Assert.Equal(PlanningObjective.MinimizeExternalSupply, model.SelectedObjective.Value);
    }
}
