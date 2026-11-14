using CommunityToolkit.Mvvm.ComponentModel;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Controls;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.ViewModels;

public sealed record PlanningModeChoice(PlanningMode Value, string Label, string Description, AppIconName Icon);
public sealed record PlanningObjectiveChoice(PlanningObjective Value, string Label, string Description, AppIconName Icon);
public sealed record PlanSettingsEdit(string Name, PlanSettings Settings);

public sealed partial class PlanSettingsEditorViewModel : ViewModelBase {
    public static IReadOnlyList<PlanningModeChoice> Modes { get; } = [
        new(PlanningMode.TargetDriven, "Meet a production target", "Start with how much you want to make.", AppIconName.Target),
        new(PlanningMode.CapacityDriven, "Use available capacity", "Start with the production capacity you have.", AppIconName.Factory)
    ];

    private static readonly IReadOnlyList<PlanningObjectiveChoice> TargetObjectives = [
        new(PlanningObjective.MinimizeExternalSupply, "Use less from outside", "Bring in fewer materials from outside this plan.", AppIconName.Supply),
        new(PlanningObjective.MinimizeSurplus, "Make less extra output", "Produce less beyond the amounts you need.", AppIconName.Surplus)
    ];
    private static readonly IReadOnlyList<PlanningObjectiveChoice> CapacityObjectives = [
        new(PlanningObjective.MaximizeTargetOutput, "Make as much as possible",
            "Use the available capacity to make as much of your target products as possible.", AppIconName.Output)
    ];

    public bool IsCreating { get; }
    public string ConfirmText => IsCreating ? "Create" : "Save";
    public PlanningModeChoice TargetMode => Modes[0];
    public PlanningModeChoice CapacityMode => Modes[1];
    public PlanningObjectiveChoice ExternalSupplyObjective => TargetObjectives[0];
    public PlanningObjectiveChoice SurplusObjective => TargetObjectives[1];
    public PlanningObjectiveChoice CapacityObjective => CapacityObjectives[0];
    public bool IsTargetDriven {
        get => SelectedMode.Value == PlanningMode.TargetDriven;
        set { if (value) SelectedMode = TargetMode; }
    }
    public bool IsCapacityDriven {
        get => SelectedMode.Value == PlanningMode.CapacityDriven;
        set { if (value) SelectedMode = CapacityMode; }
    }
    public bool UsesLessExternalSupply {
        get => SelectedObjective.Value == PlanningObjective.MinimizeExternalSupply;
        set { if (value && IsTargetDriven) SelectedObjective = ExternalSupplyObjective; }
    }
    public bool MakesLessSurplus {
        get => SelectedObjective.Value == PlanningObjective.MinimizeSurplus;
        set { if (value && IsTargetDriven) SelectedObjective = SurplusObjective; }
    }
    public bool HasNameError => Error is not null;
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
        OnPropertyChanged(nameof(IsTargetDriven));
        OnPropertyChanged(nameof(IsCapacityDriven));
    }

    partial void OnSelectedObjectiveChanged(PlanningObjectiveChoice value) {
        OnPropertyChanged(nameof(UsesLessExternalSupply));
        OnPropertyChanged(nameof(MakesLessSurplus));
    }

    partial void OnErrorChanged(string? value) => OnPropertyChanged(nameof(HasNameError));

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
