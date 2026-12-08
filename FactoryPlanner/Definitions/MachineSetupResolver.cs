using System.Diagnostics.CodeAnalysis;

namespace FactoryPlanner.Definitions;

/// <param name="ActivityRate">The crafts per second one machine completes.</param>
/// <param name="OutputMultiplier">The factor applied to every recipe output.</param>
public readonly record struct MachineSetup(double ActivityRate, double OutputMultiplier);

/// <summary>Turns a node's clock and modules into the speed and output multiplier of one machine.</summary>
public sealed class MachineSetupResolver(GameDefinitionDocument definition) {
    private readonly Dictionary<string, DefinitionModuleDocument> _modules = definition.Modules.ToDictionary(module => module.Id);

    /// <param name="problem">Why the setup is invalid when the result is <c>false</c>.</param>
    public bool TryResolve(
        DefinitionMachineDocument machine,
        DefinitionRecipeDocument recipe,
        decimal clock,
        IReadOnlyDictionary<string, int> modules,
        [NotNullWhen(false)] out string? problem,
        out MachineSetup setup
    ) {
        setup = default;

        if (!IsClockValid(machine, clock)) {
            problem = machine.Clock is null
                ? $"{machine.Name} has no clock."
                : $"Clock {clock} is outside the range of {machine.Name}.";

            return false;
        }

        var slots = machine.ModuleSlots;
        long total = 0;
        var (speed, productivity) = (0d, 0d);

        foreach (var (moduleId, count) in modules) {
            if (!_modules.TryGetValue(moduleId, out var module)) {
                problem = $"Unknown module '{moduleId}'.";

                return false;
            }

            if (slots is null) {
                problem = $"{machine.Name} has no module slots.";

                return false;
            }

            if (Forbids(module, slots.ForbiddenEffects) || Forbids(module, recipe.ForbiddenEffects)) {
                problem = $"{module.Name} does not work in {machine.Name} for {recipe.Name}.";

                return false;
            }

            total += count;
            speed += module.Effects.Speed * count * slots.EffectScale;
            productivity += module.Effects.Productivity * count * slots.EffectScale;
        }

        if (slots is not null && total > slots.Count) {
            problem = $"{machine.Name} has {slots.Count} module slots.";

            return false;
        }

        var limits = definition.EffectLimits;
        var speedMultiplier = (double)clock * Math.Max(limits.MinSpeed, 1 + speed);
        var outputMultiplier = 1 + Math.Min(limits.MaxProductivity ?? double.PositiveInfinity, Math.Max(0, productivity));
        var resolved = new MachineSetup(machine.SpeedFor(recipe) * speedMultiplier / recipe.Duration, outputMultiplier);

        if (!double.IsFinite(resolved.ActivityRate) || resolved.ActivityRate <= 0 || !double.IsFinite(resolved.OutputMultiplier)) {
            problem = "The clock and modules leave the machine with no usable speed.";

            return false;
        }

        problem = null;
        setup = resolved;

        return true;
    }

    /// <summary>Brings a node's clock and modules to what the machine accepts for the recipe, dropping what no longer fits.</summary>
    public (decimal Clock, Dictionary<string, int> Modules) Conform(
        DefinitionMachineDocument machine,
        DefinitionRecipeDocument recipe,
        decimal clock,
        IReadOnlyDictionary<string, int> modules
    ) {
        var range = machine.Clock;
        var conformedClock = range is null ? 1
            : (double)clock < range.Min ? (decimal)range.Min
            : (double)clock > range.Max ? (decimal)range.Max
            : clock;
        var conformed = new Dictionary<string, int>();
        var free = machine.ModuleSlots?.Count ?? 0;

        foreach (var (moduleId, count) in modules) {
            if (free == 0) break;

            if (machine.ModuleSlots is not { } slots
                || !_modules.TryGetValue(moduleId, out var module)
                || Forbids(module, slots.ForbiddenEffects)
                || Forbids(module, recipe.ForbiddenEffects)) {
                continue;
            }

            var kept = Math.Min(count, free);
            conformed[moduleId] = kept;
            free -= kept;
        }

        return (conformedClock, conformed);
    }

    private static bool IsClockValid(DefinitionMachineDocument machine, decimal clock) =>
        machine.Clock is { } range ? (double)clock >= range.Min && (double)clock <= range.Max : clock == 1;

    private static bool Forbids(DefinitionModuleDocument module, IReadOnlyList<ModuleEffect> forbidden) =>
        forbidden.Any(effect => effect switch {
            ModuleEffect.Speed => module.Effects.Speed != 0,
            ModuleEffect.Productivity => module.Effects.Productivity != 0,
            _ => false
        });
}
