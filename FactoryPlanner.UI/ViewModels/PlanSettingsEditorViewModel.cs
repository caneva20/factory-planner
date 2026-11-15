using CommunityToolkit.Mvvm.ComponentModel;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Controls;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.ViewModels;

public sealed record PlanningModeChoice(PlanningMode Value, string Label, string Description, AppIconName Icon);
public sealed record PlanningObjectiveChoice(PlanningObjective Value, string Label, string Description, AppIconName Icon);
public sealed record PlanSettingsEdit(string Name, PlanSettings Settings);
public sealed record MachineOption(string Id, string Name, string? Icon, double Speed);

public sealed partial class MachineDefaultRow(string categoryId, string label, IReadOnlyList<MachineOption> machines,
    MachineOption selected) : ViewModelBase {
    public string CategoryId { get; } = categoryId;
    public string Label { get; } = label;
    public IReadOnlyList<MachineOption> Machines { get; } = machines;

    [ObservableProperty]
    public partial MachineOption Selected { get; set; } = selected;

    public bool IsImplicit => Selected == Machines[0];
}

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
    public IReadOnlyList<MachineDefaultRow> MachineDefaults { get; }
    public bool HasMachineDefaults => MachineDefaults.Count > 0;
    public IReadOnlyList<PlanningObjectiveChoice> Objectives => SelectedMode.Value == PlanningMode.TargetDriven
        ? TargetObjectives : CapacityObjectives;

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private PlanningModeChoice _selectedMode;
    [ObservableProperty] private PlanningObjectiveChoice _selectedObjective;
    [ObservableProperty] private string? _error;

    private readonly PlanSettings _initial;

    /// <param name="catalog">The plan's game. When given, the dialog offers a default machine for each category of interchangeable machines.</param>
    public PlanSettingsEditorViewModel(bool isCreating, PlanSettings? settings = null, RecipeCatalog? catalog = null) {
        IsCreating = isCreating;
        _initial = settings ?? new PlanSettings();
        var initial = _initial;
        initial.Validate();
        MachineDefaults = (catalog?.MachineCategories ?? []).Where(group => group.Machines.Count > 1).Select(group => {
            var machines = group.Machines.Select(machine => new MachineOption(machine.Id, machine.Name, machine.Icon, machine.Speed)).ToArray();
            var chosen = initial.MachineDefaults.TryGetValue(group.Id, out var id) ? machines.FirstOrDefault(machine => machine.Id == id) : null;

            return new MachineDefaultRow(group.Id, group.Name, machines, chosen ?? machines[0]);
        }).ToArray();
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

        var machineDefaults = _initial.MachineDefaults.Where(entry => MachineDefaults.All(row => row.CategoryId != entry.Key))
            .Concat(MachineDefaults.Where(row => !row.IsImplicit).Select(row => KeyValuePair.Create(row.CategoryId, row.Selected.Id)))
            .ToDictionary();
        var settings = new PlanSettings {
            Mode = SelectedMode.Value, Objective = SelectedObjective.Value, MachineDefaults = machineDefaults
        };
        settings.Validate();
        return new PlanSettingsEdit(Name.Trim(), settings);
    }
}
