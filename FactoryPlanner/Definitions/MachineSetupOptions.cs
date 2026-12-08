namespace FactoryPlanner.Definitions;

/// <param name="Speed">The speed bonus as a fraction: 0.2 is +20%.</param>
/// <param name="Productivity">The output bonus as a fraction: 1 doubles the output.</param>
public readonly record struct MachineEffects(double Speed, double Productivity);

/// <param name="Effects">What one module adds to a machine, after the machine's effect scale.</param>
public sealed record MachineModuleOption(string Id, string Name, string? Icon, MachineEffects Effects);

/// <summary>What a node's machine lets the player set for its recipe.</summary>
/// <param name="Clock">The machine's clock range, or <c>null</c> when it has no clock.</param>
/// <param name="ClockItem">The item each clock step above 1 consumes, or <c>null</c> when none is needed.</param>
/// <param name="Modules">The modules the machine accepts for the recipe.</param>
public sealed record MachineSetupOptions(
    string CategoryName,
    DefinitionClockDocument? Clock,
    DefinitionItemDocument? ClockItem,
    int Slots,
    IReadOnlyList<MachineModuleOption> Modules,
    DefinitionEffectLimitsDocument Limits
) {
    /// <summary>How many of <see cref="ClockItem"/> one machine needs at the clock.</summary>
    public int ClockItemsFor(decimal clock) =>
        Clock?.UnlockItem is { } unlock && clock > 1 ? (int)Math.Ceiling((clock - 1) / (decimal)unlock.Step) : 0;

    /// <summary>The summed module effects of a machine, within the definition's limits.</summary>
    public MachineEffects EffectsOf(IReadOnlyDictionary<string, int> modules) {
        var (speed, productivity) = (0d, 0d);
        foreach (var module in Modules) {
            if (!modules.TryGetValue(module.Id, out var count)) continue;
            speed += module.Effects.Speed * count;
            productivity += module.Effects.Productivity * count;
        }
        return new MachineEffects(
            Math.Max(Limits.MinSpeed, 1 + speed) - 1,
            Math.Min(Limits.MaxProductivity ?? double.PositiveInfinity, Math.Max(0, productivity)));
    }
}
