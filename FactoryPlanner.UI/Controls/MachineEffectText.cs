using FactoryPlanner.Definitions;
using System.Collections.Generic;

namespace FactoryPlanner.UI.Controls;

public sealed record MachineEffectItem(AppIconName Icon, string Value, string Label) {
    public string Description => $"{Value} {Label}";
}

/// <summary>How a machine's clock and module effects read in the editor.</summary>
public static class MachineEffectText {
    /// <summary>The effects that differ from a plain machine. The clock shows only when <paramref name="clock"/> is not 1.</summary>
    public static IEnumerable<MachineEffectItem> Describe(MachineEffects effects, decimal? clock = null) {
        if (clock is { } value && value != 1) yield return new(AppIconName.FactorySettings, $"{value * 100:0.##}%", "clock");
        if (effects.Speed != 0) yield return new(AppIconName.Play, Percent(effects.Speed), "speed");
        if (effects.Productivity != 0) {
            var output = effects.Productivity >= 1 ? $"{1 + effects.Productivity:0.##}×" : Percent(effects.Productivity);
            yield return new(AppIconName.Output, output, "output");
        }
    }

    private static string Percent(double fraction) => $"{fraction * 100:+0.##;−0.##}%";
}
