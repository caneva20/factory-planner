namespace FactoryPlanner.Models;

public enum PlanningMode {
    TargetDriven,
    CapacityDriven
}

public enum PlanningObjective {
    MinimizeExternalSupply,
    MinimizeSurplus,
    MaximizeTargetOutput
}

public sealed record PlanSettings {
    public PlanningMode Mode { get; init; } = PlanningMode.TargetDriven;
    public PlanningObjective Objective { get; init; } = PlanningObjective.MinimizeExternalSupply;

    public void Validate() {
        if (!Enum.IsDefined(Mode) || !Enum.IsDefined(Objective)
            || (Mode == PlanningMode.CapacityDriven) != (Objective == PlanningObjective.MaximizeTargetOutput)) {
            throw new InvalidDataException("The planning objective is not valid for this planning mode.");
        }
    }
}
