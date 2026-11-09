using CommunityToolkit.Mvvm.ComponentModel;
using FactoryPlanner.Models;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.ViewModels;

public sealed record PlanningModeChoice(PlanningMode Value, string Label);
public sealed record PlanningObjectiveChoice(PlanningObjective Value, string Label);
public sealed record PlanSettingsEdit(string Name, PlanSettings Settings);

public sealed partial class PlanSettingsEditorViewModel : ViewModelBase {
    public static IReadOnlyList<PlanningModeChoice> Modes { get; } = [
        new(PlanningMode.TargetDriven, "Target-driven"),
        new(PlanningMode.CapacityDriven, "Capacity-driven")
    ];

    private static readonly IReadOnlyList<PlanningObjectiveChoice> TargetObjectives = [
        new(PlanningObjective.MinimizeExternalSupply, "Minimize external supply"),
        new(PlanningObjective.MinimizeSurplus, "Minimize surplus")
    ];
    private static readonly IReadOnlyList<PlanningObjectiveChoice> CapacityObjectives = [
        new(PlanningObjective.MaximizeTargetOutput, "Maximize target output")
    ];

    public bool IsCreating { get; }
    public string ConfirmText => IsCreating ? "Create" : "Save";
    public IReadOnlyList<PlanningObjectiveChoice> Objectives => SelectedMode.Value == PlanningMode.TargetDriven
        ? TargetObjectives : CapacityObjectives;

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private PlanningModeChoice _selectedMode;
    [ObservableProperty] private PlanningObjectiveChoice _selectedObjective;
    [ObservableProperty] private string? _error;

    public PlanSettingsEditorViewModel(bool isCreating, PlanSettings? settings = null) {
        IsCreating = isCreating;
        var initial = settings ?? new PlanSettings();
        initial.Validate();
        _selectedMode = Modes.Single(mode => mode.Value == initial.Mode);
        _selectedObjective = Objectives.Single(objective => objective.Value == initial.Objective);
    }

    partial void OnSelectedModeChanged(PlanningModeChoice value) {
        OnPropertyChanged(nameof(Objectives));
        SelectedObjective = Objectives[0];
    }

    public PlanSettingsEdit? Validate() {
        Error = null;
        if (IsCreating && string.IsNullOrWhiteSpace(Name)) {
            Error = "Enter a name.";
            return null;
        }

        var settings = new PlanSettings { Mode = SelectedMode.Value, Objective = SelectedObjective.Value };
        settings.Validate();
        return new PlanSettingsEdit(Name.Trim(), settings);
    }
}
