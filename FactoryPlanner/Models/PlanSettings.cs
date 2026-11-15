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

    /// <summary>The machine new nodes start with, by machine category id. A category that is absent uses its slowest machine.</summary>
    public IReadOnlyDictionary<string, string> MachineDefaults { get; init; } = new Dictionary<string, string>();

    public bool Equals(PlanSettings? other) =>
        other is not null && Mode == other.Mode && Objective == other.Objective
        && MachineDefaults.Count == other.MachineDefaults.Count
        && MachineDefaults.All(entry => other.MachineDefaults.TryGetValue(entry.Key, out var value) && value == entry.Value);

    public override int GetHashCode() => HashCode.Combine(Mode, Objective, MachineDefaults.Count);

    public void Validate() {
        if (!Enum.IsDefined(Mode) || !Enum.IsDefined(Objective)
            || (Mode == PlanningMode.CapacityDriven) != (Objective == PlanningObjective.MaximizeTargetOutput)) {
            throw new InvalidDataException("The planning objective is not valid for this planning mode.");
        }
    }
}
